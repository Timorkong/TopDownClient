using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TopDown.EditorTools
{
    /// <summary>一键构建 WebGL；也可用 -executeMethod 在 batchmode 下调用。</summary>
    public static class WebGLBuilder
    {
        private const string OutputPath = "Build/WebGL";

        [MenuItem("Tools/TopDown/Build WebGL")]
        public static void Build()
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                Debug.LogError("[WebGL] no scenes in build settings");
                return;
            }

            Directory.CreateDirectory(OutputPath);
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = OutputPath,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log("[WebGL] result=" + report.summary.result +
                      " size=" + report.summary.totalSize +
                      " output=" + Path.GetFullPath(OutputPath));
        }
    }
}
