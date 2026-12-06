using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Cinemachine;
using TopDown.Character;
using TopDown.Combat;
using TopDown.Mobile;

namespace TopDown.EditorTools
{
    /// <summary>一键构建竖屏俯视角演示场景（地面/掩体/靶子/角色/相机/HUD）。</summary>
    public static class HeroSceneBuilder
    {
        private const string MaterialsRoot = "Assets/Characters/Materials";

        [MenuItem("Tools/Character/Build Hero")]
        public static void Build()
        {
            const string battlePath = "Assets/Data/Scenes/Battle.unity";
            if (SceneManager.GetActiveScene().name != "Battle")
            {
                if (!System.IO.File.Exists(battlePath))
                {
                    Debug.LogError("[Hero] 当前不是 Battle 场景，且找不到 " + battlePath + "，已取消。");
                    return;
                }

                if (SceneManager.GetActiveScene().isDirty) EditorSceneManager.SaveOpenScenes();
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene(battlePath);
            }

            EnsureFolders();

            Material armor = MakeMaterial("Armor", new Color(0.16f, 0.19f, 0.25f), 0.35f, 0.45f);
            Material accent = MakeMaterial("Accent", new Color(0.94f, 0.72f, 0.28f), 0.45f, 0.55f);
            Material visor = MakeEmissive("Visor", new Color(0.25f, 0.85f, 1f), 2.2f);
            Material gun = MakeMaterial("GunMetal", new Color(0.09f, 0.1f, 0.12f), 0.7f, 0.6f);
            Material muzzle = MakeEmissive("MuzzleFlash", new Color(1f, 0.72f, 0.25f), 4f);
            Material ground = MakeMaterial("Ground", new Color(0.11f, 0.12f, 0.14f), 0f, 0.25f);
            Material crate = MakeMaterial("Crate", new Color(0.32f, 0.27f, 0.21f), 0.1f, 0.3f);
            Material targetMat = MakeMaterial("Target", new Color(0.55f, 0.2f, 0.2f), 0.05f, 0.3f);

            RemoveOld("Ground");
            RemoveOld("Props");
            RemoveOld("Targets");
            RemoveOld("Player");
            RemoveOld("MobileHUD");
            RemoveOld("BackpackCanvas");

            BuildGround(ground);
            BuildProps(crate);
            BuildTargets(targetMat);

            GameObject player = BuildPlayer(armor, accent, visor, gun, muzzle);
            Camera camera = SetupCamera(player);
            MobileHUD hud = BuildHud();

            HeroController hero = player.GetComponent<HeroController>();
            hero.visual = player.GetComponent<HeroVisual>();
            hero.joystick = hud.joystick;

            hud.hero = hero;

            SetupLighting();

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;

            Debug.Log("[Hero] 角色与竖屏 HUD 已生成并保存到场景 " + SceneManager.GetActiveScene().name + "。");
        }

        private static void EnsureFolders()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Characters")) AssetDatabase.CreateFolder("Assets", "Characters");
            if (!AssetDatabase.IsValidFolder(MaterialsRoot)) AssetDatabase.CreateFolder("Assets/Characters", "Materials");
        }

