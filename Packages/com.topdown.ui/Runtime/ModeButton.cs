using UnityEngine;
using UnityEngine.UI;
using TopDown.Core;
using TopDown.Data;

namespace TopDown.UI
{
    /// <summary>点击按钮切换到目标模式；加载期间自动禁用。</summary>
    public sealed class ModeButton : MonoBehaviour
    {
        public GameMode targetMode = GameMode.Town;
        public Button button;

        private EventBus events;

        private void Awake()
        {
            if (button == null) button = GetComponent<Button>();
            if (button != null) button.onClick.AddListener(OnClick);

            EventBus bus;
            if (ServiceLocator.TryGet<EventBus>(out bus))
            {
                events = bus;
                bus.Subscribe<GameModeChanged>(OnModeChanged);
            }
        }

        private void OnDestroy()
        {
            if (button != null) button.onClick.RemoveListener(OnClick);
            if (events != null) events.Unsubscribe<GameModeChanged>(OnModeChanged);
        }

        private void OnClick()
        {
            IGameFlow flow;
            if (ServiceLocator.TryGet<IGameFlow>(out flow))
            {
                flow.SwitchTo(targetMode);
            }
            else
            {
                Debug.LogWarning("[ModeButton] IGameFlow not available");
            }
        }

        private void OnModeChanged(GameModeChanged payload)
        {
            if (button != null) button.interactable = payload.Mode != GameMode.Loading;
        }
    }
}
