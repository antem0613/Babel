using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEditor;
using UnityEngine;

namespace Babel.EditorTools
{
    /// <summary>
    /// 調整が必要な値を 1 か所で編集するウィンドウ（Babel/Tuning）。
    /// 再生中に変えた値はすぐゲームに反映され、再生を止めても残る（ScriptableObject なので）。
    /// </summary>
    public class BabelTuningWindow : EditorWindow
    {
        static readonly string[] k_Tabs = { "プレイヤー", "ゲームモード", "アイテム", "エモート", "見た目" };

        int m_Tab;
        int m_ModeIndex;
        Vector2 m_Scroll;
        readonly Dictionary<Object, Editor> m_Editors = new();
        GUIStyle m_Help;

        [MenuItem("Babel/Tuning Window", priority = 1)]
        public static void Open()
        {
            var w = GetWindow<BabelTuningWindow>("Babel Tuning");
            w.minSize = new Vector2(420, 300);
        }

        void OnEnable()
        {
            EditorApplication.playModeStateChanged += _ => Repaint();
        }

        void OnDisable()
        {
            foreach (var e in m_Editors.Values) if (e != null) DestroyImmediate(e);
            m_Editors.Clear();
        }

        // 再生中は表示中の値（現在の状態など）を更新する
        void OnInspectorUpdate()
        {
            if (EditorApplication.isPlaying) Repaint();
        }

        void OnGUI()
        {
            m_Help ??= new GUIStyle(EditorStyles.helpBox) { fontSize = 11, richText = true, wordWrap = true };

            DrawHeader();
            m_Tab = GUILayout.Toolbar(m_Tab, k_Tabs, GUILayout.Height(24));
            EditorGUILayout.Space(4);

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            switch (m_Tab)
            {
                case 0: DrawPlayer(); break;
                case 1: DrawModes(); break;
                case 2: DrawItems(); break;
                case 3: DrawAsset<EmoteSet>(BabelContentBuilder.EmoteSetPath, "エモートの表示名と長さ（0 ならクリップの長さ）。クリップの差し替え後は Babel/Setup/Build Content でアニメーターを作り直す。"); break;
                case 4: DrawAsset<BabelVisualSettings>(BabelContentBuilder.VisualsPath, "配置プレビューやカプセルの色。マテリアルとフォントはビルダーが設定する。"); break;
            }
            EditorGUILayout.EndScrollView();
        }

        void DrawHeader()
        {
            if (EditorApplication.isPlaying)
            {
                var game = BabelGameManager.Instance;
                string live = "再生中: 変更はすぐ反映され、再生を止めても残ります。";
                if (game != null && game.IsSpawned)
                {
                    live += $"\n状態 <b>{game.State}</b> / {game.Mode} / CP {game.CurrentCheckpoint + 1} / 最高 {game.MaxHeight:0.0} m";
                    var floor = RisingFloor.Instance;
                    if (floor != null && floor.IsActive) live += $" / 床 {floor.Height:0.0} m";
                    if (VRInventory.Instance != null) live += $" / アイテム {VRInventory.Instance.Count}";
                }
                EditorGUILayout.LabelField(live, m_Help);
            }
            else
            {
                EditorGUILayout.LabelField("値を変えて再生すると反映されます。再生中に変えた値もそのまま保存されます。", m_Help);
            }
        }

        // ------------------------------------------------------------------

