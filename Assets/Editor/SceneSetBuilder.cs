using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TopDown.Data;
using TopDown.Managers;
using TopDown.UI;

namespace TopDown.EditorTools
{
    /// <summary>生成/刷新 Enter / MainMenu / Town / Battle 场景集与 Build Settings。</summary>
    public static class SceneSetBuilder
    {
        private const string SceneDir = "Assets/Data/Scenes";
        private const string EnterPath = SceneDir + "/Enter.unity";
        private const string LoginPath = SceneDir + "/Login.unity";
        private const string MainMenuPath = SceneDir + "/MainMenu.unity";
        private const string TownPath = SceneDir + "/Town.unity";
        private const string BattlePath = SceneDir + "/Battle.unity";
        private const string SamplePath = "Assets/Scenes/SampleScene.unity";

        [MenuItem("Tools/Scenes/Build Scene Set")]
        public static void Build()
        {
            EnsureFolder();

            BuildBattle();
            BuildEnter();
            BuildLogin();
            BuildMainMenu();
            BuildTown();
            SetBuildSettings();
            BackupAndRemoveSampleScene();

            EditorSceneManager.OpenScene(EnterPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneSet] Enter / Login / MainMenu / Town / Battle 已生成并写入 Build Settings。");
        }

        private static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
            if (!AssetDatabase.IsValidFolder(SceneDir)) AssetDatabase.CreateFolder("Assets/Data", "Scenes");
        }

