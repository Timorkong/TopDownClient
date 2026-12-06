using System;

namespace TopDown.Data
{
    /// <summary>一次伤害结算的输入数据。由 Logic 层产生与消费。</summary>
    public struct DamageInfo
    {
        public int AttackerId;
        public int TargetId;
        public int Amount;
        public bool IsCritical;

        public DamageInfo(int attackerId, int targetId, int amount, bool isCritical = false)
        {
            AttackerId = attackerId;
            TargetId = targetId;
            Amount = amount;
            IsCritical = isCritical;
        }
    }
}
