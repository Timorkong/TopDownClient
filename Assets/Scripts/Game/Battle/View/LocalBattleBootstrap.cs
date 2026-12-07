using System.Collections.Generic;
using TopDown.Core;
using TopDown.Data;
using TopDown.Logic;
using Cinemachine;
using UnityEngine;

namespace TopDown.View
{
    /// <summary>
    /// Battle 场景启动器：只有一个主角，其他玩家以固定偏移的浮游炮形式依附在主角身上。
    /// 本地模式走本地时钟；联网模式由服务器 FramePacket 驱动（锁步）。
    /// </summary>
    public sealed class LocalBattleBootstrap : MonoBehaviour
    {
        private const int Seed = 20261206;
        private const float TickSeconds = LocalBattleWorld.TickMs / 1000f;
        private const float CannonY = 1.35f;

        private static LocalBattleBootstrap instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void HookSceneLoaded()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene,
            UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (scene.name != "Battle" || instance != null) return;

            GameObject go = new GameObject("LocalBattleBootstrap");
            instance = go.AddComponent<LocalBattleBootstrap>();
        }

        private LocalBattleWorld world;
        private Transform root;
        private Transform heroRoot;
        private readonly List<Transform> cannonViews = new List<Transform>();
        private readonly List<MonsterView> monsters = new List<MonsterView>();
        private readonly List<ShotView> shots = new List<ShotView>();

        private Camera cam;
        private CinemachineVirtualCamera vcam;
        private float accumulator;
        private float bobTime;
        private Vector2 joystick;
        private bool joystickActive;
        private Vector2 joystickOrigin;
        private Texture2D white;
        private Material lineMaterial;
        private float hudTimer;
        private string hudText = string.Empty;
        private Vector3 cameraVelocity;
        private bool dodgeRequested;

        private INetworkService network;
        private ISessionService session;
        private bool onlineLockstep;
        private int expectedFrame;
        private int sentFrame;
        private float sendTimer;
        private readonly Queue<FrameCommand> incomingFrames = new Queue<FrameCommand>();
        private readonly Dictionary<int, PlayerCommand> localCommands = new Dictionary<int, PlayerCommand>();

        private GameObject protagonistPrefab;
        private GameObject cannonPrefab;
        private GameObject monsterPrefab;
        private MonsterBulletView bulletPrefab;
        private BulletViewPool bulletPool;
        private bool hidPrefabHud;
        private bool assetsReady;

        private sealed class MonsterView
        {
            public int Id;
            public Transform Root;
        }

        private sealed class ShotView
        {
            public LineRenderer Line;
            public float Expire;
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            ServiceLocator.TryGet<INetworkService>(out network);
            ServiceLocator.TryGet<ISessionService>(out session);

            DisableLegacyContent();
            SetupCamera();
            CreateRoot();

            onlineLockstep = session != null && session.IsOnline && network != null && network.HasBattleLaunch;
            world = new LocalBattleWorld(onlineLockstep ? network.Launch.Seed : Seed);
            if (onlineLockstep)
            {
                world.ConfigurePlayers(network.Launch.Players);
                network.FrameReceived += OnFrameReceived;
            }

            white = Texture2D.whiteTexture;
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            StartCoroutine(LoadAssets());
        }

        private System.Collections.IEnumerator LoadAssets()
        {
            IPrefabService prefabs = null;
            ServiceLocator.TryGet<IPrefabService>(out prefabs);

            if (prefabs == null)
            {
                Debug.LogError("[Battle] IPrefabService not available");
                yield break;
            }

            int pending = 4;
            prefabs.LoadPrefabAsync(PrefabLocations.Protagonist, prefab => { protagonistPrefab = prefab; pending--; });
            prefabs.LoadPrefabAsync(PrefabLocations.Cannon, prefab => { cannonPrefab = prefab; pending--; });
            prefabs.LoadPrefabAsync(PrefabLocations.Monster, prefab => { monsterPrefab = prefab; pending--; });
            prefabs.LoadPrefabAsync(PrefabLocations.MonsterBullet, prefab =>
            {
                bulletPrefab = prefab != null ? prefab.GetComponent<MonsterBulletView>() : null;
                pending--;
            });

            while (pending > 0) yield return null;

            if (protagonistPrefab == null || cannonPrefab == null || monsterPrefab == null || bulletPrefab == null)
            {
                Debug.LogError("[Battle] battle prefabs missing; check Resources/Prefabs/Battle");
                yield break;
            }

            InitializeBattle();
        }

