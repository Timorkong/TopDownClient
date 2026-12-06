using System;
using System.Collections.Generic;
using UnityEngine;

namespace TopDown.Core
{
    /// <summary>
    /// 轻量服务定位器。由 GameManager 在启动时注册服务，其他模块只按接口取用。
    /// 不要在模块内部反向注册/覆盖服务。
    /// </summary>
    public static class ServiceLocator
    {
        private static readonly Dictionary<Type, object> Services = new Dictionary<Type, object>();

        public static void Register<T>(T service) where T : class
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            Services[typeof(T)] = service;
        }

        public static T Get<T>() where T : class
        {
            object service;
            if (Services.TryGetValue(typeof(T), out service)) return (T)service;

            Debug.LogError("[ServiceLocator] service not registered: " + typeof(T).Name);
            return null;
        }

        public static bool TryGet<T>(out T service) where T : class
        {
            object value;
            if (Services.TryGetValue(typeof(T), out value))
            {
                service = (T)value;
                return true;
            }

            service = null;
            return false;
        }

        public static void Unregister<T>() where T : class
        {
            Services.Remove(typeof(T));
        }

        public static void Clear()
        {
            Services.Clear();
        }
    }
}
