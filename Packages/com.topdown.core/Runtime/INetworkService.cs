using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using TopDown.Data;

namespace TopDown.Core
{
    /// <summary>联网连接与登录。</summary>
    public interface INetworkService
    {
        bool IsConnected { get; }
        string PlayerId { get; }
        string Nickname { get; }
        int LastServerFrame { get; }
        bool HasBattleLaunch { get; }
        BattleLaunchInfo Launch { get; }
        event Action<FrameCommand> FrameReceived;

        Task<bool> ConnectAndLoginAsync(string url, string nickname);
        void Disconnect();
        void SendFrameInput(int frame, int moveX, int moveY, bool fire, bool dodge);
    }

    /// <summary>房间大厅：列表/创建/加入/准备/开始/离开。</summary>
    public interface IRoomService
    {
        event Action<List<OnlineRoom>> RoomsUpdated;
        event Action<OnlineRoom> RoomChanged;
        event Action<string> Error;
        event Action<BattleLaunchInfo> BattleStarted;
        event Action RoomLeft;

        Task RefreshRoomsAsync();
        Task CreateRoomAsync(string name, int maxPlayers);
        Task JoinRoomAsync(string roomId);
        Task SetReadyAsync(bool ready);
        Task StartBattleAsync();
        Task LeaveRoomAsync();
    }
}
