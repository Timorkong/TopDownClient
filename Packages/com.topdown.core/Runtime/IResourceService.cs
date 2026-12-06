using System;
using UnityEngine;

namespace TopDown.Core
{
    /// <summary>
    /// 资源服务接口。实现由 GameManager 注入：P0 用占位实现，后续换成 YooAsset 实现，
    /// 业务层只依赖本接口。
    /// </summary>
    public interface IResourceService
    {
        bool IsReady { get; }

        void LoadSceneAsync(string sceneName, Action<bool> completed);

        void LoadAssetAsync<T>(string location, Action<T> completed) where T : UnityEngine.Object;

        void LoadRawFileAsync(string location, Action<byte[]> completed);
    }
}
