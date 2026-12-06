using System;

namespace TopDown.Data
{
    /// <summary>全局战斗参数，由配置表 GameConst 转换而来。</summary>
    [Serializable]
    public sealed class BattleConfig
    {
        public float PlayerMoveSpeed;
        public float DodgeCooldown;
        public float FireInterval;
        public float AimRadius;
        public int DefaultHeroId;

        public static BattleConfig From(cfg.GameConst config)
        {
            if (config == null) return null;

            return new BattleConfig
            {
                PlayerMoveSpeed = config.PlayerMoveSpeed,
                DodgeCooldown = config.DodgeCooldown,
                FireInterval = config.FireInterval,
                AimRadius = config.AimRadius,
                DefaultHeroId = config.DefaultHeroId,
            };
        }
    }
}
