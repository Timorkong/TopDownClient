using System.Collections.Generic;
using TopDown.Core;
using TopDown.Data;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TopDown.UI
{
    /// <summary>联网房间 UI：大厅列表、创建房间、4 个固定座位、准备/开始/离开。</summary>
    public sealed class RoomPanel : MonoBehaviour
    {
        public GameObject lobbyRoot;
        public GameObject createRoot;
        public GameObject roomRoot;
        public Transform roomListContent;
        public InputField roomNameInput;
        public Text statusText;

        public Text roomTitle;
        public Text roomCode;
        public Text roomStatus;
        public Text[] slotNames = new Text[4];
        public Text[] slotStates = new Text[4];

        public Button refreshButton;
        public Button createRoomButton;
        public Button confirmCreateButton;
        public Button cancelCreateButton;
        public Button readyButton;
        public Button startButton;
        public Button leaveButton;
        public Text readyButtonLabel;

        private IRoomService roomService;
        private INetworkService network;
        private IGameFlow flow;
        private ISessionService session;

        private readonly List<OnlineRoom> rooms = new List<OnlineRoom>();
        private OnlineRoom current;
        private readonly List<GameObject> roomRows = new List<GameObject>();

        private void Start()
        {
            ServiceLocator.TryGet<IRoomService>(out roomService);
            ServiceLocator.TryGet<INetworkService>(out network);
            ServiceLocator.TryGet<IGameFlow>(out flow);
            ServiceLocator.TryGet<ISessionService>(out session);

            if (roomService == null || session == null || !session.IsOnline)
            {
                gameObject.SetActive(false);
                return;
            }

            roomService.RoomsUpdated += OnRooms;
            roomService.RoomChanged += OnRoom;
            roomService.RoomLeft += OnRoomLeft;
            roomService.Error += OnError;
            roomService.BattleStarted += OnBattleStarted;

            WireButtons();
            ShowLobby();
            _ = roomService.RefreshRoomsAsync();
        }

        private void OnDestroy()
        {
            if (roomService == null) return;
            roomService.RoomsUpdated -= OnRooms;
            roomService.RoomChanged -= OnRoom;
            roomService.RoomLeft -= OnRoomLeft;
            roomService.Error -= OnError;
            roomService.BattleStarted -= OnBattleStarted;
        }

        private void WireButtons()
        {
            if (refreshButton != null) refreshButton.onClick.AddListener(() => _ = roomService.RefreshRoomsAsync());
            if (createRoomButton != null) createRoomButton.onClick.AddListener(ShowCreate);
            if (cancelCreateButton != null) cancelCreateButton.onClick.AddListener(ShowLobby);
            if (confirmCreateButton != null) confirmCreateButton.onClick.AddListener(ConfirmCreate);
            if (readyButton != null) readyButton.onClick.AddListener(ToggleReady);
            if (startButton != null) startButton.onClick.AddListener(() => _ = roomService.StartBattleAsync());
            if (leaveButton != null) leaveButton.onClick.AddListener(() => _ = roomService.LeaveRoomAsync());
        }

        private void ShowLobby()
        {
            current = null;
            SetPanel(lobby: true, create: false, room: false);
            RebuildRoomList();
            SetStatus("选择房间加入，或创建一个新房间");
        }

        private void ShowCreate()
        {
            SetPanel(lobby: false, create: true, room: false);
            if (roomNameInput != null)
            {
                roomNameInput.text = session != null ? session.Nickname + " 的房间" : "Room";
            }
            SetStatus("输入房间名并创建");
        }

        private void ConfirmCreate()
        {
            string name = roomNameInput != null ? roomNameInput.text : string.Empty;
            SetStatus("创建中...");
            _ = roomService.CreateRoomAsync(name, 4);
        }

        private void ShowRoom()
        {
            SetPanel(lobby: false, create: false, room: true);
            UpdateRoomViews();
        }

        private void SetPanel(bool lobby, bool create, bool room)
        {
            if (lobbyRoot != null) lobbyRoot.SetActive(lobby);
            if (createRoot != null) createRoot.SetActive(create);
            if (roomRoot != null) roomRoot.SetActive(room);
        }

        private void OnRooms(List<OnlineRoom> list)
        {
            rooms.Clear();
            rooms.AddRange(list);
            if (current == null) RebuildRoomList();
        }

        private void OnRoom(OnlineRoom room)
        {
            current = room;
            ShowRoom();
            SetStatus(string.Empty);
        }

        private void OnRoomLeft()
        {
            ShowLobby();
            _ = roomService.RefreshRoomsAsync();
        }

        private void OnError(string message)
        {
            SetStatus(message);
        }

        private void OnBattleStarted(BattleLaunchInfo launch)
        {
            SetStatus("战斗开始，seed=" + launch.Seed);
            if (flow != null) flow.SwitchTo(GameMode.Battle);
        }

        private void RebuildRoomList()
        {
            for (int i = 0; i < roomRows.Count; i++)
            {
                if (roomRows[i] != null) Destroy(roomRows[i]);
            }
            roomRows.Clear();

            if (roomListContent == null) return;

            if (rooms.Count == 0)
            {
                GameObject empty = new GameObject("Empty", typeof(RectTransform));
                empty.transform.SetParent(roomListContent, false);
                Text label = empty.AddComponent<Text>();
                label.text = "暂无房间，点击「创建房间」开始";
                label.fontSize = 24;
                label.color = new Color(0.7f, 0.75f, 0.8f);
                label.alignment = TextAnchor.MiddleCenter;
                empty.AddComponent<AutoFont>();
                LayoutElement element = empty.AddComponent<LayoutElement>();
                element.preferredHeight = 120f;
                roomRows.Add(empty);
                return;
            }

            for (int i = 0; i < rooms.Count; i++) roomRows.Add(CreateRoomRow(rooms[i]));
        }

        private GameObject CreateRoomRow(OnlineRoom room)
        {
            GameObject row = new GameObject("Room_" + room.RoomId, typeof(RectTransform));
            row.transform.SetParent(roomListContent, false);
            Image background = row.AddComponent<Image>();
            background.color = new Color(1f, 1f, 1f, 0.08f);
            LayoutElement layout = row.AddComponent<LayoutElement>();
            layout.preferredHeight = 100f;

            string hostName = room.HostId;
            for (int i = 0; i < room.Players.Count; i++)
            {
                if (room.Players[i].Host) hostName = room.Players[i].DisplayName;
            }

            bool joinable = room.Phase == OnlineRoomPhase.Waiting && room.Players.Count < room.MaxPlayers;

            Text label = CreateLabel(row.transform, "Info",
                room.Name + "   [" + room.RoomId + "]\n" +
                "房主 " + hostName + "   " + room.Players.Count + "/" + room.MaxPlayers +
                (room.Phase == OnlineRoomPhase.InBattle ? "   战斗中" : "   等待中"),
                22, TextAnchor.MiddleLeft);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(16f, 0f);
            labelRect.offsetMax = new Vector2(-130f, 0f);

            Button join = CreateButton(row.transform, "Join", joinable ? "加入" : "不可加入");
            join.interactable = joinable;
            RectTransform joinRect = (RectTransform)join.transform;
            joinRect.anchorMin = new Vector2(1f, 0.5f);
            joinRect.anchorMax = new Vector2(1f, 0.5f);
            joinRect.pivot = new Vector2(1f, 0.5f);
            joinRect.anchoredPosition = new Vector2(-16f, 0f);
            joinRect.sizeDelta = new Vector2(100f, 56f);
            join.onClick.AddListener(() =>
            {
                SetStatus("加入中...");
                _ = roomService.JoinRoomAsync(room.RoomId);
            });

            return row;
        }

        private void UpdateRoomViews()
        {
            if (current == null) return;

            if (roomTitle != null) roomTitle.text = current.Name;
            if (roomCode != null) roomCode.text = "房号 " + current.RoomId;
            if (roomStatus != null)
            {
                roomStatus.text = current.Phase == OnlineRoomPhase.InBattle
                    ? "战斗中"
                    : "等待玩家加入（" + current.Players.Count + "/" + current.MaxPlayers + "）";
            }

            for (int seat = 0; seat < 4; seat++)
            {
                OnlinePlayer player = FindSeat(seat);
                if (slotNames != null && seat < slotNames.Length && slotNames[seat] != null)
                {
                    slotNames[seat].text = player == null
                        ? (seat + 1) + " 号位：等待玩家加入"
                        : (seat + 1) + " 号位：" + player.DisplayName + (player.Host ? "  [房主]" : string.Empty);
                    slotNames[seat].color = player == null ? new Color(0.6f, 0.65f, 0.7f) : Color.white;
                }

                if (slotStates != null && seat < slotStates.Length && slotStates[seat] != null)
                {
                    slotStates[seat].text = player == null
                        ? "-"
                        : (player.Ready ? "已准备" : "未准备");
                    slotStates[seat].color = player != null && player.Ready
                        ? new Color(0.4f, 0.9f, 0.55f)
                        : new Color(0.8f, 0.8f, 0.8f);
                }
            }

            bool selfReady = false;
            bool selfHost = false;
            for (int i = 0; i < current.Players.Count; i++)
            {
                if (network != null && current.Players[i].PlayerId == network.PlayerId)
                {
                    selfReady = current.Players[i].Ready;
                    selfHost = current.Players[i].Host;
                }
            }

            if (readyButton != null) readyButton.interactable = true;
            if (readyButtonLabel != null) readyButtonLabel.text = selfReady ? "取消准备" : "准备";
            if (startButton != null)
            {
                startButton.gameObject.SetActive(selfHost);
                startButton.interactable = selfHost && AllOthersReady();
            }
        }

        private bool AllOthersReady()
        {
            for (int i = 0; i < current.Players.Count; i++)
            {
                OnlinePlayer player = current.Players[i];
                if (!player.Host && !player.Ready) return false;
            }
            return true;
        }

        private OnlinePlayer FindSeat(int seat)
        {
            for (int i = 0; i < current.Players.Count; i++)
            {
                if (current.Players[i].Seat == seat) return current.Players[i];
            }
            return null;
        }

        private void ToggleReady()
        {
            bool selfReady = false;
            if (network != null)
            {
                for (int i = 0; i < current.Players.Count; i++)
                {
                    if (current.Players[i].PlayerId == network.PlayerId) selfReady = current.Players[i].Ready;
                }
            }
            _ = roomService.SetReadyAsync(!selfReady);
        }

        private void SetStatus(string message)
        {
            if (statusText != null) statusText.text = message;
        }

        private static Text CreateLabel(Transform parent, string name, string content, int size, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.text = content;
            text.fontSize = size;
            text.color = Color.white;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            go.AddComponent<AutoFont>();
            return text;
        }

        private static Button CreateButton(Transform parent, string name, string label)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Image image = go.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.18f);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;

            Text text = CreateLabel(go.transform, "Label", label, 22, TextAnchor.MiddleCenter);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return button;
        }
    }
}
