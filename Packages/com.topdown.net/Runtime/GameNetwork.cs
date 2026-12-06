using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using Google.Protobuf;
using TopDown.Core;
using TopDown.Data;
using TopDown.Proto;
using UnityEngine;

namespace TopDown.Net
{
    /// <summary>WebSocket 客户端：登录、房间、帧输入上传。</summary>
    public sealed class GameNetwork : INetworkService, IRoomService
    {
        private const int MaxFrameBytes = 1024 * 1024;

        private ClientWebSocket socket;
        private CancellationTokenSource cancellation;
        private Task receiveTask;
        private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
        private readonly ConcurrentQueue<Action> mainThread = new ConcurrentQueue<Action>();
        private readonly List<OnlineRoom> rooms = new List<OnlineRoom>();

        private TaskCompletionSource<LoginResponse> loginTcs;
        private TaskCompletionSource<RoomListResponse> listTcs;
        private NetworkRunner runner;
        private int frameCounter;

        public bool IsConnected
        {
            get { return socket != null && socket.State == WebSocketState.Open; }
        }

        public string PlayerId { get; private set; } = string.Empty;
        public string Nickname { get; private set; } = string.Empty;
        public int LastServerFrame { get; private set; }
        public bool HasBattleLaunch { get; private set; }
        public BattleLaunchInfo Launch { get; private set; }
        public event Action<FrameCommand> FrameReceived;

        public event Action<List<OnlineRoom>> RoomsUpdated;
        public event Action<OnlineRoom> RoomChanged;
        public event Action<string> Error;
        public event Action<BattleLaunchInfo> BattleStarted;

        public GameNetwork()
        {
            PlayerId = string.Empty;
            Nickname = string.Empty;
            runner = NetworkRunner.Create(Drain);
        }

        public async Task<bool> ConnectAndLoginAsync(string url, string nickname)
        {
            Disconnect();
            runner = NetworkRunner.Create(Drain);

            try
            {
                socket = new ClientWebSocket();
                cancellation = new CancellationTokenSource();
                await socket.ConnectAsync(new Uri(url), cancellation.Token);

                receiveTask = Task.Run(() => ReceiveLoop(cancellation.Token));

                loginTcs = new TaskCompletionSource<LoginResponse>();
                Send(new ClientMessage
                {
                    Login = new LoginRequest { Nickname = nickname, ClientVersion = "0.1" }
                });

                LoginResponse response = await Wait(loginTcs.Task, 8000);
                if (response == null || response.Code != 0)
                {
                    RaiseError(response == null ? "登录超时" : response.Message);
                    Disconnect();
                    return false;
                }

                PlayerId = response.PlayerId;
                Nickname = response.DisplayName;
                Debug.Log("[Net] logged in " + PlayerId + " " + Nickname);
                return true;
            }
            catch (Exception exception)
            {
                RaiseError("连接失败：" + exception.Message);
                Disconnect();
                return false;
            }
        }

        public void Disconnect()
        {
            try
            {
                cancellation?.Cancel();
            }
            catch
            {
            }

            try
            {
                socket?.Dispose();
            }
            catch
            {
            }

            socket = null;
            cancellation = null;
            receiveTask = null;
            PlayerId = string.Empty;
            Nickname = string.Empty;
        }

        public void SendFrameInput(int frameNumber, int moveX, int moveY, bool fire, bool dodge)
        {
            if (!IsConnected || string.IsNullOrEmpty(PlayerId)) return;

            FrameInput frame = new FrameInput { Frame = frameNumber };
            frame.Inputs.Add(new PlayerFrameInput
            {
                PlayerId = PlayerId,
                MoveX = moveX,
                MoveY = moveY,
                Fire = fire,
                Dodge = dodge,
            });

            Send(new ClientMessage { FrameInput = frame });
        }