        // ── Battle ────────────────────────────────────────────────────────────
        private static void BuildBattle()
        {
            Scene scene;
            if (File.Exists(Absolute(BattlePath)))
            {
                scene = EditorSceneManager.OpenScene(BattlePath);
            }
            else
            {
                scene = EditorSceneManager.OpenScene(SamplePath);
                EditorSceneManager.SaveScene(scene, BattlePath);
            }

            GameObject game = GameObject.Find("Game");
            if (game != null) Object.DestroyImmediate(game);

            GameObject player = GameObject.Find("Player");
            if (player != null && player.GetComponent<TopDown.View.PlayerVitalsBinder>() == null)
            {
                player.AddComponent<TopDown.View.PlayerVitalsBinder>();
            }

            EnsureEventSystem();
            BuildExitCanvas();
            BuildBattleHud();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static void BuildExitCanvas()
        {
            GameObject old = GameObject.Find("BattleExitCanvas");
            if (old != null) Object.DestroyImmediate(old);

            Canvas canvas = CreateCanvas("BattleExitCanvas", 50);
            CreateText(canvas.transform, "Title", "战斗", 34, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(300f, 60f));
            CreateButton(canvas.transform, "ExitBattleButton", "退出战斗", GameMode.Town,
                new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(360f, 100f));
        }

        // ── Battle HUD ────────────────────────────────────────────────────────
        private static void BuildBattleHud()
        {
            GameObject old = GameObject.Find("BattleHudCanvas");
            if (old != null) Object.DestroyImmediate(old);

            Canvas canvas = CreateCanvas("BattleHudCanvas", 20);

            Image backdrop = NewImage("VitalsBackdrop", canvas.transform, new Color(0f, 0f, 0f, 0.35f));
            Place((RectTransform)backdrop.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(20f, -24f), new Vector2(680f, 150f));

            RectTransform stats = NewRect("Vitals", canvas.transform);
            Place(stats, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(640f, 150f));

            Image hpBackground = NewImage("HpBar", stats, new Color(0f, 0f, 0f, 0.5f));
            Place((RectTransform)hpBackground.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(110f, -2f), new Vector2(520f, 28f));

            Image hpFill = NewImage("Fill", hpBackground.transform, new Color(0.86f, 0.26f, 0.26f, 1f));
            Stretch(hpFill.rectTransform);
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpFill.fillAmount = 1f;

            Text hpName = Label(hpBackground.transform, "Name", "生命", 20, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            Stretch(hpName.rectTransform);
            hpName.rectTransform.offsetMin = new Vector2(12f, 0f);
            hpName.rectTransform.offsetMax = new Vector2(-160f, 0f);

            Text hpValue = Label(hpBackground.transform, "Value", "100 / 100", 18, Color.white, TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            Stretch(hpValue.rectTransform);
            hpValue.rectTransform.offsetMin = new Vector2(12f, 0f);
            hpValue.rectTransform.offsetMax = new Vector2(-12f, 0f);

            Image staminaBackground = NewImage("StaminaBar", stats, new Color(0f, 0f, 0f, 0.5f));
            Place((RectTransform)staminaBackground.transform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(110f, -58f), new Vector2(520f, 22f));

            Image staminaFill = NewImage("Fill", staminaBackground.transform, new Color(0.33f, 0.85f, 0.5f, 1f));
            Stretch(staminaFill.rectTransform);
            staminaFill.type = Image.Type.Filled;
            staminaFill.fillMethod = Image.FillMethod.Horizontal;
            staminaFill.fillAmount = 1f;

            Text staminaName = Label(staminaBackground.transform, "Name", "体力", 16, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            Stretch(staminaName.rectTransform);
            staminaName.rectTransform.offsetMin = new Vector2(12f, 0f);
            staminaName.rectTransform.offsetMax = new Vector2(-160f, 0f);

            Text staminaValue = Label(staminaBackground.transform, "Value", "100 / 100", 16, Color.white, TextAnchor.MiddleRight,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f));
            Stretch(staminaValue.rectTransform);
            staminaValue.rectTransform.offsetMin = new Vector2(12f, 0f);
            staminaValue.rectTransform.offsetMax = new Vector2(-12f, 0f);

            Button settingsButton = CreatePlainButton(canvas.transform, "SettingsButton", "设置",
                new Vector2(1f, 1f), new Vector2(-80f, -70f), new Vector2(110f, 64f));

            RectTransform panel = NewRect("SettingsPanel", canvas.transform);
            Stretch(panel);
            Image dim = panel.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.72f);

            Image body = NewImage("Panel", panel, new Color(0.12f, 0.13f, 0.16f, 0.98f));
            Place(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 520f));

            Label(body.transform, "Title", "设置", 40, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(400f, 60f));

            Button menuButton = CreateModeButton(body.transform, "BackToMenuButton", "返回主菜单", GameMode.MainMenu,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(360f, 84f));

            Button closeButton = CreatePlainButton(body.transform, "CloseSettingsButton", "关闭",
                new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(360f, 84f));

            panel.gameObject.SetActive(false);

            BattleHud hud = canvas.gameObject.AddComponent<BattleHud>();
            hud.healthFill = hpFill;
            hud.staminaFill = staminaFill;
            hud.healthLabel = hpValue;
            hud.staminaLabel = staminaValue;
            hud.settingsButton = settingsButton;
            hud.settingsPanel = panel.gameObject;
            hud.settingsCloseButton = closeButton;

            Debug.Log("[SceneSet] battle HUD built (vitals top-left, settings top-right)");
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Text Label(Transform parent, string name, string content, int size, Color color,
            TextAnchor alignment, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 sizeDelta)
        {
            RectTransform rect = NewRect(name, parent);
            Place(rect, anchor, pivot, position, sizeDelta);

            Text text = rect.gameObject.AddComponent<Text>();
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            rect.gameObject.AddComponent<AutoFont>();
            return text;
        }

        private static Button CreatePlainButton(Transform parent, string name, string label, Vector2 anchor,
            Vector2 position, Vector2 size)
        {
            RectTransform rect = NewRect(name, parent);
            Place(rect, anchor, new Vector2(0.5f, 0.5f), position, size);

            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.16f);

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            Text text = Label(rect, "Label", label, 30, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Stretch(text.rectTransform);
            return button;
        }

        private static Button CreateModeButton(Transform parent, string name, string label, GameMode targetMode,
            Vector2 anchor, Vector2 position, Vector2 size)
        {
            Button button = CreatePlainButton(parent, name, label, anchor, position, size);
            ModeButton modeButton = button.gameObject.AddComponent<ModeButton>();
            modeButton.button = button;
            modeButton.targetMode = targetMode;
            return button;
        }

        // ── Enter ─────────────────────────────────────────────────────────────
        private static void BuildEnter()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject game = new GameObject("Game");
            game.AddComponent<GameManager>();

            BuildLoadingCanvas();

            EditorSceneManager.SaveScene(scene, EnterPath);
        }

        private static void BuildLoadingCanvas()
        {
            Canvas canvas = CreateCanvas("LoadingCanvas", 1000);
            CanvasGroup group = canvas.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;

            Image background = NewImage("Background", canvas.transform, new Color(0.05f, 0.06f, 0.08f, 1f));
            Stretch(background.rectTransform);

            Text label = CreateText(canvas.transform, "Label", "Loading...", 34, Color.white,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(600f, 60f));

            Image barBackground = NewImage("BarBackground", canvas.transform, new Color(1f, 1f, 1f, 0.12f));
            Anchor(barBackground.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(600f, 14f));

            Image barFill = NewImage("BarFill", barBackground.transform, new Color(0.94f, 0.72f, 0.28f, 1f));
            Stretch(barFill.rectTransform);
            barFill.type = Image.Type.Filled;
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillAmount = 0f;

            LoadingScreen screen = canvas.gameObject.AddComponent<LoadingScreen>();
            screen.group = group;
            screen.label = label;
            screen.fill = barFill;
        }


        // ── Login ─────────────────────────────────────────────────────────────
        private static void BuildLogin()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            AddCamera();
            AddLight();
            EnsureEventSystem();

            Canvas canvas = CreateCanvas("LoginCanvas", 10);
            Image background = NewImage("Background", canvas.transform, new Color(0.07f, 0.08f, 0.11f, 1f));
            Stretch(background.rectTransform);

            CreateText(canvas.transform, "Title", "TopDown", 64, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(800f, 100f));
            CreateText(canvas.transform, "Subtitle", "选择运行模式", 30, new Color(0.7f, 0.75f, 0.8f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(700f, 50f));

            InputField nickname = CreateInputField(canvas.transform, new Vector2(0f, -340f));
            InputField server = CreateInputField(canvas.transform, new Vector2(0f, -440f));
            server.characterLimit = 64;
            server.text = "ws://127.0.0.1:7777/ws";

            Button localButton = CreatePlainButton(canvas.transform, "LocalButton", "本地模式",
                new Vector2(0.5f, 1f), new Vector2(0f, -560f), new Vector2(520f, 96f));
            Button onlineButton = CreatePlainButton(canvas.transform, "OnlineButton", "联网模式",
                new Vector2(0.5f, 1f), new Vector2(0f, -680f), new Vector2(520f, 96f));

            Text status = CreateText(canvas.transform, "Status", "选择运行模式", 22,
                new Color(0.7f, 0.75f, 0.8f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0f, -790f), new Vector2(800f, 40f));

            LoginScreen screen = canvas.gameObject.AddComponent<LoginScreen>();
            screen.nicknameInput = nickname;
            screen.serverInput = server;
            screen.localButton = localButton;
            screen.onlineButton = onlineButton;
            screen.statusText = status;

            EditorSceneManager.SaveScene(scene, LoginPath);
        }

        private static InputField CreateInputField(Transform parent, Vector2 position)
        {
            RectTransform rect = NewRect("NicknameInput", parent);
            Place(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), position, new Vector2(560f, 84f));

            Image background = rect.gameObject.AddComponent<Image>();
            background.color = new Color(1f, 1f, 1f, 0.12f);

            InputField field = rect.gameObject.AddComponent<InputField>();
            field.targetGraphic = background;
            field.characterLimit = 16;

            Text text = Label(rect, "Text", "", 28, Color.white, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(20f, 0f);
            text.rectTransform.offsetMax = new Vector2(-20f, 0f);

            Text placeholder = Label(rect, "Placeholder", "输入昵称（可选）", 26, new Color(1f, 1f, 1f, 0.35f),
                TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            Stretch(placeholder.rectTransform);
            placeholder.rectTransform.offsetMin = new Vector2(20f, 0f);
            placeholder.rectTransform.offsetMax = new Vector2(-20f, 0f);

            field.textComponent = text;
            field.placeholder = placeholder;
            return field;
        }

        // ── MainMenu ──────────────────────────────────────────────────────────
        private static void BuildMainMenu()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            AddCamera();
            AddLight();
            EnsureEventSystem();

            Canvas canvas = CreateCanvas("MainMenuCanvas", 10);
            CreateText(canvas.transform, "Title", "TopDown", 64, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 140f), new Vector2(800f, 100f));
            CreateButton(canvas.transform, "StartGameButton", "开始游戏", GameMode.Town,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(420f, 120f));

            BuildRoomCanvas();
            EditorSceneManager.SaveScene(scene, MainMenuPath);
        }

