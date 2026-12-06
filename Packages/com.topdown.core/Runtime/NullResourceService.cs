using System;
using UnityEngine;

namespace TopDown.Core
{
    /// <summary>
    /// P0 占位资源服务：只保证流程可跑通，不做真实加载。
    /// 下一步由 YooAsset 实现替换（GameManager 装配处只改一行）。
    /// </summary>
    public sealed class NullResourceService : IResourceService
    {
        public bool IsReady
        {
            get { return true; }
        }

        public void LoadSceneAsync(string sceneName, Action<bool> completed)
        {
            Debug.LogWarning("[NullResourceService] LoadSceneAsync is not wired yet: " + sceneName);
            if (completed != null) completed(false);
        }

        public void LoadAssetAsync<T>(string location, Action<T> completed) where T : UnityEngine.Object
        {
            Debug.LogWarning("[NullResourceService] LoadAssetAsync is not wired yet: " + location);
            if (completed != null) completed(null);
        }

        public void LoadRawFileAsync(string location, Action<byte[]> completed)
        {
            Debug.LogWarning("[NullResourceService] LoadRawFileAsync is not wired yet: " + location);
            if (completed != null) completed(null);
        }
    }
}
