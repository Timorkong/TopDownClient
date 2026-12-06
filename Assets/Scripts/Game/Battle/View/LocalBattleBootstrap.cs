using System.Collections.Generic;
using TopDown.Core;
using TopDown.Data;
using TopDown.Logic;
using UnityEngine;

namespace TopDown.View
{
    /// <summary>
    /// Battle 场景的本地模式启动器：关闭旧 HeroController 内容，创建确定性本地战斗世界，
    /// 用程序化灰盒显示角色/浮游炮/怪物，并提供键鼠 + 触屏 HUD。
    /// 联网锁步版本后续复用同一个 LocalBattleWorld.Step。
    /// </summary>
    public sealed class LocalBattleBootstrap : MonoBehaviour
    {
        private const int Seed = 20261206;
        private const float TickSeconds = LocalBattleWorld.TickMs / 1000f;
        private const float OrbitRadius = 1.2f;
        private const float OrbitHeight = 1.4f;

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
        private readonly List<AgentView> agents = new List<AgentView>();
        private readonly List<MonsterView> monsters = new List<MonsterView>();
        private readonly List<ShotView> shots = new List<ShotView>();

        private Transform root;
        private Camera cam;
        private float accumulator;
        private float orbitAngle;
        private Vector2 joystick;
        private bool joystickActive;
        private int joystickFinger = -1;
        private Vector2 joystickOrigin;
        private Texture2D white;
        private Material lineMaterial;
        private float hudTimer;
        private string hudText = string.Empty;
        private Vector3 cameraVelocity;
        private INetworkService network;
        private ISessionService session;
        private bool onlineLockstep;
        private int expectedFrame;
        private int sentFrame;
        private float sendTimer;
        private readonly Queue<FrameCommand> incomingFrames = new Queue<FrameCommand>();
        private readonly Dictionary<int, PlayerCommand> localCommands = new Dictionary<int, PlayerCommand>();

        private sealed class AgentView
        {
            public Transform Root;
            public Transform Body;
            public Transform Cannon;
        }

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

            onlineLockstep = session != null && session.IsOnline &&
                             network != null && network.HasBattleLaunch;
            int seed = onlineLockstep ? network.Launch.Seed : Seed;
            world = new LocalBattleWorld(seed);
            if (onlineLockstep) network.FrameReceived += OnFrameReceived;
            SyncViews(true);
            white = Texture2D.whiteTexture;
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (network != null) network.FrameReceived -= OnFrameReceived;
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
            Disable("CM vcam");

            GameObject exitCanvas = GameObject.Find("BattleExitCanvas");
            if (exitCanvas != null)
            {
                Transform title = exitCanvas.transform.Find("Title");
                if (title != null) title.gameObject.SetActive(false);
            }

