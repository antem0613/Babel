using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Babel.EditorTools
{
    /// <summary>
    /// 2 人テスト用のスタンドアロン（Windows）をビルドする。テスト用シーンを含める。
    ///
    /// 例: エディタで T04 を再生（ホスト / PC）し、
    /// <c>Builds/TestPlayer/BabelTest.exe -babelRole VR -babelClient -screen-fullscreen 0</c> を起動するとクライアント（VR）として入る。
    /// <c>-babelScenario net-vr -babelQuitWhenDone -logFile log.txt</c> を付けると自動検証して終了する。
    /// </summary>
    static class TestPlayerBuilder
    {
        public const string OutputPath = "Builds/TestPlayer/BabelTest.exe";

        [MenuItem("Babel/Tests/Build Test Player (Windows)", priority = 240)]
        public static void Build()
        {
            var options = new BuildPlayerOptions
            {
                scenes = new[] { SceneBuilder.T04, SceneBuilder.T02, SceneBuilder.T03, SceneBuilder.T05, SceneBuilder.T01 },
                locationPathName = OutputPath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            var report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"[TestPlayerBuilder] {s.result} {s.totalTime.TotalSeconds:0}s errors={s.totalErrors} → {OutputPath}");
        }
    }
}
