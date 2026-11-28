using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Babel.EditorTools
{
    /// <summary>
    /// テスト用シーン（Assets/Scenes/Tests/）を通常のビルドから外す。
    /// Netcode はシーン管理のためにプレイ中のシーンを Build Settings に自動で追加するので、
    /// 何もしないとテスト用シーンが製品ビルドに入ってしまう。
    /// スタンドアロンでテストしたいときはメニューで含めるように切り替える。
    /// </summary>
    [InitializeOnLoad]
    static class TestScenesBuildFilter
    {
        const string k_PrefKey = "Babel.IncludeTestScenesInBuild";
        const string k_MenuPath = "Babel/Tests/Include Test Scenes In Player Build";
        const string k_TestDir = "Assets/Scenes/Tests/";

        static TestScenesBuildFilter()
        {
            BuildPlayerWindow.RegisterBuildPlayerHandler(Build);
        }

        static bool Include
        {
            get => EditorPrefs.GetBool(k_PrefKey, false);
            set => EditorPrefs.SetBool(k_PrefKey, value);
        }

        [MenuItem(k_MenuPath, priority = 260)]
        static void Toggle() => Include = !Include;

        [MenuItem(k_MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(k_MenuPath, Include);
            return true;
        }

        static void Build(BuildPlayerOptions options)
        {
            if (!Include && options.scenes != null)
            {
                var filtered = options.scenes.Where(s => !s.Replace('\\', '/').StartsWith(k_TestDir)).ToArray();
                if (filtered.Length != options.scenes.Length)
                    Debug.Log($"[Babel] テスト用シーンを {options.scenes.Length - filtered.Length} 個ビルドから除外しました（{k_MenuPath} で切替）");
                options.scenes = filtered;
            }
            BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(options);
        }
    }
}
