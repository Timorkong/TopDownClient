using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace TopDown.EditorTools
{
    /// <summary>
    /// 工具总览：导出配置表/协议，以及启动/监听本地服务器。
    /// </summary>
    public sealed class ToolHubWindow : EditorWindow
    {
        private const string MenuPath = "Tools/TopDown/工具总览";

        [MenuItem(MenuPath)]
        public static void Open()
        {
            ToolHubWindow window = GetWindow<ToolHubWindow>("工具总览");
            window.minSize = new Vector2(540f, 620f);
            window.Show();
        }

        private int tab;
        private readonly string[] tabs = { "导出", "服务器" };

        private readonly StringBuilder exportLog = new StringBuilder();
        private Vector2 exportScroll;
        private bool exportRunning;
        private string exportTitle = string.Empty;
        private string exportSummary = "就绪";
        private double exportStartedAt;

        private readonly StringBuilder serverLog = new StringBuilder();
        private readonly ConcurrentQueue<string> serverLines = new ConcurrentQueue<string>();
        private Vector2 serverScroll;
        private Process serverProcess;
        private string serverSummary = "未启动";
        private double serverStartedAt;
        private bool portListening;
        private double nextProbeAt;
        private bool serverStarting;
        private int serverPort = 7777;

        private static string ProjectRoot
        {
            get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..")); }
        }

        private static string ServerRoot
        {
            get { return Path.Combine(ProjectRoot, "Server"); }
        }

        private static string ServerProject
        {
            get { return Path.Combine(ServerRoot, "TopDown.Server.csproj"); }
        }

        private void OnEnable()
        {
            EditorApplication.update += Tick;
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
        }

        private void Tick()
        {
            bool changed = false;
            string line;
            while (serverLines.TryDequeue(out line))
            {
                AppendServerLine(line);
                changed = true;
            }

            if (serverProcess != null && serverProcess.HasExited)
            {
                AppendServerLine("[server] exited with code " + serverProcess.ExitCode);
                serverProcess.Dispose();
                serverProcess = null;
                serverSummary = "已停止";
                changed = true;
            }

            if (EditorApplication.timeSinceStartup >= nextProbeAt)
            {
                nextProbeAt = EditorApplication.timeSinceStartup + 1.0;
                bool listening = ProbePort(serverPort);
                if (listening != portListening)
                {
                    portListening = listening;
                    changed = true;
                }
            }

            if (changed) Repaint();
        }

        private void OnGUI()
        {
            GUILayout.Space(6f);
            EditorGUILayout.LabelField("TopDown 工具总览", EditorStyles.boldLabel);
            GUILayout.Space(4f);

            tab = GUILayout.Toolbar(tab, tabs, GUILayout.Height(28f));
            GUILayout.Space(8f);

            if (tab == 0) DrawExportTab();
            else DrawServerTab();
        }

        // ── 导出 ─────────────────────────────────────────────────────────────
        private void DrawExportTab()
        {
            GUI.enabled = !exportRunning;
            if (GUILayout.Button("导出表格", GUILayout.Height(52f)))
            {
                ConfirmAndRun("导出表格",
                    Path.Combine(ProjectRoot, "Server/Tools/Luban/gen_client.sh"),
                    "将重新执行 Luban 导出，覆盖客户端与服务端的 C#/JSON。继续？");
            }

            GUILayout.Space(8f);

            if (GUILayout.Button("导出协议", GUILayout.Height(52f)))
            {
                ConfirmAndRun("导出协议",
                    Path.Combine(ProjectRoot, "Server/proto/gen.sh"),
                    "将重新生成 TopDown.Proto 的 C# 代码与 descriptor。继续？");
            }
            GUI.enabled = true;

            GUILayout.Space(8f);
            EditorGUILayout.LabelField("状态", exportRunning ? "正在执行：" + exportTitle : exportSummary);

            GUILayout.Space(4f);
            EditorGUILayout.LabelField("日志", EditorStyles.boldLabel);
            exportScroll = EditorGUILayout.BeginScrollView(exportScroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(exportLog.Length == 0 ? "（暂无日志）" : exportLog.ToString(),
                GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void ConfirmAndRun(string title, string scriptPath, string message)
        {
            if (exportRunning) return;

            if (!File.Exists(scriptPath))
            {
                exportSummary = "找不到脚本：" + scriptPath;
                ShowNotification(new GUIContent("找不到脚本：" + Path.GetFileName(scriptPath)));
                Debug.LogError("[ToolHub] " + exportSummary);
                return;
            }

            if (EditorUtility.DisplayDialog(title, message, "开始", "取消"))
            {
                RunScript(title, scriptPath);
            }
        }

        private void RunScript(string title, string scriptPath)
        {
            if (exportRunning) return;

            exportRunning = true;
            exportTitle = title;
            exportStartedAt = EditorApplication.timeSinceStartup;
            exportSummary = "正在执行：" + title;
            exportLog.Length = 0;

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
                    System.Threading.Tasks.Task<string> errorTask = started.StandardError.ReadToEndAsync();
                    string stdout = started.StandardOutput.ReadToEnd();
                    string stderr = errorTask.Result;
                    started.WaitForExit();
                    exitCode = started.ExitCode;

                    if (!string.IsNullOrEmpty(stdout)) exportLog.AppendLine(stdout.TrimEnd());
                    if (!string.IsNullOrEmpty(stderr)) exportLog.AppendLine(stderr.TrimEnd());
                }
            }
            catch (Exception exception)
            {
                exportLog.AppendLine(exception.ToString());
            }

            exportRunning = false;
            double elapsed = EditorApplication.timeSinceStartup - exportStartedAt;
            exportSummary = (exitCode == 0 ? "完成" : "失败（exit " + exitCode + "）") +
                            " · " + title + " · " + elapsed.ToString("0.0") + "s";

            if (exportLog.Length == 0) exportLog.AppendLine("（脚本没有输出）");

            if (exitCode == 0) Debug.Log("[ToolHub] " + exportSummary + "\n" + exportLog);
            else Debug.LogError("[ToolHub] " + exportSummary + "\n" + exportLog);

            Repaint();
            EditorApplication.delayCall += () =>
            {
                AssetDatabase.Refresh();
                CompilationPipeline.RequestScriptCompilation();
            };
        }

        // ── 服务器 ───────────────────────────────────────────────────────────
        private void DrawServerTab()
        {
            EditorGUILayout.LabelField("本地服务器", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("工程", ServerProject);
            serverPort = Mathf.Clamp(EditorGUILayout.IntField("端口", serverPort), 1, 65535);
            EditorGUILayout.LabelField("地址", "ws://127.0.0.1:" + serverPort + "/ws");
            EditorGUILayout.LabelField("端口监听", portListening ? "是" : "否");

            string processState = serverProcess != null && !serverProcess.HasExited ? "运行中" : "未运行";
            if (serverStarting) processState = "构建/启动中...";
            EditorGUILayout.LabelField("进程", processState);

            if (serverProcess != null && !serverProcess.HasExited)
            {
                double seconds = EditorApplication.timeSinceStartup - serverStartedAt;
                EditorGUILayout.LabelField("运行时长", TimeSpan.FromSeconds(seconds).ToString(@"mm\:ss"));
            }

            EditorGUILayout.LabelField("状态", serverSummary);

            GUILayout.Space(8f);
            GUILayout.BeginHorizontal();
            GUI.enabled = !serverStarting && (serverProcess == null || serverProcess.HasExited);
            if (GUILayout.Button("启动服务器", GUILayout.Height(40f)))
            {
                StartServer();
            }

            GUI.enabled = serverProcess != null && !serverProcess.HasExited;
            if (GUILayout.Button("停止服务器", GUILayout.Height(40f)))
            {
                StopServer();
            }
            GUI.enabled = true;

            if (GUILayout.Button("打开 Server 目录", GUILayout.Height(40f)))
            {
                if (Directory.Exists(ServerRoot)) EditorUtility.RevealInFinder(ServerRoot);
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("清空日志", GUILayout.Height(24f)))
            {
                serverLog.Length = 0;
                Repaint();
            }

            if (GUILayout.Button("检测端口", GUILayout.Height(24f)))
            {
                portListening = ProbePort(serverPort);
                serverSummary = portListening ? "端口 " + serverPort + " 正在监听" : "端口 " + serverPort + " 未监听";
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(4f);
            EditorGUILayout.LabelField("服务器日志", EditorStyles.boldLabel);
            serverScroll = EditorGUILayout.BeginScrollView(serverScroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(serverLog.Length == 0 ? "（暂无日志）" : serverLog.ToString(),
                GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void StartServer()
        {
            if (serverStarting) return;

            if (!File.Exists(ServerProject))
            {
                serverSummary = "找不到工程：" + ServerProject;
                AppendServerLine("[toolhub] " + serverSummary);
                return;
            }

            if (ProbePort(serverPort))
            {
                portListening = true;
                serverSummary = "端口 " + serverPort + " 已被占用，可能已有服务器在运行";
                AppendServerLine("[toolhub] " + serverSummary);
                return;
            }

            serverStarting = true;
            portListening = false;
            serverLog.Length = 0;
            serverSummary = "正在构建服务端...";
            Repaint();

            try
            {
                if (!BuildServer())
                {
                    serverSummary = "构建失败，请查看日志";
                    return;
                }

                string dll = FindServerDll();
                if (string.IsNullOrEmpty(dll))
                {
                    serverSummary = "找不到 TopDown.Server.dll";
                    AppendServerLine("[toolhub] " + serverSummary);
                    return;
                }

                ProcessStartInfo info = new ProcessStartInfo("dotnet", "\"" + dll + "\"")
                {
                    WorkingDirectory = ServerRoot,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                info.EnvironmentVariables["PATH"] = BuildPath();
                info.EnvironmentVariables["TOP_DOWN_PORT"] = serverPort.ToString();

                Process started = new Process { StartInfo = info, EnableRaisingEvents = true };
                started.OutputDataReceived += (sender, args) =>
                {
                    if (args.Data != null) serverLines.Enqueue(args.Data);
                };
                started.ErrorDataReceived += (sender, args) =>
                {
                    if (args.Data != null) serverLines.Enqueue(args.Data);
                };
                started.Start();
                started.BeginOutputReadLine();
                started.BeginErrorReadLine();

                serverProcess = started;
                serverStartedAt = EditorApplication.timeSinceStartup;
                serverSummary = "运行中 · 端口 " + serverPort;
                AppendServerLine("[toolhub] server process started");
            }
            catch (Exception exception)
            {
                serverSummary = "启动失败：" + exception.Message;
                AppendServerLine(exception.ToString());
            }
            finally
            {
                serverStarting = false;
                Repaint();
            }
        }

        private bool BuildServer()
        {
            AppendServerLine("[toolhub] dotnet build ...");
            ProcessStartInfo info = new ProcessStartInfo("dotnet", "build -v q")
            {
                WorkingDirectory = ServerRoot,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            info.EnvironmentVariables["PATH"] = BuildPath();

            try
            {
                using (Process build = new Process { StartInfo = info })
                {
                    build.Start();
                    System.Threading.Tasks.Task<string> errorTask = build.StandardError.ReadToEndAsync();
                    string stdout = build.StandardOutput.ReadToEnd();
                    string stderr = errorTask.Result;
                    build.WaitForExit();

                    if (!string.IsNullOrEmpty(stdout)) AppendServerLine(stdout.TrimEnd());
                    if (!string.IsNullOrEmpty(stderr)) AppendServerLine(stderr.TrimEnd());
                    AppendServerLine("[toolhub] build exit=" + build.ExitCode);
                    return build.ExitCode == 0;
                }
            }
            catch (Exception exception)
            {
                AppendServerLine(exception.ToString());
                return false;
            }
        }

        private string FindServerDll()
        {
            string debugRoot = Path.Combine(ServerRoot, "bin", "Debug");
            if (!Directory.Exists(debugRoot)) return string.Empty;

            string[] files = Directory.GetFiles(debugRoot, "TopDown.Server.dll", SearchOption.AllDirectories);
            if (files.Length == 0) return string.Empty;

            Array.Sort(files, (a, b) => File.GetLastWriteTime(b).CompareTo(File.GetLastWriteTime(a)));
            return files[0];
        }

        private void StopServer()
        {
            if (serverProcess == null || serverProcess.HasExited) return;

            try
            {
                serverProcess.Kill();
                serverProcess.WaitForExit(3000);
                serverSummary = "已停止";
                AppendServerLine("[toolhub] server stopped");
            }
            catch (Exception exception)
            {
                serverSummary = "停止失败：" + exception.Message;
                AppendServerLine(exception.ToString());
            }
            finally
            {
                serverProcess?.Dispose();
                serverProcess = null;
                portListening = ProbePort(serverPort);
                Repaint();
            }
        }

        private void AppendServerLine(string line)
        {
            serverLog.AppendLine(line);
            const int maxChars = 24000;
            if (serverLog.Length > maxChars) serverLog.Remove(0, serverLog.Length - maxChars);
        }

        private static bool ProbePort(int port)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult result = client.BeginConnect("127.0.0.1", port, null, null);
                    if (!result.AsyncWaitHandle.WaitOne(150)) return false;
                    client.EndConnect(result);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        private static string BuildPath()
        {
            string current = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            return "/opt/homebrew/bin:/usr/local/bin:/usr/local/share/dotnet:" + current;
        }
    }
}