            if (Camera.main != null)
            {
                Behaviour brain = Camera.main.GetComponent("CinemachineBrain") as Behaviour;
                if (brain != null) brain.enabled = false;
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

            cam.transform.position = new Vector3(0f, 11f, -9f);
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.5f, 0f) - cam.transform.position);
        }

        private void CreateRoot()
        {
            root = new GameObject("LocalBattleContent").transform;
        }

        private void Update()
        {
            if (world == null) return;

            if (Input.GetKeyDown(KeyCode.R)) ResetWorld();
            if (Input.GetKeyDown(KeyCode.Equals) || Input.GetKeyDown(KeyCode.Plus) ||
                Input.GetKeyDown(KeyCode.KeypadPlus))
            {
                world.AddAgent();
                SyncViews(false);
            }

            if (onlineLockstep && network != null)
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

                    PlayerCommand local;
                    if (!localCommands.TryGetValue(frame.Frame, out local))
                    {
                        local = new PlayerCommand { PlayerId = network.PlayerId };
                    }
                    localCommands.Remove(frame.Frame);

                    world.Step(local.MoveX, local.MoveY, local.Dodge);
                    expectedFrame = frame.Frame;
                    ConsumeShots();
                }
            }
            else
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

            orbitAngle += Time.deltaTime * 160f;
            SyncViews(false);
            UpdateCamera();
            UpdateShots();
            UpdateHud();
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

        private bool dodgeRequested;

        private void ResetWorld()
        {
            world = new LocalBattleWorld(Seed);
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Destroy(root.GetChild(i).gameObject);
            }

            agents.Clear();
            monsters.Clear();
            shots.Clear();
            SyncViews(true);
        }

        private void SyncViews(bool rebuildAgents)
        {
            if (rebuildAgents || agents.Count != world.Agents.Count)
            {
                while (agents.Count < world.Agents.Count) agents.Add(CreateAgentView(agents.Count));
                while (agents.Count > world.Agents.Count)
                {
                    AgentView last = agents[agents.Count - 1];
                    if (last.Root != null) Destroy(last.Root.gameObject);
                    agents.RemoveAt(agents.Count - 1);
                }
            }

            for (int i = 0; i < world.Agents.Count && i < agents.Count; i++)
            {
                AgentState agent = world.Agents[i];
                Vector3 position = ToVector(agent.X, agent.Z);
                agents[i].Root.position = Vector3.Lerp(agents[i].Root.position, position, 0.5f);

                Vector3? aim = NearestMonsterPosition(agent.X, agent.Z);
                Vector3 look = aim.HasValue ? aim.Value - agents[i].Root.position : position + agents[i].Root.forward;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                {
                    agents[i].Root.rotation = Quaternion.Slerp(
                        agents[i].Root.rotation, Quaternion.LookRotation(look.normalized), 0.35f);
                }

                float angle = (orbitAngle + i * 90f) * Mathf.Deg2Rad;
                agents[i].Cannon.localPosition = new Vector3(
                    Mathf.Cos(angle) * OrbitRadius,
                    OrbitHeight + Mathf.Sin(angle * 2f) * 0.15f,
                    Mathf.Sin(angle) * OrbitRadius);
            }

            SyncMonsters();
        }

        private void SyncMonsters()
        {
            for (int i = monsters.Count - 1; i >= 0; i--)
            {
                if (!world.Monsters.Exists(m => m.Id == monsters[i].Id))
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

        private AgentView CreateAgentView(int index)
        {
            Transform agentRoot = new GameObject("Agent" + index).transform;
            agentRoot.SetParent(root, false);
            agentRoot.position = ToVector(world.Agents[index].X, world.Agents[index].Z);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(agentRoot, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            body.transform.localScale = new Vector3(0.7f, 0.95f, 0.7f);
            Object.Destroy(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().material = CreateMaterial(index == 0
                ? new Color(0.25f, 0.55f, 1f)
                : new Color(0.35f, 0.8f, 0.65f));

            GameObject gun = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gun.name = "Gun";
            gun.transform.SetParent(agentRoot, false);
            gun.transform.localPosition = new Vector3(0.35f, 1.25f, 0.45f);
            gun.transform.localScale = new Vector3(0.15f, 0.15f, 0.8f);
            Object.Destroy(gun.GetComponent<Collider>());
            gun.GetComponent<Renderer>().material = CreateMaterial(new Color(0.9f, 0.75f, 0.25f));

            GameObject cannon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cannon.name = "Cannon";
            cannon.transform.SetParent(agentRoot, false);
            cannon.transform.localScale = Vector3.one * 0.35f;
            Object.Destroy(cannon.GetComponent<Collider>());
            cannon.GetComponent<Renderer>().material = CreateMaterial(new Color(1f, 0.9f, 0.35f));

            return new AgentView
            {
                Root = agentRoot,
                Body = body.transform,
                Cannon = cannon.transform,
            };
        }

        private Transform CreateMonsterView()
        {
            GameObject monster = GameObject.CreatePrimitive(PrimitiveType.Cube);
            monster.name = "Monster";
            monster.transform.SetParent(root, false);
            monster.transform.localScale = new Vector3(0.85f, 0.85f, 0.85f);
            monster.transform.position = new Vector3(0f, 0.45f, 0f);
            Object.Destroy(monster.GetComponent<Collider>());
            monster.GetComponent<Renderer>().material = CreateMaterial(new Color(0.85f, 0.25f, 0.22f));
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
                line.SetPosition(0, ToVector(shot.FromX, shot.FromZ) + Vector3.up * 1.3f);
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

            Vector3 focus = agents.Count > 0 ? agents[0].Root.position : Vector3.zero;
            Vector3 target = focus + new Vector3(0f, 10.5f, -8.5f);
            cam.transform.position = Vector3.SmoothDamp(cam.transform.position, target, ref cameraVelocity, 0.12f);
            cam.transform.rotation = Quaternion.LookRotation((focus + Vector3.up * 0.5f) - cam.transform.position);
        }

        private void UpdateHud()
        {
            hudTimer -= Time.deltaTime;
            if (hudTimer > 0f) return;

            hudTimer = 0.1f;
            AgentState leader = world.Leader;
            int hp = Mathf.Max(0, leader.Hp);
            string mode = onlineLockstep
                ? "NET f" + expectedFrame + " / srv " + (network != null ? network.LastServerFrame : 0)
                : "LOCAL";
            hudText = mode + "   HP " + hp + "/" + leader.MaxHp +
                      "\nAgents " + world.Agents.Count + "/" + LocalBattleWorld.MaxAgents +
                      "   Cannons " + world.Agents.Count +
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
            DrawButton("+ Agent", new Rect(Screen.width - 170f, 84f, 140f, 54f), () =>
            {
                world.AddAgent();
                SyncViews(false);
            });

            GUI.skin.label.fontSize = Mathf.RoundToInt(Screen.height * 0.018f);
            GUI.Label(new Rect(20f, Screen.height * 0.8f, Screen.width - 40f, 28f),
                "Drag left to move | Space dodge | + add agent | R reset");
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
