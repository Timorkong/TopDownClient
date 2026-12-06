using TopDown.Data;

namespace TopDown.Core
{
    /// <summary>
    /// 模式切换入口。UI 只依赖本接口，不直接引用 Managers 包。
    /// </summary>
    public interface IGameFlow
    {
        GameMode CurrentMode { get; }
        bool IsLoading { get; }
        void SwitchTo(GameMode mode);
    }
}
