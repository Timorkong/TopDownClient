using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using YooAsset;
using TopDown.Core;

namespace TopDown.Managers
{
    /// <summary>YooAsset 资源加载：编辑器模拟模式 / Player 离线模式。</summary>
    public sealed class YooAssetPrefabService : IPrefabService
    {
        private const string PackageName = "DefaultPackage";

        private sealed class Request
        {
            public string Location;
            public Action<GameObject> Callback;
        }

        private readonly ResourcePackage package;
        private readonly List<Request> pending = new List<Request>();
        private readonly List<AssetHandle> handles = new List<AssetHandle>();
        private readonly YooAssetRunner runner;

        private bool ready;
        private bool failed;

        public YooAssetPrefabService()
        {
            YooAssets.Initialize();
            package = YooAssets.CreatePackage(PackageName);
            YooAssets.SetDefaultPackage(package);

            runner = YooAssetRunner.Create();
            runner.StartCoroutine(Initialize());
        }

        public void LoadPrefabAsync(string location, Action<GameObject> completed)
        {
            if (string.IsNullOrEmpty(location))
            {
                Debug.LogError("[YooAsset] empty location");
                completed?.Invoke(null);
                return;
            }

            if (failed)
            {
                completed?.Invoke(null);
                return;
            }

            if (!ready)
            {
                pending.Add(new Request { Location = location, Callback = completed });
                return;
            }

            LoadInternal(location, completed);
        }

        private void LoadInternal(string location, Action<GameObject> completed)
        {
            AssetHandle handle = package.LoadAssetAsync<GameObject>(location);
            handle.Completed += assetHandle =>
            {
                if (assetHandle.Status != EOperationStatus.Succeed)
                {
                    Debug.LogError("[YooAsset] load failed: " + location + " " + assetHandle.LastError);
                    completed?.Invoke(null);
                    return;
                }

                handles.Add(assetHandle);
                completed?.Invoke(assetHandle.AssetObject as GameObject);
            };
        }

        private IEnumerator Initialize()
        {
            InitializeParameters parameters;

#if UNITY_EDITOR
            PackageInvokeBuildResult buildResult = EditorSimulateModeHelper.SimulateBuild(PackageName);
            parameters = new EditorSimulateModeParameters
            {
                EditorFileSystemParameters =
                    FileSystemParameters.CreateDefaultEditorFileSystemParameters(buildResult.PackageRootDirectory),
            };
#else
            parameters = new OfflinePlayModeParameters
            {
                BuildinFileSystemParameters = FileSystemParameters.CreateDefaultBuildinFileSystemParameters(),
            };
#endif

            var initialize = package.InitializeAsync(parameters);
            yield return initialize;
            if (initialize.Status != EOperationStatus.Succeed)
            {
                Fail("initialize", initialize.Error);
                yield break;
            }

            var version = package.RequestPackageVersionAsync();
            yield return version;
            if (version.Status != EOperationStatus.Succeed)
            {
                Fail("request version", version.Error);
                yield break;
            }

            var manifest = package.UpdatePackageManifestAsync(version.PackageVersion);
            yield return manifest;
            if (manifest.Status != EOperationStatus.Succeed)
            {
                Fail("update manifest", manifest.Error);
                yield break;
            }

            ready = true;
            Debug.Log("[YooAsset] package ready: " + PackageName + " version=" + version.PackageVersion);

            List<Request> queued = new List<Request>(pending);
            pending.Clear();
            for (int i = 0; i < queued.Count; i++) LoadInternal(queued[i].Location, queued[i].Callback);
        }

        private void Fail(string step, string error)
        {
            failed = true;
            Debug.LogError("[YooAsset] " + step + " failed: " + error);
            for (int i = 0; i < pending.Count; i++) pending[i].Callback?.Invoke(null);
            pending.Clear();
        }
    }

    internal sealed class YooAssetRunner : MonoBehaviour
    {
        private static YooAssetRunner instance;

        public static YooAssetRunner Create()
        {
            if (instance == null)
            {
                GameObject go = new GameObject("YooAssetRunner");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<YooAssetRunner>();
            }
            return instance;
        }
    }
}
