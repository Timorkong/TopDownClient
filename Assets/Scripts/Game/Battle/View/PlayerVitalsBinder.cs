using UnityEngine;
using TopDown.Core;
using TopDown.Data;
using TopDown.Logic;

namespace TopDown.View
{
    /// <summary>
    /// 挂在 Player 上：创建 PlayerVitals 并逐帧驱动体力恢复。
    /// 数值暂时用 Inspector 默认值，后续接 Luban 的 Hero 表。
    /// </summary>
    public sealed class PlayerVitalsBinder : MonoBehaviour
    {
        public float maxHealth = 100f;
        public float maxStamina = 100f;
        public float staminaRegenPerSecond = 15f;

        private PlayerVitals vitals;

        public PlayerVitals Vitals
        {
            get { return vitals; }
        }

        private void Awake()
        {
            EventBus bus;
            if (ServiceLocator.TryGet<EventBus>(out bus))
            {
                vitals = new PlayerVitals(bus, maxHealth, maxStamina, staminaRegenPerSecond);
            }
            else
            {
                Debug.LogWarning("[PlayerVitalsBinder] EventBus not available");
            }
        }

        private void Update()
        {
            if (vitals == null) return;

            vitals.Tick(Time.deltaTime);

#if UNITY_EDITOR
            if (Input.GetKeyDown(KeyCode.H)) vitals.ApplyDamage(10f);
            if (Input.GetKeyDown(KeyCode.G)) vitals.TryConsumeStamina(25f);
#endif
        }

        public void DebugDamage(float amount)
        {
            if (vitals != null) vitals.ApplyDamage(amount);
        }

        public void DebugUseStamina(float amount)
        {
            if (vitals != null) vitals.TryConsumeStamina(amount);
        }
    }
}