        private static void RemoveOld(string name)
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        private static Material MakeMaterial(string name, Color color, float metallic, float smoothness)
        {
            string path = MaterialsRoot + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Glossiness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material MakeEmissive(string name, Color color, float intensity)
        {
            Material material = MakeMaterial(name, color, 0f, 0.4f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * intensity);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void BuildGround(Material material)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ground.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void BuildProps(Material material)
        {
            GameObject root = new GameObject("Props");
            Vector3[] positions =
            {
                new Vector3(5f, 0.5f, 3f),
                new Vector3(-5f, 0.5f, 4f),
                new Vector3(6f, 0.5f, -4f),
                new Vector3(-6f, 0.5f, -3f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "Crate_" + i;
                box.transform.SetParent(root.transform, false);
                box.transform.position = positions[i];
                box.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
                box.transform.rotation = Quaternion.Euler(0f, i * 17f, 0f);
                box.GetComponent<Renderer>().sharedMaterial = material;
            }
        }

        private static void BuildTargets(Material material)
        {
            GameObject root = new GameObject("Targets");
            Vector3[] positions =
            {
                new Vector3(0f, 0.9f, 7f),
                new Vector3(-4f, 0.9f, 9f),
                new Vector3(4f, 0.9f, 9f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                GameObject target = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                target.name = "Target_" + i;
                target.transform.SetParent(root.transform, false);
                target.transform.position = positions[i];
                target.transform.localScale = new Vector3(0.5f, 0.9f, 0.5f);
                target.GetComponent<Renderer>().sharedMaterial = material;

                TargetDummy dummy = target.AddComponent<TargetDummy>();
                dummy.renderers = target.GetComponentsInChildren<Renderer>();
            }
        }

        private static GameObject BuildPlayer(Material armor, Material accent, Material visor, Material gun, Material muzzle)
        {
            GameObject player = new GameObject("Player", typeof(CharacterController), typeof(HeroController), typeof(HeroVisual));
            player.tag = "Player";
            player.layer = 2; // Ignore Raycast：射击/瞄准射线不会打到角色自己
            player.transform.position = Vector3.zero;

            CharacterController controller = player.GetComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.34f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            controller.skinWidth = 0.02f;
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 45f;

            HeroVisual visual = player.GetComponent<HeroVisual>();
            visual.armorMaterial = armor;
            visual.accentMaterial = accent;
            visual.visorMaterial = visor;
            visual.gunMaterial = gun;
            visual.muzzleMaterial = muzzle;
            visual.BuildBody();

            return player;
        }

        private static Camera SetupCamera(GameObject player)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                GameObject camObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camObject.tag = "MainCamera";
                camera = camObject.GetComponent<Camera>();
            }

            camera.fieldOfView = 47f;
            camera.nearClipPlane = 0.3f;

            CinemachineBrain brain = camera.GetComponent<CinemachineBrain>();
            if (brain == null) brain = camera.gameObject.AddComponent<CinemachineBrain>();

            GameObject oldVcam = GameObject.Find("CM vcam");
            if (oldVcam != null) Object.DestroyImmediate(oldVcam);

            GameObject vcamObject = new GameObject("CM vcam");
            CinemachineVirtualCamera vcam = vcamObject.AddComponent<CinemachineVirtualCamera>();
            vcam.Follow = player.transform;
            vcam.LookAt = player.transform;
            vcam.m_Priority = 10;
            vcam.m_Lens.FieldOfView = 47f;
            vcam.m_Lens.NearClipPlane = 0.3f;

            CinemachineTransposer transposer = vcam.AddCinemachineComponent<CinemachineTransposer>();
            transposer.m_BindingMode = CinemachineTransposer.BindingMode.WorldSpace;
            transposer.m_FollowOffset = new Vector3(0f, 7f, -5.4f);
            transposer.m_XDamping = 0.6f;
            transposer.m_YDamping = 0.6f;
            transposer.m_ZDamping = 0.6f;

            CinemachineComposer composer = vcam.AddCinemachineComponent<CinemachineComposer>();
            composer.m_TrackedObjectOffset = new Vector3(0f, 1f, 0f);

            camera.transform.position = player.transform.position + transposer.m_FollowOffset;
            camera.transform.LookAt(player.transform.position + new Vector3(0f, 1f, 0f));
            return camera;
        }

        private static MobileHUD BuildHud()
        {
            Sprite circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            GameObject hudRoot = new GameObject("MobileHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(MobileHUD));
            Canvas canvas = hudRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;

            CanvasScaler scaler = hudRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            MobileHUD hud = hudRoot.GetComponent<MobileHUD>();

            RectTransform safe = MakeRect("SafeArea", hudRoot.transform);
            Stretch(safe);
            hud.safeAreaTarget = safe;

            RectTransform zone = MakeRect("JoystickZone", safe);
            zone.anchorMin = new Vector2(0f, 0f);
            zone.anchorMax = new Vector2(1f, 0.55f);
            zone.offsetMin = Vector2.zero;
            zone.offsetMax = Vector2.zero;
            Image zoneImage = zone.gameObject.AddComponent<Image>();
            zoneImage.color = new Color(1f, 1f, 1f, 0f);
            zoneImage.raycastTarget = true;

            VirtualJoystick joystick = zone.gameObject.AddComponent<VirtualJoystick>();
            joystick.baseRadius = 110f;
            joystick.knobRadius = 48f;

            RectTransform baseRing = MakeRect("Base", zone);
            baseRing.sizeDelta = new Vector2(220f, 220f);
            Image baseImage = baseRing.gameObject.AddComponent<Image>();
            baseImage.sprite = circleSprite;
            baseImage.color = new Color(1f, 1f, 1f, 0.16f);
            baseImage.raycastTarget = false;
            CanvasGroup baseGroup = baseRing.gameObject.AddComponent<CanvasGroup>();
            baseGroup.alpha = 0.25f;
            baseGroup.blocksRaycasts = false;

            RectTransform knob = MakeRect("Knob", zone);
            knob.sizeDelta = new Vector2(96f, 96f);
            Image knobImage = knob.gameObject.AddComponent<Image>();
            knobImage.sprite = circleSprite;
            knobImage.color = new Color(1f, 1f, 1f, 0.75f);
            knobImage.raycastTarget = false;
            CanvasGroup knobGroup = knob.gameObject.AddComponent<CanvasGroup>();
            knobGroup.alpha = 0f;
            knobGroup.blocksRaycasts = false;

            joystick.baseRing = baseRing;
            joystick.knob = knob;
            joystick.baseGroup = baseGroup;
            joystick.knobGroup = knobGroup;

            RectTransform fire = MakeRect("FireButton", safe);
            fire.anchorMin = new Vector2(1f, 0f);
            fire.anchorMax = new Vector2(1f, 0f);
            fire.pivot = new Vector2(0.5f, 0.5f);
            fire.anchoredPosition = new Vector2(-150f, 180f);
            fire.sizeDelta = new Vector2(170f, 170f);
            Image fireImage = fire.gameObject.AddComponent<Image>();
            fireImage.sprite = circleSprite;
            fireImage.color = new Color(0.92f, 0.35f, 0.28f, 0.9f);
            fireImage.raycastTarget = true;

            HoldButton hold = fire.gameObject.AddComponent<HoldButton>();
            hold.targetGraphic = fireImage;
            hold.normalColor = new Color(0.92f, 0.35f, 0.28f, 0.9f);
            hold.pressedColor = new Color(1f, 0.55f, 0.45f, 1f);

            Text fireLabel = MakeText("Label", fire, "开火", 30, Color.white, TextAnchor.MiddleCenter);
            Stretch(fireLabel.rectTransform);

            hud.joystick = joystick;
            hud.fireButton = hold;

            Text hint = MakeText("Hint", safe, "拖动移动 · 快滑闪避", 24, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleCenter);
            hint.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            hint.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            hint.rectTransform.pivot = new Vector2(0.5f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(0f, 250f);
            hint.rectTransform.sizeDelta = new Vector2(700f, 32f);

            return hud;
        }

        private static void SetupLighting()
        {
            Light light = Object.FindObjectOfType<Light>();
            if (light != null && light.type == LightType.Directional)
            {
                light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                light.intensity = 1.05f;
                light.shadows = LightShadows.Soft;
            }
        }

        private static RectTransform MakeRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Text MakeText(string name, Transform parent, string value, int size, Color color, TextAnchor alignment)
        {
            RectTransform rect = MakeRect(name, parent);
            Text text = rect.gameObject.AddComponent<Text>();
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
