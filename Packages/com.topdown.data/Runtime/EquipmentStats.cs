using System;

namespace TopDown.Data
{
    /// <summary>装备静态属性，由配置表 Item 转换而来。</summary>
    [Serializable]
    public sealed class EquipmentStats
    {
        public int Id;
        public string Name = string.Empty;
        public string ItemType = string.Empty;
        public int Quality;
        public int Atk;
        public int Def;
        public int HpBonus;
        public string IconPath = string.Empty;
        public string PrefabPath = string.Empty;
        public string Desc = string.Empty;

        public static EquipmentStats From(cfg.Item item)
        {
            if (item == null) return null;

            return new EquipmentStats
            {
                Id = item.Id,
                Name = item.Name,
                ItemType = item.ItemType,
                Quality = item.Quality,
                Atk = item.Atk,
                Def = item.Def,
                HpBonus = item.HpBonus,
                IconPath = item.IconPath,
                PrefabPath = item.PrefabPath,
                Desc = item.Desc,
            };
        }
    }
}
