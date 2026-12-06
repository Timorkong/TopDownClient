using TopDown.Data;

namespace TopDown.Core
{
    /// <summary>只读游戏上下文，供 Logic/View/UI 查询当前模式。</summary>
    public interface IGameContext
    {
        GameMode CurrentMode { get; }
        bool IsLoading { get; }
    }
}
