using System.Collections.Generic;
using TopDown.Core;
using TopDown.Logic;
using UnityEngine;

namespace TopDown.View
{
    /// <summary>
    /// 怪物子弹视图池：按逻辑 BulletLogic.Id 映射 GameObject。
    /// Despawn 时 ComponentPool 会把实例挂回 poolRoot。
    /// </summary>
    public sealed class BulletViewPool
    {
        private readonly ComponentPool<MonsterBulletView> pool;
        private readonly Dictionary<int, MonsterBulletView> active = new Dictionary<int, MonsterBulletView>();
        private readonly Transform contentRoot;
        private readonly HashSet<int> seen = new HashSet<int>();

        public int ActiveCount
        {
            get { return pool.ActiveCount; }
        }

        public int IdleCount
        {
            get { return pool.IdleCount; }
        }

        public int MaxActive { get; private set; }

        public BulletViewPool(MonsterBulletView prefab, Transform poolRoot, Transform contentRoot)
        {
            this.contentRoot = contentRoot;
            pool = new ComponentPool<MonsterBulletView>(prefab, poolRoot, 32);
        }

        public void Sync(List<BulletLogic> bullets)
        {
            seen.Clear();

            for (int i = 0; i < bullets.Count; i++)
            {
                BulletLogic bullet = bullets[i];
                seen.Add(bullet.Id);

                MonsterBulletView view;
                if (!active.TryGetValue(bullet.Id, out view))
                {
                    view = pool.Spawn(contentRoot);
                    active[bullet.Id] = view;
                }

                view.transform.position = new Vector3(bullet.X / 1000f, 0.6f, bullet.Z / 1000f);
            }

            if (pool.ActiveCount > MaxActive) MaxActive = pool.ActiveCount;
            if (active.Count == seen.Count) return;

            List<int> expired = new List<int>();
            foreach (KeyValuePair<int, MonsterBulletView> pair in active)
            {
                if (!seen.Contains(pair.Key)) expired.Add(pair.Key);
            }

            for (int i = 0; i < expired.Count; i++)
            {
                MonsterBulletView view = active[expired[i]];
                active.Remove(expired[i]);
                pool.Despawn(view);
            }
        }

        public void Clear()
        {
            active.Clear();
            pool.Clear();
        }
    }
}
