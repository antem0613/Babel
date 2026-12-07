using Babel.Gameplay;
using HighlightPlus;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static Babel.EditorTools.BuilderUtil;

namespace Babel.EditorTools
{
    /// <summary>
    /// VR から壁越しに PC プレイヤーの輪郭を見せるための準備。
    /// URP のレンダラーに Highlight Plus の Renderer Feature を足し、PC Network Player に <see cref="PCSeeThroughOutline"/> を付ける。
    /// 何度実行しても、既にあるものは足さない。
    /// </summary>
    public static class OutlineSetup
    {
        public const string PCNetworkPlayerPath = PrefabsDir + "/PC Network Player.prefab";

        [MenuItem("Babel/Setup/Set Up PC Outline For VR", priority = 132)]
        public static void Run()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("/HighlightPlus")) continue;
                AddFeature(AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path), path);
            }

            var root = PrefabUtility.LoadPrefabContents(PCNetworkPlayerPath);
            try
            {
                if (root.GetComponent<PCSeeThroughOutline>() == null)
                {
                    root.AddComponent<PCSeeThroughOutline>();
                    PrefabUtility.SaveAsPrefabAsset(root, PCNetworkPlayerPath);
                    Debug.Log($"[OutlineSetup] {PCNetworkPlayerPath} に PCSeeThroughOutline を追加");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void AddFeature(ScriptableRendererData data, string path)
        {
            if (data == null) return;
            foreach (var f in data.rendererFeatures)
                if (f is HighlightPlusRenderPassFeature) return;

            var feature = ScriptableObject.CreateInstance<HighlightPlusRenderPassFeature>();
            feature.name = "HighlightPlus";
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            // URP のレンダラーのインスペクターで「+」から足したときと同じ形にする
            var so = new SerializedObject(data);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedProperties();
            data.SetDirty();
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            Debug.Log($"[OutlineSetup] {path} に Highlight Plus の Renderer Feature を追加");
        }
    }
}