        public Task RefreshRoomsAsync()
        {
            listTcs = new TaskCompletionSource<RoomListResponse>();
            Send(new ClientMessage { ListRooms = new ListRoomsRequest() });
            return listTcs.Task;
        }

        public Task CreateRoomAsync(string name, int maxPlayers)
        {
            Send(new ClientMessage
            {
                CreateRoom = new CreateRoomRequest
                {
                    Name = string.IsNullOrEmpty(name) ? Nickname + " 的房间" : name,
                    MaxPlayers = Mathf.Clamp(maxPlayers, 1, 4),
                }
            });
            return Task.CompletedTask;
        }

        public Task JoinRoomAsync(string roomId)
        {
            Send(new ClientMessage { JoinRoom = new JoinRoomRequest { RoomId = roomId ?? string.Empty } });
            return Task.CompletedTask;
        }

        public Task SetReadyAsync(bool ready)
        {
            Send(new ClientMessage { SetReady = new SetReadyRequest { Ready = ready } });
            return Task.CompletedTask;
        }

        public Task StartBattleAsync()
        {
            Send(new ClientMessage { StartBattle = new StartBattleRequest() });
            return Task.CompletedTask;
        }

        public Task LeaveRoomAsync()
        {
            Send(new ClientMessage { LeaveRoom = new LeaveRoomRequest() });
            return Task.CompletedTask;
        }

        private void Send(ClientMessage message)
        {
            if (socket == null || socket.State != WebSocketState.Open) return;

            byte[] bytes = message.ToByteArray();
            CancellationToken token = cancellation != null ? cancellation.Token : CancellationToken.None;
            Task.Run(async () =>
            {
                try
                {
                    await sendLock.WaitAsync(token);
                    try
                    {
                        await FrameCodec.SendAsync(socket, bytes, token);
                    }
                    finally
                    {
                        sendLock.Release();
                    }
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[Net] send failed: " + exception.Message);
                }
            });
        }

        private async Task ReceiveLoop(CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested && socket != null && socket.State == WebSocketState.Open)
                {
                    byte[] payload = await FrameCodec.ReadAsync(socket, token);
                    if (payload == null) break;

                    ServerMessage message = ServerMessage.Parser.ParseFrom(payload);
                    mainThread.Enqueue(() => Handle(message));
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception exception)
            {
                if (!token.IsCancellationRequested)
                {
                    mainThread.Enqueue(() => RaiseError("连接断开：" + exception.Message));
                }
            }
        }

        private void Handle(ServerMessage message)
        {
            switch (message.PayloadCase)
            {
                case ServerMessage.PayloadOneofCase.Login:
                    loginTcs?.TrySetResult(message.Login);
                    break;

                case ServerMessage.PayloadOneofCase.RoomList:
                    rooms.Clear();
                    foreach (RoomInfo info in message.RoomList.Rooms) rooms.Add(ToRoom(info));
                    listTcs?.TrySetResult(message.RoomList);
                    RoomsUpdated?.Invoke(new List<OnlineRoom>(rooms));
                    break;

                case ServerMessage.PayloadOneofCase.RoomOp:
                    if (message.RoomOp.Code != 0)
                    {
                        RaiseError(message.RoomOp.Message);
                    }
                    else if (message.RoomOp.Room != null)
                    {
                        RoomChanged?.Invoke(ToRoom(message.RoomOp.Room));
                    }
                    break;

                case ServerMessage.PayloadOneofCase.RoomState:
                    RoomChanged?.Invoke(ToRoom(message.RoomState.Room));
                    break;

                case ServerMessage.PayloadOneofCase.BattleStart:
                    BattleLaunchInfo launch = new BattleLaunchInfo
                    {
                        Seed = message.BattleStart.Seed,
                        RoomId = message.BattleStart.RoomId,
                        Players = new System.Collections.Generic.List<BattleParticipant>(),
                    };
                    foreach (PlayerInfo player in message.BattleStart.Players)
                    {
                        launch.Players.Add(new BattleParticipant
                        {
                            PlayerId = player.PlayerId,
                            DisplayName = player.DisplayName,
                        });
                    }

                    Launch = launch;
                    HasBattleLaunch = true;
                    BattleStarted?.Invoke(launch);
                    break;

                case ServerMessage.PayloadOneofCase.Frame:
                    LastServerFrame = message.Frame.Frame;
                    FrameCommand command = new FrameCommand { Frame = message.Frame.Frame };
                    foreach (PlayerFrameInput input in message.Frame.Inputs)
                    {
                        command.Inputs.Add(new PlayerCommand
                        {
                            PlayerId = input.PlayerId,
                            MoveX = input.MoveX,
                            MoveY = input.MoveY,
                            Fire = input.Fire,
                            Dodge = input.Dodge,
                        });
                    }
                    FrameReceived?.Invoke(command);
                    break;

                case ServerMessage.PayloadOneofCase.Error:
                    RaiseError(message.Error.Message);
                    break;
            }
        }

