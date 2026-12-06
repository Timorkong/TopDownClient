using TopDown.Data;

namespace TopDown.Core
{
    /// <summary>当前会话：本地或联网，以及登录身份。</summary>
    public interface ISessionService
    {
        SessionMode Mode { get; }
        string Nickname { get; }
        string PlayerId { get; }
        bool IsOnline { get; }

        void BeginLocal(string nickname);
        void BeginOnline(string nickname, string playerId);
        void Clear();
    }
}