        private void InitializeBattle()
        {
            onlineLockstep = session != null && session.IsOnline && network != null && network.HasBattleLaunch;
            world = new LocalBattleWorld(onlineLockstep ? network.Launch.Seed : Seed);
            if (onlineLockstep)
            {
                world.ConfigurePlayers(network.Launch.Players);
                network.FrameReceived += OnFrameReceived;
            }

            Transform poolRoot = new GameObject("Pools").transform;
            poolRoot.SetParent(root, false);
            Transform bulletRoot = new GameObject("Bullets").transform;
            bulletRoot.SetParent(poolRoot, false);
            bulletPool = new BulletViewPool(bulletPrefab, bulletRoot, root);

            SyncAll(true);
            BindVirtualCamera();
            assetsReady = heroRoot != null;
            if (!assetsReady)
            {
                Debug.LogError("[Battle] protagonist prefab failed to instantiate");
            }
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (network != null) network.FrameReceived -= OnFrameReceived;
            if (bulletPool != null) bulletPool.Clear();
            if (lineMaterial != null) Destroy(lineMaterial);
        }

        private void OnFrameReceived(FrameCommand frame)
        {
            incomingFrames.Enqueue(frame);
        }

        private void DisableLegacyContent()
        {
            Disable("Player");
            Disable("Targets");
            Disable("MobileHUD");
            Disable("BattleHudCanvas");
            GameObject exitCanvas = GameObject.Find("BattleExitCanvas");
            if (exitCanvas != null)
            {
                Transform title = exitCanvas.transform.Find("Title");
                if (title != null) title.gameObject.SetActive(false);
            }

        }

        private static void Disable(string name)
        {
            GameObject go = GameObject.Find(name);
            if (go != null) go.SetActive(false);
        }

