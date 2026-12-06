using System;
using System.Collections.Generic;
using UnityEngine;

namespace TopDown.Core
{
    /// <summary>类型安全的同步事件总线。跨模块通信只走这里。</summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, Delegate> handlers = new Dictionary<Type, Delegate>();

        public void Subscribe<T>(Action<T> handler)
        {
            if (handler == null) return;

            Delegate existing;
            if (handlers.TryGetValue(typeof(T), out existing))
            {
                handlers[typeof(T)] = Delegate.Combine(existing, handler);
            }
            else
            {
                handlers[typeof(T)] = handler;
            }
        }

        public void Unsubscribe<T>(Action<T> handler)
        {
            if (handler == null) return;

            Delegate existing;
            if (!handlers.TryGetValue(typeof(T), out existing)) return;

            Delegate remaining = Delegate.Remove(existing, handler);
            if (remaining == null) handlers.Remove(typeof(T));
            else handlers[typeof(T)] = remaining;
        }

        public void Publish<T>(T payload)
        {
            Delegate subscribers;
            if (!handlers.TryGetValue(typeof(T), out subscribers) || subscribers == null) return;

            Delegate[] callbacks = subscribers.GetInvocationList();
            for (int i = 0; i < callbacks.Length; i++)
            {
                try
                {
                    ((Action<T>)callbacks[i]).Invoke(payload);
                }
                catch (Exception exception)
                {
                    Debug.LogException(exception);
                }
            }
        }

        public void Clear()
        {
            handlers.Clear();
        }
    }
}
