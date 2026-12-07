using System.IO;
using UnityEditor;
using UnityEngine;
using YooAsset;
using YooAsset.Editor;

namespace TopDown.EditorTools
{
    /// <summary>构建 Player / WebGL 使用的 YooAsset 资源包，并拷贝到 StreamingAssets。</summary>
    public static class YooAssetBuilder
    {
        private const string PackageName = "DefaultPackage";
        private const string PackageVersion = "1.0.0";

        [MenuItem("Tools/TopDown/Build YooAsset Bundles")]
        public static void Build()
        {
            string projectRoot = Directory.GetParent(Application.dataPath)?.FullName ?? Application.dataPath;
            var parameters = new ScriptableBuildParameters
            {
                BuildOutputRoot = Path.Combine(projectRoot, "Bundles", EditorUserBuildSettings.activeBuildTarget.ToString()),
                BuildinFileRoot = AssetBundleBuilderHelper.GetStreamingAssetsRoot(),
                BuildPipeline = EBuildPipeline.ScriptableBuildPipeline.ToString(),
                BuildBundleType = (int)EBuildBundleType.AssetBundle,
                BuildTarget = EditorUserBuildSettings.activeBuildTarget,
                PackageName = PackageName,
                PackageVersion = PackageVersion,
                EnableSharePackRule = true,
                VerifyBuildingResult = true,
                FileNameStyle = EFileNameStyle.HashName,
                BuildinFileCopyOption = EBuildinFileCopyOption.ClearAndCopyAll,
                BuildinFileCopyParams = string.Empty,
                CompressOption = ECompressOption.LZ4,
                ClearBuildCacheFiles = true,
                UseAssetDependencyDB = true,
            };

            var packRuleResult = DefaultPackRule.CreateShadersPackRuleResult();
            parameters.BuiltinShadersBundleName = packRuleResult.GetBundleName(PackageName, false);

            var pipeline = new ScriptableBuildPipeline();
            BuildResult result = pipeline.Run(parameters, false);
            if (!result.Success)
            {
                Debug.LogError("[YooAssetBuilder] build failed: " + result.ErrorInfo);
                EditorUtility.DisplayDialog("Build YooAsset", "构建失败，查看 Console。", "好");
                return;
            }

            Debug.Log("[YooAssetBuilder] success: " + result.OutputPackageDirectory + " -> " + parameters.BuildinFileRoot);
            EditorUtility.RevealInFinder(result.OutputPackageDirectory);
        }
    }
}