        // ── Room UI ───────────────────────────────────────────────────────────
        private static void BuildRoomCanvas()
        {
            GameObject old = GameObject.Find("RoomCanvas");
            if (old != null) Object.DestroyImmediate(old);

            Canvas canvas = CreateCanvas("RoomCanvas", 20);
            RoomPanel panel = canvas.gameObject.AddComponent<RoomPanel>();

            Image background = NewImage("Background", canvas.transform, new Color(0.05f, 0.06f, 0.08f, 1f));
            Stretch(background.rectTransform);

            // 大厅
            RectTransform lobby = NewRect("LobbyPanel", canvas.transform);
            Stretch(lobby);

            Label(lobby, "Title", "房间列表", 44, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(700f, 70f));

            RectTransform scrollRoot = NewRect("RoomList", lobby);
            Place(scrollRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 60f), new Vector2(940f, 760f));
            Image scrollBg = scrollRoot.gameObject.AddComponent<Image>();
            scrollBg.color = new Color(1f, 1f, 1f, 0.04f);
            ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;

            RectTransform viewport = NewRect("Viewport", scrollRoot);
            Stretch(viewport);
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(1f, 1f, 1f, 0.01f);
            Mask mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            RectTransform content = NewRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);
            VerticalLayoutGroup layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.padding = new RectOffset(12, 12, 12, 12);
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scroll.viewport = viewport;
            scroll.content = content;

            Button createButton = CreatePlainButton(lobby, "CreateRoomButton", "创建房间",
                new Vector2(0.5f, 0f), new Vector2(-170f, 170f), new Vector2(300f, 90f));
            Button refreshButton = CreatePlainButton(lobby, "RefreshButton", "刷新",
                new Vector2(0.5f, 0f), new Vector2(170f, 170f), new Vector2(300f, 90f));

            // 创建面板
            RectTransform create = NewRect("CreatePanel", canvas.transform);
            Stretch(create);
            Image createBg = create.gameObject.AddComponent<Image>();
            createBg.color = new Color(0.05f, 0.06f, 0.08f, 1f);

            Label(create, "Title", "创建房间", 44, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(600f, 70f));

            InputField roomName = CreateInputField(create, new Vector2(0f, -300f));

            Button confirm = CreatePlainButton(create, "ConfirmCreateButton", "创建",
                new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(360f, 90f));
            Button cancel = CreatePlainButton(create, "CancelCreateButton", "取消",
                new Vector2(0.5f, 0.5f), new Vector2(0f, -180f), new Vector2(360f, 90f));

            // 房间面板
            RectTransform room = NewRect("RoomPanel", canvas.transform);
            Stretch(room);
            Image roomBg = room.gameObject.AddComponent<Image>();
            roomBg.color = new Color(0.05f, 0.06f, 0.08f, 1f);

            Text roomTitle = Label(room, "RoomTitle", "房间", 40, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(800f, 60f));
            Text roomCode = Label(room, "RoomCode", "房号", 26, new Color(0.75f, 0.8f, 0.85f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -130f), new Vector2(600f, 40f));
            Text roomStatus = Label(room, "RoomStatus", "", 24, new Color(0.8f, 0.85f, 0.9f), TextAnchor.MiddleCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(800f, 40f));

            Text[] slotNames = new Text[4];
            Text[] slotStates = new Text[4];
            for (int i = 0; i < 4; i++)
            {
                Image slot = NewImage("Slot" + i, room, new Color(1f, 1f, 1f, 0.07f));
                Place((RectTransform)slot.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -250f - i * 110f), new Vector2(900f, 92f));

                slotNames[i] = Label(slot.transform, "Name", (i + 1) + " 号位：等待玩家加入", 26, Color.white,
                    TextAnchor.MiddleLeft, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f));
                Stretch(slotNames[i].rectTransform);
                slotNames[i].rectTransform.offsetMin = new Vector2(24f, 0f);
                slotNames[i].rectTransform.offsetMax = new Vector2(-220f, 0f);

                slotStates[i] = Label(slot.transform, "State", "-", 24, new Color(0.8f, 0.8f, 0.8f),
                    TextAnchor.MiddleRight, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(0f, 0f));
                Stretch(slotStates[i].rectTransform);
                slotStates[i].rectTransform.offsetMin = new Vector2(24f, 0f);
                slotStates[i].rectTransform.offsetMax = new Vector2(-24f, 0f);
            }

            Button ready = CreatePlainButton(room, "ReadyButton", "准备",
                new Vector2(0.5f, 0f), new Vector2(-340f, 190f), new Vector2(300f, 90f));
            Button start = CreatePlainButton(room, "StartButton", "开始游戏",
                new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(300f, 90f));
            Button leave = CreatePlainButton(room, "LeaveButton", "离开房间",
                new Vector2(0.5f, 0f), new Vector2(340f, 190f), new Vector2(300f, 90f));
            Text readyLabel = ready.transform.Find("Label").GetComponent<Text>();

            Text status = Label(canvas.transform, "Status", "", 24, new Color(0.85f, 0.85f, 0.85f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(1000f, 40f));

            panel.lobbyRoot = lobby.gameObject;
            panel.createRoot = create.gameObject;
            panel.roomRoot = room.gameObject;
            panel.roomListContent = content;
            panel.roomNameInput = roomName;
            panel.statusText = status;
            panel.roomTitle = roomTitle;
            panel.roomCode = roomCode;
            panel.roomStatus = roomStatus;
            panel.slotNames = slotNames;
            panel.slotStates = slotStates;
            panel.refreshButton = refreshButton;
            panel.createRoomButton = createButton;
            panel.confirmCreateButton = confirm;
            panel.cancelCreateButton = cancel;
            panel.readyButton = ready;
            panel.startButton = start;
            panel.leaveButton = leave;
            panel.readyButtonLabel = readyLabel;

            create.gameObject.SetActive(false);
            room.gameObject.SetActive(false);
        }

        // ── Town ──────────────────────────────────────────────────────────────
        private static void BuildTown()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            AddCamera();
            AddLight();
            EnsureEventSystem();
            AddGround();

            Canvas canvas = CreateCanvas("TownCanvas", 10);
            CreateText(canvas.transform, "Title", "城镇", 48, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 160f), new Vector2(600f, 80f));
            CreateButton(canvas.transform, "EnterDungeonButton", "进入副本", GameMode.Battle,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(420f, 120f));

            EditorSceneManager.SaveScene(scene, TownPath);
        }

        // ── Common ────────────────────────────────────────────────────────────
        private static Canvas CreateCanvas(string name, int sortingOrder)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            return canvas;
        }

        private static void AddCamera()
        {
            GameObject go = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            go.tag = "MainCamera";
            Camera camera = go.GetComponent<Camera>();
            camera.fieldOfView = 55f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.11f, 0.13f, 0.17f, 1f);
            go.transform.position = new Vector3(0f, 3.5f, -7f);
            go.transform.LookAt(new Vector3(0f, 1f, 0f));
        }

        private static void AddLight()
        {
            GameObject go = new GameObject("Directional Light", typeof(Light));
            Light light = go.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindObjectOfType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }

        private static void AddGround()
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(4f, 1f, 4f);

            Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Materials/Ground.mat");
            if (material != null) ground.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = color;
            return image;
        }

        private static Text CreateText(Transform parent, string name, string content, int size, Color color,
            TextAnchor alignment, Vector2 anchor, Vector2 position, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Text text = go.AddComponent<Text>();
            text.text = content;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            go.AddComponent<AutoFont>();

            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = sizeDelta;
            return text;
        }

        private static void CreateButton(Transform parent, string name, string label, GameMode targetMode,
            Vector2 anchor, Vector2 position, Vector2 sizeDelta)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            Image image = go.AddComponent<Image>();
            image.color = new Color(0.94f, 0.72f, 0.28f, 0.95f);

            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;

            ModeButton modeButton = go.AddComponent<ModeButton>();
            modeButton.button = button;
            modeButton.targetMode = targetMode;

            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = sizeDelta;

            Text text = CreateText(go.transform, "Label", label, 36, new Color(0.1f, 0.1f, 0.12f),
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, sizeDelta);
            Stretch(text.rectTransform);
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static void SetBuildSettings()
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(EnterPath, true),
                new EditorBuildSettingsScene(LoginPath, true),
                new EditorBuildSettingsScene(MainMenuPath, true),
                new EditorBuildSettingsScene(TownPath, true),
                new EditorBuildSettingsScene(BattlePath, true),
            };
        }

        private static void BackupAndRemoveSampleScene()
        {
            if (!File.Exists(Absolute(SamplePath))) return;

            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string backupDir = Path.Combine(projectRoot, "backup/scene-split");
                Directory.CreateDirectory(backupDir);
                File.Copy(Absolute(SamplePath), Path.Combine(backupDir, "SampleScene.unity"), true);

                AssetDatabase.DeleteAsset(SamplePath);
                if (AssetDatabase.IsValidFolder("Assets/Scenes") && Directory.GetFiles(Absolute("Assets/Scenes")).Length <= 1)
                {
                    AssetDatabase.DeleteAsset("Assets/Scenes");
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogWarning("[SceneSet] SampleScene 备份/删除失败：" + exception.Message);
            }
        }

        private static string Absolute(string assetPath)
        {
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
        }
    }
}
