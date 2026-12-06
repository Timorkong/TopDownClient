using System.Collections.Generic;

namespace TopDown.Data
{
    public struct PlayerCommand
    {
        public string PlayerId;
        public int MoveX;
        public int MoveY;
        public bool Fire;
        public bool Dodge;
    }

    public sealed class FrameCommand
    {
        public int Frame;
        public readonly List<PlayerCommand> Inputs = new List<PlayerCommand>();
    }

    public sealed class BattleParticipant
    {
        public string PlayerId = string.Empty;
        public string DisplayName = string.Empty;
    }
}
