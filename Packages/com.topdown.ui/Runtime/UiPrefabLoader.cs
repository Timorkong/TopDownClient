using System.Collections.Generic;
using TopDown.Core;
using UnityEngine;

namespace TopDown.UI
{
    /// <summary>从 Resources 动态加载 UI Prefab 并实例化。</summary>
    public sealed class UiPrefabLoader : MonoBehaviour
    {
        private static readonly HashSet<string> persistentLoaded = new HashSet<string>();

        public string prefabPath;
        public bool persistent;
        public bool onlineOnly;

        private void Start()
        {
            if (string.IsNullOrEmpty(prefabPath)) return;

            if (onlineOnly)
            {
                ISessionService session;
                if (!ServiceLocator.TryGet<ISessionService>(out session) || !session.IsOnline) return;
            }

            if (persistent && persistentLoaded.Contains(prefabPath)) return;

            IPrefabService prefabs;
            if (!ServiceLocator.TryGet<IPrefabService>(out prefabs))
            {
                Debug.LogError("[UiPrefabLoader] IPrefabService not available");
                return;
            }

            if (persistent) persistentLoaded.Add(prefabPath);

            prefabs.LoadPrefabAsync(prefabPath, prefab =>
            {
                if (prefab == null) return;

                GameObject instance = Instantiate(prefab);
                instance.name = prefab.name;
                if (persistent) DontDestroyOnLoad(instance);
            });
        }
    }
}
