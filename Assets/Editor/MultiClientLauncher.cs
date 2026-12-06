using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TopDown.EditorTools
{
    /// <summary>
    /// 多开客户端：复制一份工程到工程外目录并启动第二个 Unity 实例。
    /// 复制时跳过 Library/Temp/Logs 等，避免占用和冲突。
    /// </summary>
    public static class MultiClientLauncher
    {
        private const string CopyMenu = "Tools/TopDown/多开客户端（复制并启动）";
        private const string OpenMenu = "Tools/TopDown/打开多开客户端";

        private static readonly string[] Excluded =
        {
            "Library", "Temp", "Logs", "obj", "Build", "Builds", "UserSettings",
            ".git", ".vs", ".idea", "backup",
        };

        private static string CloneRoot
        {
            get
            {
                return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "_multiplayer", "Client2"));
            }
        }

        private static string SourceRoot
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
        }

        [MenuItem(CopyMenu)]
        public static void CreateAndLaunch()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("多开客户端", "请先退出 Play 模式。", "好");
                return;
            }

            try
            {
                if (Directory.Exists(CloneRoot))
                {
                    if (!EditorUtility.DisplayDialog("多开客户端",
                            "已存在克隆：\n" + CloneRoot + "\n\n是否覆盖并重新复制？", "覆盖", "取消"))
                    {
                        Launch();
                        return;
                    }

                    Directory.Delete(CloneRoot, true);
                }

                Directory.CreateDirectory(CloneRoot);
                CopyDirectory(SourceRoot, CloneRoot);
                Launch();
            }
            catch (Exception exception)
            {
                Debug.LogError("[MultiClient] " + exception);
                EditorUtility.DisplayDialog("多开客户端", "复制失败：" + exception.Message, "好");
            }
        }

        [MenuItem(OpenMenu)]
        public static void OpenExisting()
        {
            if (!Directory.Exists(CloneRoot))
            {
                CreateAndLaunch();
                return;
            }

            Launch();
        }

        private static void CopyDirectory(string source, string target)
        {
            Directory.CreateDirectory(target);

            foreach (string file in Directory.GetFiles(source))
            {
                string name = Path.GetFileName(file);
                if (name.EndsWith(".pidb") || name.EndsWith(".booproj")) continue;
                File.Copy(file, Path.Combine(target, name), true);
            }

            foreach (string directory in Directory.GetDirectories(source))
            {
                string name = Path.GetFileName(directory);
                if (Array.IndexOf(Excluded, name) >= 0) continue;
                CopyDirectory(directory, Path.Combine(target, name));
            }
        }

        private static void Launch()
        {
            string unity;
            if (Application.platform == RuntimePlatform.OSXEditor)
            {
                unity = Path.Combine(EditorApplication.applicationContentsPath, "MacOS", "Unity");
            }
            else
            {
                unity = EditorApplication.applicationPath;
            }

            if (!File.Exists(unity))
            {
                EditorUtility.DisplayDialog("多开客户端", "找不到 Unity 可执行文件：" + unity, "好");
                return;
            }

            ProcessStartInfo info = new ProcessStartInfo(unity, "-projectPath \"" + CloneRoot + "\"")
            {
                UseShellExecute = false,
            };

            Process.Start(info);
            Debug.Log("[MultiClient] launched second instance: " + CloneRoot);
            EditorUtility.DisplayDialog("多开客户端",
                "已启动第二个 Unity 实例：\n" + CloneRoot +
                "\n\n在里面用联网模式连接同一个服务器即可测试房间/锁步。", "好");
        }
    }
}
