using System.Collections.Generic;

namespace TopDown.Data
{
    public enum OnlineRoomPhase
    {
        Waiting = 0,
        InBattle = 1,
    }

    public sealed class OnlinePlayer
    {
        public string PlayerId = string.Empty;
        public string DisplayName = string.Empty;
        public bool Ready;
        public bool Host;
        public int Seat = -1;
    }

    public sealed class OnlineRoom
    {
        public string RoomId = string.Empty;
        public string Name = string.Empty;
        public int MaxPlayers = 4;
        public OnlineRoomPhase Phase;
        public string HostId = string.Empty;
        public long CreatedAt;
        public readonly List<OnlinePlayer> Players = new List<OnlinePlayer>();
    }

    public struct BattleLaunchInfo
    {
        public int Seed;
        public string RoomId;
        public List<BattleParticipant> Players;
    }
}
