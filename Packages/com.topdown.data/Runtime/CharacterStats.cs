using System;

namespace TopDown.Data
{
    /// <summary>战斗单位的静态属性，由配置表 Hero 转换而来。</summary>
    [Serializable]
    public sealed class CharacterStats
    {
        public int Id;
        public string Name = string.Empty;
        public int Hp;
        public int Atk;
        public int Def;
        public float MoveSpeed;
        public int WeaponId;
        public string PrefabPath = string.Empty;

        public static CharacterStats From(cfg.Hero hero)
        {
            if (hero == null) return null;

            return new CharacterStats
            {
                Id = hero.Id,
                Name = hero.Name,
                Hp = hero.Hp,
                Atk = hero.Atk,
                Def = hero.Def,
                MoveSpeed = hero.MoveSpeed,
                WeaponId = hero.WeaponId,
                PrefabPath = hero.PrefabPath,
            };
        }
    }
}
