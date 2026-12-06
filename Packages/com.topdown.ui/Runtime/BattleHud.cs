using UnityEngine;
using UnityEngine.UI;
using TopDown.Core;
using TopDown.Data;

namespace TopDown.UI
{
    /// <summary>
    /// 战斗 HUD：左上角生命/体力，右上角设置按钮与设置面板。
    /// 数值通过 Core.EventBus 的 VitalsChanged 事件更新。
    /// </summary>
    public sealed class BattleHud : MonoBehaviour
    {
        [Header("生命/体力")]
        public Image healthFill;
        public Image staminaFill;
        public Text healthLabel;
        public Text staminaLabel;

        [Header("设置")]
        public Button settingsButton;
        public GameObject settingsPanel;
        public Button settingsCloseButton;

        private EventBus events;

        private void Awake()
        {
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettings);
            if (settingsCloseButton != null) settingsCloseButton.onClick.AddListener(CloseSettings);
            if (settingsPanel != null) settingsPanel.SetActive(false);

            EventBus bus;
            if (ServiceLocator.TryGet<EventBus>(out bus))
            {
                events = bus;
                bus.Subscribe<VitalsChanged>(OnVitalsChanged);
            }
        }

        private void OnDestroy()
        {
            if (settingsButton != null) settingsButton.onClick.RemoveListener(OpenSettings);
            if (settingsCloseButton != null) settingsCloseButton.onClick.RemoveListener(CloseSettings);
            if (events != null) events.Unsubscribe<VitalsChanged>(OnVitalsChanged);
        }

        private void OnVitalsChanged(VitalsChanged payload)
        {
            if (healthFill != null)
                healthFill.fillAmount = payload.MaxHealth > 0f ? payload.Health / payload.MaxHealth : 0f;
            if (staminaFill != null)
                staminaFill.fillAmount = payload.MaxStamina > 0f ? payload.Stamina / payload.MaxStamina : 0f;

            if (healthLabel != null)
                healthLabel.text = Mathf.CeilToInt(payload.Health) + " / " + Mathf.CeilToInt(payload.MaxHealth);
            if (staminaLabel != null)
                staminaLabel.text = Mathf.CeilToInt(payload.Stamina) + " / " + Mathf.CeilToInt(payload.MaxStamina);
        }

        public void OpenSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void CloseSettings()
        {
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }
    }
}
