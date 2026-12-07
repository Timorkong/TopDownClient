using System;
using UnityEngine;

namespace TopDown.Core
{
    /// <summary>Prefab 动态加载抽象。本轮为 Resources 实现，后续可替换 YooAsset。</summary>
    public interface IPrefabService
    {
        void LoadPrefabAsync(string resourcePath, Action<GameObject> completed);
    }

    public sealed class ResourcesPrefabService : IPrefabService
    {
        public void LoadPrefabAsync(string resourcePath, Action<GameObject> completed)
        {
            if (string.IsNullOrEmpty(resourcePath))
            {
                Debug.LogError("[PrefabService] empty resource path");
                completed?.Invoke(null);
                return;
            }

            ResourceRequest request = Resources.LoadAsync<GameObject>(resourcePath);
            request.completed += operation =>
            {
                GameObject prefab = (operation as ResourceRequest)?.asset as GameObject;
                if (prefab == null)
                {
                    Debug.LogError("[PrefabService] prefab not found: " + resourcePath);
                }

                completed?.Invoke(prefab);
            };
        }
    }
}
