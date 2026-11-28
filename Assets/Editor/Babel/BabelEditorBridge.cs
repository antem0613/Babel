using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Babel.EditorTools
{
    /// <summary>
    /// 外部ツール（CLI のアシスタント等）からエディタを操作するための、ファイル経由のコマンド受付。
    ///
    /// <para>使い方: <c>Temp/BabelBridge/request.txt</c> に
    /// 1 行目 = リクエスト ID、2 行目 = コマンド、3 行目以降 = 引数 を書くと、
    /// エディタが実行して <c>Temp/BabelBridge/response-&lt;ID&gt;.txt</c> に結果を書く。</para>
    ///
    /// <para>実行できるのは下の <see cref="Execute"/> にあるコマンドと、"Babel/" で始まるメニューだけ。
    /// Temp フォルダは Git 管理外なので、リポジトリには何も残らない。</para>
    /// </summary>
    [InitializeOnLoad]
    public static class BabelEditorBridge
    {
        const string k_EnabledPrefKey = "Babel.EditorBridge.Enabled";
        const double k_PollInterval = 0.5;

        static readonly string s_Dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/BabelBridge"));
        static string RequestPath => Path.Combine(s_Dir, "request.txt");

        static double s_NextPoll;
        static readonly List<string> s_Logs = new();
        static readonly object s_LogLock = new();

        public static bool Enabled
        {
            get => EditorPrefs.GetBool(k_EnabledPrefKey, true);
            set => EditorPrefs.SetBool(k_EnabledPrefKey, value);
        }

        static BabelEditorBridge()
        {
            EditorApplication.update += Poll;
            Application.logMessageReceivedThreaded += OnLog;
        }

        [MenuItem("Babel/Editor Bridge/Enable", priority = 900)]
        static void Enable() { Enabled = true; Debug.Log("[BabelBridge] enabled"); }

        [MenuItem("Babel/Editor Bridge/Disable", priority = 901)]
        static void Disable() { Enabled = false; Debug.Log("[BabelBridge] disabled"); }

        static void OnLog(string condition, string stackTrace, LogType type)
        {
            lock (s_LogLock)
            {
                var line = $"[{DateTime.Now:HH:mm:ss}] {type}: {condition}";
                if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                    line += "\n" + stackTrace;
                s_Logs.Add(line);
                if (s_Logs.Count > 2000) s_Logs.RemoveRange(0, 500);
            }
        }

        static void Poll()
        {
            if (!Enabled || EditorApplication.timeSinceStartup < s_NextPoll) return;
            s_NextPoll = EditorApplication.timeSinceStartup + k_PollInterval;

            if (!File.Exists(RequestPath)) return;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(RequestPath);
                File.Delete(RequestPath); // 先に消す。ドメインリロードを起こすコマンドで無限ループしないように
            }
            catch (IOException)
            {
                return; // 書き込み途中。次のポーリングで読む
            }

            if (lines.Length < 2) return;
            var id = lines[0].Trim();
            var command = lines[1].Trim();
            var args = new List<string>();
            for (int i = 2; i < lines.Length; i++)
                if (!string.IsNullOrWhiteSpace(lines[i])) args.Add(lines[i].Trim());

            string result;
            try
            {
                result = Execute(command, args);
            }
            catch (Exception e)
            {
                result = "ERROR\n" + e;
            }

            WriteResponse(id, command, result);
        }

        static void WriteResponse(string id, string command, string body)
        {
            Directory.CreateDirectory(s_Dir);
            var sb = new StringBuilder();
            sb.AppendLine($"id: {id}");
            sb.AppendLine($"command: {command}");
            sb.AppendLine($"time: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"playing: {EditorApplication.isPlaying}, compiling: {EditorApplication.isCompiling}, compileFailed: {EditorUtility.scriptCompilationFailed}");
            sb.AppendLine("---");
            sb.AppendLine(body);
            var path = Path.Combine(s_Dir, $"response-{id}.txt");
            File.WriteAllText(path + ".tmp", sb.ToString());
            if (File.Exists(path)) File.Delete(path);
            File.Move(path + ".tmp", path);
        }

        static string Execute(string command, List<string> args)
        {
            switch (command)
            {
                case "ping":
                    return "pong";

                case "refresh":
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    return "refreshed (compile may follow)";

                case "menu":
                    {
                        if (args.Count == 0) return "ERROR: menu path required";
                        var path = args[0];
                        if (!path.StartsWith("Babel/")) return "ERROR: only Babel/ menu items are allowed";
                        if (EditorApplication.isPlaying) return "ERROR: stop play mode first";
                        var ok = EditorApplication.ExecuteMenuItem(path);
                        return ok ? $"executed {path}" : $"ERROR: menu not found: {path}";
                    }

                case "open":
                    {
                        if (args.Count == 0) return "ERROR: scene path required";
                        if (EditorApplication.isPlaying) return "ERROR: stop play mode first";
                        EditorSceneManager.OpenScene(args[0], OpenSceneMode.Single);
                        return $"opened {args[0]}";
                    }

                case "play":
                    {
                        if (EditorApplication.isPlaying) return "already playing";
                        if (args.Count > 0)
                            EditorSceneManager.OpenScene(args[0], OpenSceneMode.Single);
                        ClearLogs();
                        EditorApplication.isPlaying = true;
                        return "entering play mode";
                    }

                case "stop":
                    EditorApplication.isPlaying = false;
                    return "exiting play mode";

                case "screenshot":
                    {
                        if (!EditorApplication.isPlaying) return "ERROR: screenshot needs play mode";
                        var file = args.Count > 0 ? args[0] : Path.Combine(s_Dir, "screenshot.png");
                        ScreenCapture.CaptureScreenshot(file);
                        return $"screenshot requested: {file} (written at end of next frame)";
                    }

                case "hook":
                    {
                        // Babel.Testing.TestHooks の静的メソッドを呼ぶ（再生中のみ）
                        if (!EditorApplication.isPlaying) return "ERROR: hook needs play mode";
                        if (args.Count == 0) return "ERROR: hook name required";
                        var type = Type.GetType("Babel.Testing.TestHooks, Assembly-CSharp");
                        var method = type?.GetMethod(args[0], System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.IgnoreCase);
                        if (method == null) return $"ERROR: hook not found: {args[0]}";
                        var hookArgs = args.GetRange(1, args.Count - 1).ToArray();
                        return method.Invoke(null, new object[] { hookArgs })?.ToString() ?? "(null)";
                    }

                case "logs":
                    return DumpLogs(args.Count > 0 && args[0] == "keep");

                case "clear-logs":
                    ClearLogs();
                    return "cleared";

                case "status":
                    {
                        var sb = new StringBuilder();
                        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                        {
                            var s = EditorSceneManager.GetSceneAt(i);
                            sb.AppendLine($"scene: {s.path} dirty: {s.isDirty} loaded: {s.isLoaded}");
                        }
                        return sb.ToString();
                    }

                default:
                    return $"ERROR: unknown command '{command}'. commands: ping, refresh, menu, open, play, stop, screenshot, logs, clear-logs, status";
            }
        }

        static string DumpLogs(bool keep)
        {
            lock (s_LogLock)
            {
                var text = s_Logs.Count == 0 ? "(no logs)" : string.Join("\n", s_Logs);
                if (!keep) s_Logs.Clear();
                return text;
            }
        }

        static void ClearLogs()
        {
            lock (s_LogLock) s_Logs.Clear();
        }
    }
}
