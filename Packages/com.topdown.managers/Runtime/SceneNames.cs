using TopDown.Data;

namespace TopDown.Managers
{
    /// <summary>模式到场景名的唯一映射。</summary>
    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string Login = "Login";
        public const string Town = "Town";
        public const string Battle = "Battle";

        public static string ForMode(GameMode mode)
        {
            switch (mode)
            {
                case GameMode.MainMenu: return MainMenu;
                case GameMode.Login: return Login;
                case GameMode.Town: return Town;
                case GameMode.Battle: return Battle;
                default: return null;
            }
        }
    }
}