        private void Drain()
        {
            while (mainThread.TryDequeue(out Action action))
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        private void RaiseError(string message)
        {
            Debug.LogWarning("[Net] " + message);
            Error?.Invoke(message);
        }

        private static OnlineRoom ToRoom(RoomInfo info)
        {
            OnlineRoom room = new OnlineRoom
            {
                RoomId = info.RoomId,
                Name = info.Name,
                MaxPlayers = info.MaxPlayers,
                Phase = info.State == RoomState.InBattle ? OnlineRoomPhase.InBattle : OnlineRoomPhase.Waiting,
            };

            foreach (PlayerInfo player in info.Players)
            {
                room.Players.Add(new OnlinePlayer
                {
                    PlayerId = player.PlayerId,
                    DisplayName = player.DisplayName,
                    Ready = player.Ready,
                    Host = player.Host,
                });
            }

            return room;
        }

        private static async Task<T> Wait<T>(Task<T> task, int milliseconds) where T : class
        {
            Task completed = await Task.WhenAny(task, Task.Delay(milliseconds));
            return completed == task ? task.Result : null;
        }
    }

    /// <summary>把网络回调切回 Unity 主线程。</summary>
    public sealed class NetworkRunner : MonoBehaviour
    {
        private static NetworkRunner instance;
        private Action tick;

        public static NetworkRunner Create(Action action)
        {
            if (instance == null)
            {
                GameObject go = new GameObject("NetworkRunner");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<NetworkRunner>();
            }

            instance.tick = action;
            return instance;
        }

        private void Update()
        {
            tick?.Invoke();
        }
    }

    internal static class FrameCodec
    {
        public static async Task<byte[]> ReadAsync(WebSocket socket, CancellationToken token)
        {
            byte[] header = new byte[4];
            if (!await ReadExact(socket, header, 4, token)) return null;

            int length = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
            if (length <= 0 || length > 1024 * 1024) return null;

            byte[] payload = new byte[length];
            return await ReadExact(socket, payload, length, token) ? payload : null;
        }

        public static async Task SendAsync(WebSocket socket, byte[] payload, CancellationToken token)
        {
            byte[] frame = new byte[4 + payload.Length];
            int length = payload.Length;
            frame[0] = (byte)(length >> 24);
            frame[1] = (byte)(length >> 16);
            frame[2] = (byte)(length >> 8);
            frame[3] = (byte)length;
            Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);

            await socket.SendAsync(new ArraySegment<byte>(frame), WebSocketMessageType.Binary, true, token);
        }

        private static async Task<bool> ReadExact(WebSocket socket, byte[] buffer, int count, CancellationToken token)
        {
            int read = 0;
            while (read < count)
            {
                WebSocketReceiveResult result = await socket.ReceiveAsync(
                    new ArraySegment<byte>(buffer, read, count - read), token);
                if (result.MessageType == WebSocketMessageType.Close) return false;
                read += result.Count;
            }

            return true;
        }
    }
}
