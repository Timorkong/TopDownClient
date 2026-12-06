using System.Collections.Generic;
using TopDown.Core;
using TopDown.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TopDown.UI
{
    /// <summary>联网房间面板：大厅列表、创建/加入、准备、开始、离开。仅在联网模式显示。</summary>
    public sealed class RoomPanel : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Hook()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "MainMenu") return;

            ISessionService session;
            if (!ServiceLocator.TryGet<ISessionService>(out session) || !session.IsOnline) return;
            if (FindObjectOfType<RoomPanel>() != null) return;

            new GameObject("RoomPanel").AddComponent<RoomPanel>();
        }

        private IRoomService roomService;
        private INetworkService network;
        private IGameFlow flow;
        private ISessionService session;

        private readonly List<OnlineRoom> rooms = new List<OnlineRoom>();
        private OnlineRoom current;
        private string joinCode = string.Empty;
        private string status = "Connecting...";
        private bool busy;
        private Vector2 scroll;

        private void Start()
        {
            ServiceLocator.TryGet<IRoomService>(out roomService);
            ServiceLocator.TryGet<INetworkService>(out network);
            ServiceLocator.TryGet<IGameFlow>(out flow);
            ServiceLocator.TryGet<ISessionService>(out session);

            if (roomService == null)
            {
                status = "Room service unavailable";
                return;
            }

            roomService.RoomsUpdated += OnRooms;
            roomService.RoomChanged += OnRoom;
            roomService.Error += OnError;
            roomService.BattleStarted += OnBattleStarted;
            _ = roomService.RefreshRoomsAsync();
        }

        private void OnDestroy()
        {
            if (roomService == null) return;
            roomService.RoomsUpdated -= OnRooms;
            roomService.RoomChanged -= OnRoom;
            roomService.Error -= OnError;
            roomService.BattleStarted -= OnBattleStarted;
        }

        private void OnRooms(List<OnlineRoom> list)
        {
            rooms.Clear();
            rooms.AddRange(list);
        }

        private void OnRoom(OnlineRoom room)
        {
            current = room;
        }

        private void OnError(string message)
        {
            status = message;
            busy = false;
        }

        private void OnBattleStarted(BattleLaunchInfo launch)
        {
            status = "Battle starting... seed=" + launch.Seed;
            if (flow != null) flow.SwitchTo(GameMode.Battle);
        }

        private void OnGUI()
        {
            if (roomService == null) return;

            float width = Mathf.Min(Screen.width * 0.9f, 620f);
            float height = Mathf.Min(Screen.height * 0.8f, 820f);
            Rect area = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.Box(area, "ONLINE ROOM");
            GUILayout.BeginArea(new Rect(area.x + 24f, area.y + 40f, area.width - 48f, area.height - 64f));

            GUILayout.Label("Player: " + (session != null ? session.Nickname : "-") +
                            "   Server frame: " + (network != null ? network.LastServerFrame.ToString() : "0"));
            GUILayout.Label("Status: " + status);
            GUILayout.Space(8f);

            if (current == null)
            {
                DrawLobby();
            }
            else
            {
                DrawRoom();
            }

            GUILayout.EndArea();
        }

        private void DrawLobby()
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Refresh", GUILayout.Height(34f)))
            {
                status = "Refreshing...";
                _ = roomService.RefreshRoomsAsync();
            }

            if (GUILayout.Button("Create Room", GUILayout.Height(34f)))
            {
                status = "Creating...";
                _ = roomService.CreateRoomAsync(session != null ? session.Nickname + "'s room" : "Room", 4);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8f);
            GUILayout.Label("Rooms:");
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(280f));
            if (rooms.Count == 0)
            {
                GUILayout.Label("No rooms yet.");
            }

            for (int i = 0; i < rooms.Count; i++)
            {
                OnlineRoom room = rooms[i];
                GUILayout.BeginHorizontal("box");
                GUILayout.Label(room.Name + "  [" + room.RoomId + "]  " + room.Players.Count + "/" + room.MaxPlayers);
                if (GUILayout.Button("Join", GUILayout.Width(90f)))
                {
                    status = "Joining...";
                    _ = roomService.JoinRoomAsync(room.RoomId);
                }
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Code:", GUILayout.Width(50f));
            joinCode = GUILayout.TextField(joinCode ?? string.Empty, 8, GUILayout.Width(140f));
            if (GUILayout.Button("Join by Code", GUILayout.Width(140f)))
            {
                status = "Joining...";
                _ = roomService.JoinRoomAsync(joinCode);
            }
            GUILayout.EndHorizontal();
        }

        private void DrawRoom()
        {
            GUILayout.Label("Room: " + current.Name + "  [" + current.RoomId + "]");
            GUILayout.Label("Players " + current.Players.Count + "/" + current.MaxPlayers);

            for (int i = 0; i < current.Players.Count; i++)
            {
                OnlinePlayer player = current.Players[i];
                GUILayout.Label("  " + player.DisplayName +
                                (player.Host ? "  (host)" : string.Empty) +
                                (player.Ready ? "  READY" : "  ..."));
            }

            GUILayout.Space(10f);
            bool selfReady = false;
            bool selfHost = false;
            if (network != null)
            {
                for (int i = 0; i < current.Players.Count; i++)
                {
                    if (current.Players[i].PlayerId == network.PlayerId)
                    {
                        selfReady = current.Players[i].Ready;
                        selfHost = current.Players[i].Host;
                    }
                }
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(selfReady ? "Cancel Ready" : "Ready", GUILayout.Height(40f)))
            {
                _ = roomService.SetReadyAsync(!selfReady);
            }

            if (GUILayout.Button("Leave", GUILayout.Height(40f)))
            {
                _ = roomService.LeaveRoomAsync();
                current = null;
                status = "Left room";
            }
            GUILayout.EndHorizontal();

            if (selfHost)
            {
                GUILayout.Space(6f);
                if (GUILayout.Button("Start Battle", GUILayout.Height(46f)))
                {
                    _ = roomService.StartBattleAsync();
                }
            }
            else
            {
                GUILayout.Label("Waiting for host to start...");
            }
        }
    }
}
