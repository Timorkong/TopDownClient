using UnityEngine;
using TopDown.Core;
using TopDown.Data;

namespace TopDown.Logic
{
    /// <summary>
    /// 玩家生命/体力状态。纯逻辑对象，由 View 层的 Binder 创建并驱动。
    /// 变化通过 Core.EventBus 发布 VitalsChanged，UI 只订阅事件。
    /// </summary>
    public sealed class PlayerVitals
    {
        private readonly EventBus events;

        public float Health { get; private set; }
        public float MaxHealth { get; private set; }
        public float Stamina { get; private set; }
        public float MaxStamina { get; private set; }
        public float StaminaRegenPerSecond { get; set; }

        public bool IsDead
        {
            get { return Health <= 0f; }
        }

        public PlayerVitals(EventBus events, float maxHealth = 100f, float maxStamina = 100f,
            float staminaRegenPerSecond = 15f)
        {
            this.events = events;
            MaxHealth = Mathf.Max(1f, maxHealth);
            MaxStamina = Mathf.Max(1f, maxStamina);
            Health = MaxHealth;
            Stamina = MaxStamina;
            StaminaRegenPerSecond = staminaRegenPerSecond;
            Publish();
        }

        public void Tick(float deltaTime)
        {
            if (Stamina >= MaxStamina) return;

            Stamina = Mathf.Min(MaxStamina, Stamina + StaminaRegenPerSecond * deltaTime);
            Publish();
        }

        public void ApplyDamage(float amount)
        {
            if (amount <= 0f) return;

            Health = Mathf.Max(0f, Health - amount);
            Publish();
        }

        public void Heal(float amount)
        {
            if (amount <= 0f) return;

            Health = Mathf.Min(MaxHealth, Health + amount);
            Publish();
        }

        public bool TryConsumeStamina(float amount)
        {
            if (amount <= 0f || Stamina < amount) return false;

            Stamina -= amount;
            Publish();
            return true;
        }

        private void Publish()
        {
            if (events == null) return;
            events.Publish(new VitalsChanged(Health, MaxHealth, Stamina, MaxStamina));
        }
    }
}