        void DrawPlayer()
        {
            var tuning = AssetDatabase.LoadAssetAtPath<BabelTuning>(BabelContentBuilder.TuningPath);
            if (tuning == null)
            {
                EditorGUILayout.HelpBox("BabelTuning がまだありません。", MessageType.Info);
                if (GUILayout.Button("作成する")) CreateTuning();
                return;
            }
            Hint("PC の移動・視点・エモート、VR の配置操作・腰のカプセル、表示、配置判定、せり上がる床の見た目。");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("アセットを選択", GUILayout.Width(110))) Select(tuning);
                if (GUILayout.Button("既定値に戻す", GUILayout.Width(110)) &&
                    EditorUtility.DisplayDialog("既定値に戻す", "プレイヤー調整値をすべて既定値に戻しますか？（元に戻すで取り消せます）", "戻す", "キャンセル"))
                {
                    Undo.RecordObject(tuning, "Reset Babel Tuning");
                    var defaults = CreateInstance<BabelTuning>();
                    EditorUtility.CopySerialized(defaults, tuning);
                    DestroyImmediate(defaults);
                    EditorUtility.SetDirty(tuning);
                }
            }
            DrawEditor(tuning);
        }

        static void CreateTuning()
        {
            BuilderUtil.LoadOrCreate<BabelTuning>(BabelContentBuilder.TuningPath);
            AssetDatabase.SaveAssets();
        }

        void DrawModes()
        {
            var configs = AssetDatabase.FindAssets("t:GameModeConfig")
                .Select(g => AssetDatabase.LoadAssetAtPath<GameModeConfig>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(c => c != null).OrderBy(c => c.name).ToArray();
            if (configs.Length == 0)
            {
                EditorGUILayout.HelpBox("GameModeConfig がありません。Babel/Setup/Build Content を実行してください。", MessageType.Info);
                return;
            }

            // 再生中は今使っている設定を最初に選ぶ
            var active = BabelGameManager.Instance != null ? BabelGameManager.Instance.Config : null;
            var names = configs.Select(c => c == active ? $"{c.name}（使用中）" : c.name).ToArray();
            m_ModeIndex = Mathf.Clamp(m_ModeIndex, 0, configs.Length - 1);
            m_ModeIndex = EditorGUILayout.Popup("設定", m_ModeIndex, names);
            Hint("Story / Endless は本番用、Sandbox は機能テスト用（T01〜T03）。インベントリ数、補充数、クリア条件、詰み判定、エンドレスの間隔、せり上がる床の速さなど。");
            if (GUILayout.Button("アセットを選択", GUILayout.Width(110))) Select(configs[m_ModeIndex]);
            DrawEditor(configs[m_ModeIndex]);
        }

        void DrawItems()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(BabelContentBuilder.CatalogPath);
            if (catalog == null)
            {
                EditorGUILayout.HelpBox("ItemCatalog がありません。Babel/Setup/Build Content を実行してください。", MessageType.Info);
                return;
            }

            EditorGUILayout.LabelField("アイテム一覧", EditorStyles.boldLabel);
            Hint("重み 0 で抽選から外れる。難易度は高さ別プール（下の解禁表）と対応。形を変えるときは Prefab を開く。");
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("ID", GUILayout.Width(32));
                GUILayout.Label("名前", GUILayout.MinWidth(80));
                GUILayout.Label("難易度", GUILayout.Width(110));
                GUILayout.Label("重み", GUILayout.Width(50));
                GUILayout.Label("色", GUILayout.Width(50));
                GUILayout.Label("VR", GUILayout.Width(24));
                GUILayout.Label("", GUILayout.Width(60));
            }

            foreach (var item in catalog.items)
            {
                if (item == null) continue;
                var so = new SerializedObject(item);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(item.id.ToString(), GUILayout.Width(32));
                    EditorGUILayout.PropertyField(so.FindProperty("displayName"), GUIContent.none, GUILayout.MinWidth(80));
                    var diff = so.FindProperty("difficulty");
                    if (diff != null) EditorGUILayout.IntSlider(diff, 1, 5, GUIContent.none, GUILayout.Width(110));
                    else GUILayout.Label("—", GUILayout.Width(110));
                    EditorGUILayout.PropertyField(so.FindProperty("weight"), GUIContent.none, GUILayout.Width(50));
                    EditorGUILayout.PropertyField(so.FindProperty("capsuleColor"), GUIContent.none, GUILayout.Width(50));
                    var vr = so.FindProperty("requiresVR");
                    if (vr != null) EditorGUILayout.PropertyField(vr, GUIContent.none, GUILayout.Width(24));
                    else GUILayout.Label("", GUILayout.Width(24));
                    if (GUILayout.Button("詳細", GUILayout.Width(60)))
                    {
                        Select(item);
                        if (item is PathPieceDefinition p && p.prefab != null) EditorGUIUtility.PingObject(p.prefab);
                    }
                }
                so.ApplyModifiedProperties();
            }

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("抽選ルール", EditorStyles.boldLabel);
            Hint("高さごとの難易度の解禁、最新難易度の重み倍率、破壊アイテムの出現率。");
            var cso = new SerializedObject(catalog);
            EditorGUILayout.PropertyField(cso.FindProperty("unlocks"), true);
            EditorGUILayout.PropertyField(cso.FindProperty("latestDifficultyWeightMultiplier"));
            EditorGUILayout.PropertyField(cso.FindProperty("destroyerChancePerRefill"));
            cso.ApplyModifiedProperties();
        }

        void DrawAsset<T>(string path, string hint) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                EditorGUILayout.HelpBox($"{typeof(T).Name} がありません。Babel/Setup/Build Content を実行してください。", MessageType.Info);
                return;
            }
            Hint(hint);
            if (GUILayout.Button("アセットを選択", GUILayout.Width(110))) Select(asset);
            DrawEditor(asset);
        }

        // ------------------------------------------------------------------

        void DrawEditor(Object target)
        {
            if (!m_Editors.TryGetValue(target, out var editor) || editor == null)
            {
                editor = Editor.CreateEditor(target);
                m_Editors[target] = editor;
            }
            EditorGUILayout.Space(4);
            editor.OnInspectorGUI();
        }

        void Hint(string text) => EditorGUILayout.LabelField(text, m_Help);

        static void Select(Object o)
        {
            Selection.activeObject = o;
            EditorGUIUtility.PingObject(o);
        }
    }
}
