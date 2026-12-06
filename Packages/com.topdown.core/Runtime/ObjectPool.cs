using System.Collections.Generic;
using UnityEngine;

namespace TopDown.Core
{
    public interface IPoolable
    {
        void OnSpawn();
        void OnDespawn();
    }

    /// <summary>最小对象池：按 Prefab 复用，挂到池根节点下。</summary>
    public sealed class ObjectPool<T> where T : Component, IPoolable
    {
        private readonly T prefab;
        private readonly Transform root;
        private readonly Stack<T> idle = new Stack<T>();
        private readonly HashSet<T> active = new HashSet<T>();

        public int IdleCount
        {
            get { return idle.Count; }
        }

        public int ActiveCount
        {
            get { return active.Count; }
        }

        public ObjectPool(T prefab, Transform root = null)
        {
            this.prefab = prefab;
            this.root = root;
        }

        public T Spawn()
        {
            T instance;
            if (idle.Count > 0)
            {
                instance = idle.Pop();
            }
            else
            {
                instance = Object.Instantiate(prefab, root);
            }

            active.Add(instance);
            instance.gameObject.SetActive(true);
            instance.OnSpawn();
            return instance;
        }

        public void Despawn(T instance)
        {
            if (instance == null || !active.Remove(instance)) return;

            instance.OnDespawn();
            instance.gameObject.SetActive(false);
            idle.Push(instance);
        }

        public void Clear()
        {
            while (idle.Count > 0)
            {
                T instance = idle.Pop();
                if (instance != null) Object.Destroy(instance.gameObject);
            }

            active.Clear();
        }
    }
}
