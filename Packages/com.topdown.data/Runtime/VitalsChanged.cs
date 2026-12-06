namespace TopDown.Data
{
    /// <summary>玩家生命/体力变化事件，由 Logic 发布，UI 订阅。</summary>
    public struct VitalsChanged
    {
        public readonly float Health;
        public readonly float MaxHealth;
        public readonly float Stamina;
        public readonly float MaxStamina;

        public VitalsChanged(float health, float maxHealth, float stamina, float maxStamina)
        {
            Health = health;
            MaxHealth = maxHealth;
            Stamina = stamina;
            MaxStamina = maxStamina;
        }
    }
}
