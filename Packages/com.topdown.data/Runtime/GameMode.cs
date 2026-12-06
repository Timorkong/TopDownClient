namespace TopDown.Data
{
    /// <summary>游戏模式。由 GameModeFlow 驱动，UI/战斗只读取。</summary>
    public enum GameMode
    {
        Boot = 0,
        Loading = 1,
        MainMenu = 2,
        Town = 3,
        Battle = 4,
        Login = 5,
    }

    /// <summary>模式切换事件，经 Core 的事件总线发布。</summary>
    public struct GameModeChanged
    {
        public readonly GameMode Mode;

        public GameModeChanged(GameMode mode)
        {
            Mode = mode;
        }
    }

    /// <summary>场景加载进度（0~1），Loading 期间逐帧发布。</summary>
    public struct LoadingProgressChanged
    {
        public readonly float Progress;

        public LoadingProgressChanged(float progress)
        {
            Progress = progress;
        }
    }
}
