using TopDown.Core;
using TopDown.Data;

namespace TopDown.Managers
{
    /// <summary>会话服务：保存本地/联网选择与玩家身份。</summary>
    public sealed class SessionService : ISessionService
    {
        public SessionMode Mode { get; private set; }
        public string Nickname { get; private set; }
        public string PlayerId { get; private set; }

        public bool IsOnline
        {
            get { return Mode == SessionMode.Online; }
        }

        public SessionService()
        {
            Mode = SessionMode.Local;
            Nickname = "Player";
            PlayerId = string.Empty;
        }

        public void BeginLocal(string nickname)
        {
            Mode = SessionMode.Local;
            Nickname = string.IsNullOrEmpty(nickname) ? "Player" : nickname;
            PlayerId = string.Empty;
        }

        public void BeginOnline(string nickname, string playerId)
        {
            Mode = SessionMode.Online;
            Nickname = string.IsNullOrEmpty(nickname) ? "Player" : nickname;
            PlayerId = playerId ?? string.Empty;
        }

        public void Clear()
        {
            Mode = SessionMode.Local;
            Nickname = "Player";
            PlayerId = string.Empty;
        }
    }
}