        private void SetupCamera()
        {
            cam = Camera.main;
            if (cam == null)
            {
                GameObject go = new GameObject("LocalBattleCamera");
                cam = go.AddComponent<Camera>();
                go.tag = "MainCamera";
            }

            vcam = FindObjectOfType<CinemachineVirtualCamera>();
            if (vcam == null)
            {
                cam.transform.position = new Vector3(0f, 11f, -9f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.5f, 0f) - cam.transform.position);
            }
        }

        private void BindVirtualCamera()
        {
            if (vcam == null || heroRoot == null) return;
            vcam.Follow = heroRoot;
            vcam.LookAt = heroRoot;
        }

        private void CreateRoot()
        {
            root = new GameObject("LocalBattleContent").transform;
        }

        private void Update()
        {
            if (world == null || !assetsReady) return;

            if (Input.GetKeyDown(KeyCode.R)) ResetWorld();
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) ||
                Input.GetKeyDown(KeyCode.KeypadPlus))
            {
                world.AddCannon(world.ProtagonistOwner);
                SyncAll(false);
            }

            if (onlineLockstep && network != null)
            {
                TickOnline();
            }
            else
            {
                TickLocal();
            }

            bobTime += Time.deltaTime;
            SyncAll(false);
            if (bulletPool != null) bulletPool.Sync(world.Bullets);

            if (!hidPrefabHud)
            {
                GameObject prefabHud = GameObject.Find("BattleHudCanvas");
                if (prefabHud != null)
                {
                    prefabHud.SetActive(false);
                    hidPrefabHud = true;
                }
            }

            if (vcam == null) UpdateCamera();
            UpdateShots();
            UpdateHud();
        }

        private void TickLocal()
        {
            accumulator += Time.deltaTime;
            int guard = 0;
            while (accumulator >= TickSeconds && guard < 3)
            {
                accumulator -= TickSeconds;
                guard++;
                world.Step(ReadMoveX(), ReadMoveY(), ReadDodge());
                ConsumeShots();
            }
        }

        private void TickOnline()
        {
            sendTimer += Time.deltaTime;
            while (sendTimer >= TickSeconds)
            {
                sendTimer -= TickSeconds;
                sentFrame++;

                int mx = ReadMoveX();
                int my = ReadMoveY();
                bool dodge = ReadDodge();
                PlayerCommand command = new PlayerCommand
                {
                    PlayerId = network.PlayerId,
                    MoveX = mx,
                    MoveY = my,
                    Dodge = dodge,
                };
                localCommands[sentFrame] = command;
                network.SendFrameInput(sentFrame, mx, my, false, dodge);
            }

            while (incomingFrames.Count > 0)
            {
                FrameCommand frame = incomingFrames.Dequeue();
                if (frame.Frame <= expectedFrame) continue;

                PlayerCommand protagonist = default(PlayerCommand);
                for (int i = 0; i < frame.Inputs.Count; i++)
                {
                    if (frame.Inputs[i].PlayerId == world.ProtagonistOwner)
                    {
                        protagonist = frame.Inputs[i];
                        break;
                    }
                }

                if (string.IsNullOrEmpty(protagonist.PlayerId) &&
                    localCommands.TryGetValue(frame.Frame, out PlayerCommand local) &&
                    local.PlayerId == world.ProtagonistOwner)
                {
                    protagonist = local;
                }

                localCommands.Remove(frame.Frame);
                world.Step(protagonist.MoveX, protagonist.MoveY, protagonist.Dodge, world.ProtagonistOwner);
                expectedFrame = frame.Frame;
                ConsumeShots();
            }
        }

        private void ResetWorld()
        {
            if (!assetsReady) return;

            world = new LocalBattleWorld(onlineLockstep ? network.Launch.Seed : Seed);
            if (onlineLockstep) world.ConfigurePlayers(network.Launch.Players);

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Destroy(root.GetChild(i).gameObject);
            }

            heroRoot = null;
            cannonViews.Clear();
            monsters.Clear();
            shots.Clear();
            if (bulletPool != null) bulletPool.Clear();
            expectedFrame = 0;
            sentFrame = 0;
            SyncAll(true);
            BindVirtualCamera();
        }

        private int ReadMoveX()
        {
            float x = 0f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            x += joystick.x;
            return Mathf.Clamp(Mathf.RoundToInt(x * 1000f), -1000, 1000);
        }

        private int ReadMoveY()
        {
            float y = 0f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            y += joystick.y;
            return Mathf.Clamp(Mathf.RoundToInt(y * 1000f), -1000, 1000);
        }

        private bool ReadDodge()
        {
            bool result = Input.GetKeyDown(KeyCode.Space) || dodgeRequested;
            dodgeRequested = false;
            return result;
        }

        private void SyncAll(bool rebuild)
        {
            if (rebuild || heroRoot == null) CreateHero();
            SyncHero();
            SyncCannons();
            SyncMonsters();
        }

        private void CreateHero()
        {
            if (heroRoot != null) return;

            if (protagonistPrefab == null)
            {
                Debug.LogError("[Battle] protagonist prefab is null");
                assetsReady = false;
                return;
            }

            GameObject hero = Instantiate(protagonistPrefab, root);
            hero.name = "Protagonist";
            heroRoot = hero.transform;
            heroRoot.position = ToVector(world.Leader.X, world.Leader.Z);
        }

        private void SyncHero()
        {
            if (heroRoot == null) return;

            AgentState hero = world.Leader;
            heroRoot.position = Vector3.Lerp(heroRoot.position, ToVector(hero.X, hero.Z), 0.5f);

            Vector3? aim = NearestMonsterPosition(hero.X, hero.Z);
            Vector3 look = aim.HasValue ? aim.Value - heroRoot.position : heroRoot.forward;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
            {
                heroRoot.rotation = Quaternion.Slerp(heroRoot.rotation,
                    Quaternion.LookRotation(look.normalized), 0.35f);
            }
        }

        private void SyncCannons()
        {
            while (cannonViews.Count < world.Cannons.Count)
            {
                GameObject cannon = Instantiate(cannonPrefab, root);
                cannon.name = "Cannon" + cannonViews.Count;
                cannonViews.Add(cannon.transform);
            }

            while (cannonViews.Count > world.Cannons.Count)
            {
                Transform last = cannonViews[cannonViews.Count - 1];
                if (last != null) Destroy(last.gameObject);
                cannonViews.RemoveAt(cannonViews.Count - 1);
            }

            AgentState hero = world.Leader;
            for (int i = 0; i < world.Cannons.Count && i < cannonViews.Count; i++)
            {
                CannonState cannon = world.Cannons[i];
                Vector3 position = ToVector(hero.X + cannon.OffsetX, hero.Z + cannon.OffsetZ);
                position.y = CannonY + Mathf.Sin(bobTime * 2.4f + i) * 0.08f;
                cannonViews[i].position = Vector3.Lerp(cannonViews[i].position, position, 0.5f);
            }
        }

        private void SyncMonsters()
        {
            for (int i = monsters.Count - 1; i >= 0; i--)
            {
                bool alive = false;
                for (int j = 0; j < world.Monsters.Count; j++)
                {
                    if (world.Monsters[j].Id == monsters[i].Id) { alive = true; break; }
                }
                if (!alive)
                {
                    Destroy(monsters[i].Root.gameObject);
                    monsters.RemoveAt(i);
                }
            }

            for (int i = 0; i < world.Monsters.Count; i++)
            {
                MonsterState state = world.Monsters[i];
                MonsterView view = monsters.Find(m => m.Id == state.Id);
                if (view == null)
                {
                    view = new MonsterView { Id = state.Id, Root = CreateMonsterView() };
                    monsters.Add(view);
                }
                view.Root.position = Vector3.Lerp(view.Root.position, ToVector(state.X, state.Z), 0.35f);
            }
        }

        private Transform CreateMonsterView()
        {
            GameObject monster = Instantiate(monsterPrefab, root);
            monster.name = "Monster";
            monster.transform.position = new Vector3(0f, 0.45f, 0f);
            return monster.transform;
        }

        private static Material CreateMaterial(Color color)
        {
            Material material = new Material(Shader.Find("Standard"));
            material.color = color;
            return material;
        }

        private void ConsumeShots()
        {
            for (int i = 0; i < world.Shots.Count; i++)
            {
                ShotEvent shot = world.Shots[i];
                GameObject go = new GameObject("Tracer");
                go.transform.SetParent(root, false);
                LineRenderer line = go.AddComponent<LineRenderer>();
                line.material = lineMaterial;
                line.startColor = new Color(1f, 0.9f, 0.3f, 0.9f);
                line.endColor = new Color(1f, 0.45f, 0.15f, 0.2f);
                line.startWidth = 0.05f;
                line.endWidth = 0.02f;
                line.positionCount = 2;
                line.SetPosition(0, ToVector(shot.FromX, shot.FromZ) + Vector3.up * 1.35f);
                line.SetPosition(1, ToVector(shot.ToX, shot.ToZ) + Vector3.up * 0.6f);
                shots.Add(new ShotView { Line = line, Expire = Time.time + 0.06f });
            }
        }

        private void UpdateShots()
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                if (Time.time >= shots[i].Expire)
                {
                    Destroy(shots[i].Line.gameObject);
                    shots.RemoveAt(i);
                }
            }
        }

        private void UpdateCamera()
        {
            if (cam == null) return;

            Vector3 focus = heroRoot != null ? heroRoot.position : Vector3.zero;
            Vector3 target = focus + new Vector3(0f, 10.5f, -8.5f);
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, target, ref cameraVelocity, 0.12f);
            cam.transform.rotation = Quaternion.LookRotation((focus + Vector3.up * 0.5f) - cam.transform.position);
        }

        private void UpdateHud()
        {
            hudTimer -= Time.deltaTime;
            if (hudTimer > 0f) return;

            hudTimer = 0.1f;
            AgentState hero = world.Leader;
            int hp = Mathf.Max(0, hero.Hp);
            string mode = onlineLockstep
                ? "NET f" + expectedFrame + " / srv " + (network != null ? network.LastServerFrame : 0)
                : "LOCAL";
            hudText = mode + "   HP " + hp + "/" + hero.MaxHp +
                      "\nPlayer " + world.ProtagonistOwner +
                      "   Cannons " + world.CannonCount +
                      "\nWave " + world.Wave + "   Monsters " + world.Monsters.Count +
                      "   Kills " + world.Kills;
        }

        private Vector3? NearestMonsterPosition(int x, int z)
        {
            long best = long.MaxValue;
            Vector3? result = null;

            for (int i = 0; i < world.Monsters.Count; i++)
            {
                MonsterState monster = world.Monsters[i];
                long dx = monster.X - x;
                long dz = monster.Z - z;
                long distance = dx * dx + dz * dz;
                if (distance < best)
                {
                    best = distance;
                    result = ToVector(monster.X, monster.Z);
                }
            }

            return result;
        }

        private static Vector3 ToVector(int x, int z)
        {
            return new Vector3(x / 1000f, 0f, z / 1000f);
        }

        private void OnGUI()
        {
            GUI.skin.label.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);
            GUI.skin.button.fontSize = Mathf.RoundToInt(Screen.height * 0.024f);

            GUI.Label(new Rect(20f, 16f, Screen.width - 40f, Screen.height * 0.12f), hudText);

            DrawJoystick();
            DrawButton("Dodge", new Rect(Screen.width - 150f, Screen.height - 160f, 120f, 62f), () => dodgeRequested = true);
            DrawButton("+ Cannon", new Rect(Screen.width - 180f, 84f, 150f, 54f), () =>
            {
                world.AddCannon(world.ProtagonistOwner);
                SyncAll(false);
            });

            GUI.skin.label.fontSize = Mathf.RoundToInt(Screen.height * 0.018f);
            GUI.Label(new Rect(20f, Screen.height * 0.8f, Screen.width - 40f, 28f),
                "Drag left to move | Space dodge | + cannon | R reset");
            GUI.skin.label.fontSize = Mathf.RoundToInt(Screen.height * 0.026f);

            if (world.GameOver)
            {
                GUI.Label(new Rect(0f, Screen.height * 0.42f, Screen.width, 80f), "GAME OVER");
                if (GUI.Button(new Rect(Screen.width * 0.5f - 90f, Screen.height * 0.5f, 180f, 60f), "Restart"))
                {
                    ResetWorld();
                }
            }
        }

        private void DrawJoystick()
        {
            float radius = Screen.height * 0.11f;
            Vector2 center = new Vector2(30f + radius, Screen.height - 40f - radius);
            Rect area = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);

            GUI.color = new Color(1f, 1f, 1f, 0.18f);
            GUI.DrawTexture(area, white);
            GUI.color = new Color(1f, 1f, 1f, 0.5f);
            GUI.DrawTexture(new Rect(center.x + joystick.x * radius * 0.7f - 18f,
                center.y + joystick.y * radius * 0.7f - 18f, 36f, 36f), white);
            GUI.color = Color.white;

            Vector2 point;
            bool pressed;
            if (Input.touchCount > 0)
            {
                Touch touch = Input.GetTouch(0);
                pressed = touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled;
                point = touch.position;
            }
            else
            {
                pressed = Input.GetMouseButton(0);
                point = Input.mousePosition;
            }

            if (pressed && (joystickActive || area.Contains(new Vector2(point.x, Screen.height - point.y))))
            {
                if (!joystickActive)
                {
                    joystickActive = true;
                    joystickOrigin = new Vector2(point.x, Screen.height - point.y);
                }

                Vector2 current = new Vector2(point.x, Screen.height - point.y);
                joystick = Vector2.ClampMagnitude((current - joystickOrigin) / radius, 1f);
            }
            else
            {
                joystickActive = false;
                joystick = Vector2.Lerp(joystick, Vector2.zero, 0.2f);
                if (joystick.sqrMagnitude < 0.0001f) joystick = Vector2.zero;
            }
        }

        private static void DrawButton(string label, Rect rect, System.Action onClick)
        {
            if (GUI.Button(rect, label)) onClick();
        }
    }
}
