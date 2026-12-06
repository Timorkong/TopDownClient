using UnityEngine;
using UnityEngine.UI;
using TopDown.Core;
using TopDown.Data;

namespace TopDown.UI
{
    /// <summary>
    /// 加载遮罩：Enter 场景创建并跨场景保留。
    /// 订阅模式与进度事件，只在 Loading 模式显示。
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class LoadingScreen : MonoBehaviour
    {
        public CanvasGroup group;
        public Text label;
        public Image fill;

        private EventBus events;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);

            if (group == null) group = GetComponent<CanvasGroup>();

            EventBus bus;
            if (ServiceLocator.TryGet<EventBus>(out bus))
            {
                events = bus;
                bus.Subscribe<GameModeChanged>(OnModeChanged);
                bus.Subscribe<LoadingProgressChanged>(OnProgressChanged);
            }
            else
            {
                Debug.LogWarning("[LoadingScreen] EventBus not ready, loading UI disabled");
            }

            EnsureFont();
            SetVisible(false);
        }

        private void OnDestroy()
        {
            if (events == null) return;
            events.Unsubscribe<GameModeChanged>(OnModeChanged);
            events.Unsubscribe<LoadingProgressChanged>(OnProgressChanged);
        }

        private void OnModeChanged(GameModeChanged payload)
        {
            bool loading = payload.Mode == GameMode.Loading;
            SetVisible(loading);
            if (loading) SetProgress(0f);
        }

        private void OnProgressChanged(LoadingProgressChanged payload)
        {
            SetProgress(payload.Progress);
        }

        private void SetProgress(float progress)
        {
            float value = Mathf.Clamp01(progress);
            if (fill != null) fill.fillAmount = value;
            if (label != null) label.text = "Loading... " + Mathf.RoundToInt(value * 100f) + "%";
        }

        private void SetVisible(bool visible)
        {
            if (group == null) return;
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = false;
        }

        private void EnsureFont()
        {
            if (label == null || label.font != null) return;
            try
            {
                label.font = Font.CreateDynamicFontFromOSFont(
                    new[] { "PingFang SC", "Hiragino Sans GB", "Heiti SC", "Microsoft YaHei", "Arial" }, 24);
            }
            catch (System.Exception)
            {
                label.font = null;
            }
        }
    }
}
