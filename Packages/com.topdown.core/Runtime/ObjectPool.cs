using System;
using System.Collections.Generic;
using UnityEngine;

namespace TopDown.Core
{
    public interface IPoolable
    {
        void OnSpawn();
        void OnDespawn();
    }

    /// <summary>
    /// MonoBehaviour / GameObject 池：复用 Prefab 实例。
    /// Despawn 后会重新挂到构造时指定的池根节点下并隐藏。
    /// </summary>
    public sealed class ComponentPool<T> where T : Component, IPoolable
    {
        private readonly T prefab;
        private readonly Transform poolRoot;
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

        public ComponentPool(T prefab, Transform poolRoot, int prewarm = 0)
        {
            this.prefab = prefab;
            this.poolRoot = poolRoot;
            if (prewarm > 0) Prewarm(prewarm);
        }

        public T Spawn(Transform activeParent = null)
        {
            T instance;
            if (idle.Count > 0)
            {
                instance = idle.Pop();
            }
            else
            {
                instance = UnityEngine.Object.Instantiate(prefab, poolRoot);
            }

            Transform parent = activeParent != null ? activeParent : poolRoot;
            instance.transform.SetParent(parent, false);
            instance.gameObject.SetActive(true);
            active.Add(instance);
            instance.OnSpawn();
            return instance;
        }

        public void Despawn(T instance)
        {
            if (instance == null || !active.Remove(instance)) return;

            instance.OnDespawn();

            // 回收后必须回到指定池根节点
            instance.transform.SetParent(poolRoot, false);
            instance.gameObject.SetActive(false);
            idle.Push(instance);
        }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                T instance = UnityEngine.Object.Instantiate(prefab, poolRoot);
                instance.gameObject.SetActive(false);
                idle.Push(instance);
            }
        }

        public void Clear()
        {
            while (idle.Count > 0)
            {
                T instance = idle.Pop();
                if (instance != null) UnityEngine.Object.Destroy(instance.gameObject);
            }

            foreach (T instance in active)
            {
                if (instance != null) UnityEngine.Object.Destroy(instance.gameObject);
            }
            active.Clear();
        }
    }

    /// <summary>
    /// 纯 C# 对象池：不依赖 GameObject，不需要父节点。
    /// 适合确定性逻辑对象、临时数据等。
    /// </summary>
    public sealed class PurePool<T> where T : class, IPoolable
    {
        private readonly Func<T> factory;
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

        public PurePool(Func<T> factory, int prewarm = 0)
        {
            this.factory = factory;
            if (prewarm > 0) Prewarm(prewarm);
        }

        public T Spawn()
        {
            T instance = idle.Count > 0 ? idle.Pop() : factory();
            active.Add(instance);
            instance.OnSpawn();
            return instance;
        }

        public void Despawn(T instance)
        {
            if (instance == null || !active.Remove(instance)) return;

            instance.OnDespawn();
            idle.Push(instance);
        }

        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                T instance = factory();
                instance.OnDespawn();
                idle.Push(instance);
            }
        }

        public void Clear()
        {
            idle.Clear();
            active.Clear();
        }
    }
}
