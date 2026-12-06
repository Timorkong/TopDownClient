using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TopDown.EditorTools
{
    /// <summary>
    /// 工具总览：只保留两个入口——导出 Luban 配置表、导出 Protobuf 协议。
    /// </summary>
    public sealed class ToolHubWindow : EditorWindow
    {
        private const string MenuPath = "Tools/TopDown/工具总览";

        [MenuItem(MenuPath)]
        public static void Open()
        {
            ToolHubWindow window = GetWindow<ToolHubWindow>("工具总览");
            window.minSize = new Vector2(420f, 420f);
            window.Show();
        }

        private readonly StringBuilder log = new StringBuilder();
        private Vector2 logScroll;

        private bool running;
        private string runningTitle = string.Empty;
        private string lastSummary = "就绪";
        private double startedAt;

        private static string ProjectRoot
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..")); }
        }

        private static string ClientRoot
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); }
        }

        private void OnGUI()
        {
            GUILayout.Space(8f);
            EditorGUILayout.LabelField("TopDown 工具总览", EditorStyles.boldLabel);
            GUILayout.Space(6f);

            GUI.enabled = !running;
            if (GUILayout.Button("导出表格", GUILayout.Height(56f)))
            {
                ConfirmAndRun("导出表格",
                    Path.Combine(ProjectRoot, "Server/Tools/Luban/gen_client.sh"),
                    "将重新执行 Luban 导出，覆盖生成的 C# 与 JSON。继续？");
            }

            GUILayout.Space(8f);

            if (GUILayout.Button("导出协议", GUILayout.Height(56f)))
            {
                ConfirmAndRun("导出协议",
                    Path.Combine(ProjectRoot, "Server/proto/gen.sh"),
                    "将重新生成 TopDown.Proto 的 C# 代码与 descriptor。继续？");
            }
            GUI.enabled = true;

            GUILayout.Space(10f);
            EditorGUILayout.LabelField("状态", running ? "正在执行：" + runningTitle : lastSummary);

            GUILayout.Space(4f);
            EditorGUILayout.LabelField("日志", EditorStyles.boldLabel);
            logScroll = EditorGUILayout.BeginScrollView(logScroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(log.Length == 0 ? "（暂无日志）" : log.ToString(), GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void ConfirmAndRun(string title, string scriptPath, string message)
        {
            if (running) return;

            if (!File.Exists(scriptPath))
            {
                lastSummary = "找不到脚本：" + scriptPath;
                ShowNotification(new GUIContent("找不到脚本：" + Path.GetFileName(scriptPath)));
                Debug.LogError("[ToolHub] " + lastSummary);
                return;
            }

            if (EditorUtility.DisplayDialog(title, message, "开始", "取消"))
            {
                RunScript(title, scriptPath);
            }
        }

        private void RunScript(string title, string scriptPath)
        {
            if (running) return;

            running = true;
            runningTitle = title;
            startedAt = EditorApplication.timeSinceStartup;
            lastSummary = "正在执行：" + title;
            log.Length = 0;

            bool windows = Application.platform == RuntimePlatform.WindowsEditor;
            string fileName = windows ? "cmd.exe" : "/bin/bash";
            string arguments = windows ? "/c \"" + scriptPath + "\"" : "\"" + scriptPath + "\"";

            ProcessStartInfo info = new ProcessStartInfo(fileName, arguments)
            {
                WorkingDirectory = ProjectRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            info.EnvironmentVariables["PATH"] = BuildPath();

            int exitCode = -1;
            try
            {
                using (Process started = new Process { StartInfo = info })
                {
                    started.Start();
                    // stderr 异步读，避免两端缓冲区互相阻塞
                    System.Threading.Tasks.Task<string> errorTask = started.StandardError.ReadToEndAsync();
                    string stdout = started.StandardOutput.ReadToEnd();
                    string stderr = errorTask.Result;
                    started.WaitForExit();
                    exitCode = started.ExitCode;

                    if (!string.IsNullOrEmpty(stdout)) log.AppendLine(stdout.TrimEnd());
                    if (!string.IsNullOrEmpty(stderr)) log.AppendLine(stderr.TrimEnd());
                }
            }
            catch (Exception exception)
            {
                log.AppendLine(exception.ToString());
            }

            running = false;
            double elapsed = EditorApplication.timeSinceStartup - startedAt;
            lastSummary = (exitCode == 0 ? "完成" : "失败（exit " + exitCode + "）") +
                          " · " + title + " · " + elapsed.ToString("0.0") + "s";

            if (log.Length == 0) log.AppendLine("（脚本没有输出）");

            if (exitCode == 0) Debug.Log("[ToolHub] " + lastSummary + "\n" + log);
            else Debug.LogError("[ToolHub] " + lastSummary + "\n" + log);

            Repaint();
            EditorApplication.delayCall += () =>
            {
                AssetDatabase.Refresh();
                CompilationPipeline.RequestScriptCompilation();
            };
        }

        private static string BuildPath()
        {
            string current = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            return "/opt/homebrew/bin:/usr/local/bin:/usr/local/share/dotnet:" + current;
        }
    }
}
