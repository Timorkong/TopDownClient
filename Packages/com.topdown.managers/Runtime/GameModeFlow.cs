using UnityEngine;
using TopDown.Core;
using TopDown.Data;

namespace TopDown.Managers
{
    /// <summary>
    /// 游戏模式状态机：Boot → MainMenu ↔ Loading → Town ↔ Battle。
    /// 只负责状态与事件；真正的场景加载由 GameManager 执行。
    /// </summary>
    public sealed class GameModeFlow
    {
        private readonly EventBus events;

        public GameMode CurrentMode { get; private set; }
        public GameMode RequestedMode { get; private set; }
        public bool IsLoading { get; private set; }

        public GameModeFlow(EventBus events)
        {
            this.events = events;
            CurrentMode = GameMode.Boot;
            RequestedMode = GameMode.Boot;
        }

        public void BeginLoad(GameMode target)
        {
            if (IsLoading) return;

            RequestedMode = target;
            CurrentMode = GameMode.Loading;
            IsLoading = true;

            Debug.Log("[GameModeFlow] loading -> " + target);
            events.Publish(new GameModeChanged(GameMode.Loading));
            events.Publish(new LoadingProgressChanged(0f));
        }

        public void CompleteLoad()
        {
            CurrentMode = RequestedMode;
            IsLoading = false;

            Debug.Log("[GameModeFlow] enter " + CurrentMode);
            events.Publish(new GameModeChanged(CurrentMode));
        }

        public void CancelLoad(GameMode fallback)
        {
            RequestedMode = fallback;
            IsLoading = false;
            CurrentMode = fallback;

            Debug.LogWarning("[GameModeFlow] load failed, fallback " + fallback);
            events.Publish(new GameModeChanged(CurrentMode));
        }
    }
}
