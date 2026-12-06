using System.Collections.Generic;
using System.Reflection;
using Babel.Gameplay;
using Babel.Testing;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Babel.EditorTools.BuilderUtil;

namespace Babel.EditorTools
{
    /// <summary>
    /// 機能ごとのテスト用シーンを生成する。どのシーンも開いて再生するだけで、ロビーを通さずに動く。
    /// 2 人での確認は Multiplayer Play Mode（Window > Multiplayer > Multiplayer Play Mode）で Player 2 を有効にする。
    /// </summary>
    public static class SceneBuilder
    {
        public const string T01 = TestScenesDir + "/T01_PCMovement.unity";
        public const string T02 = TestScenesDir + "/T02_VRPlacement.unity";
        public const string T03 = TestScenesDir + "/T03_Puzzles.unity";
        public const string T04 = TestScenesDir + "/T04_CourseFlow.unity";
        public const string T05 = TestScenesDir + "/T05_Endless.unity";
        public const string T06 = TestScenesDir + "/T06_NewPieces.unity";
        public const string GameScenePath = "Assets/Scenes/GameScene.unity";

        /// <summary>
        /// 素材を作り、無いテスト用シーンだけ作る。既にあるシーンは上書きしない
        /// （シーン上で調整した値を消さないため）。作り直したいときは「Recreate Test Scenes」。
        /// </summary>
        [MenuItem("Babel/Build All (Content + Test Scenes)", priority = 0)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ContentBuilder.BuildContent();
            BuildTestScenesInternal(overwrite: false);
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] content and missing test scenes built");
        }

        /// <summary>テスト用シーンを作り直す。シーン上で調整した値は初期値に戻る。</summary>
        [MenuItem("Babel/Tests/Recreate Test Scenes (overwrite)", priority = 200)]
        public static void RecreateTestScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ContentBuilder.BuildContent();
            BuildTestScenesInternal(overwrite: true);
        }

        static void BuildTestScenesInternal(bool overwrite)
        {
            EnsureFolder(TestScenesDir);
            bool Need(string path) => overwrite || AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null;
            if (Need(T01)) BuildT01();
            if (Need(T02)) BuildT02();
            if (Need(T03)) BuildT03();
            if (Need(T04)) BuildCourseScene(T04, GameRules.Normal(), "T04 通し", true, "vr-place", "course-flow", "gameover-retry", "rising-floor");
            if (Need(T05)) BuildCourseScene(T05, GameRules.Endless(), "T05 エンドレス", true, "endless-generate", "rising-floor");
            if (Need(T06)) BuildT06();
            EditorSceneManager.OpenScene(T04);
        }

        [MenuItem("Babel/Tests/Open T01 PC Movement", priority = 220)] static void OpenT01() => Open(T01);
        [MenuItem("Babel/Tests/Open T02 VR Placement", priority = 221)] static void OpenT02() => Open(T02);
        [MenuItem("Babel/Tests/Open T03 Puzzles", priority = 222)] static void OpenT03() => Open(T03);
        [MenuItem("Babel/Tests/Open T04 Course Flow", priority = 223)] static void OpenT04() => Open(T04);
        [MenuItem("Babel/Tests/Open T05 Endless", priority = 224)] static void OpenT05() => Open(T05);
        [MenuItem("Babel/Tests/Open T06 New Pieces", priority = 225)] static void OpenT06() => Open(T06);

        /// <summary>道とカタログを作り直してから T06 を作り直す（ほかのシーンには触らない）。</summary>
        [MenuItem("Babel/Tests/Recreate T06 New Pieces (overwrite)", priority = 210)]
        public static void RecreateT06()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ContentBuilder.BuildPiecesMenu();
            BuildT06();
        }

        static void Open(string path)
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(path);
        }

        /// <summary>
        /// GameScene にゲーム本体（コース、ゲームシステム、リグ生成）を置く。テスト用の部品は置かない。
        /// GameScene は空のシーンだったので、既定のカメラは削除する（リグが自分のカメラを持つ）。
        /// </summary>
        [MenuItem("Babel/Setup/Populate GameScene", priority = 120)]
        public static void PopulateGameScene() => PopulateGameSceneInternal(overwrite: false);

        /// <summary>GameScene の生成物を消して作り直す。シーン上で調整した値は初期値に戻る。</summary>
        [MenuItem("Babel/Setup/Recreate GameScene (overwrite)", priority = 121)]
        public static void RecreateGameScene() => PopulateGameSceneInternal(overwrite: true);

        static readonly string[] k_GeneratedRoots = { "Course", "Ground", "Game Systems", "Player Rigs", "Local Rig Spawner", "PC Rig", "VR Rig" };

        static void PopulateGameSceneInternal(bool overwrite)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            ContentBuilder.BuildContent();
            var scene = EditorSceneManager.OpenScene(GameScenePath);
            if (overwrite)
            {
                foreach (var go in scene.GetRootGameObjects())
                    if (System.Array.IndexOf(k_GeneratedRoots, go.name) >= 0 || go.name.StartsWith("Babel ")) Object.DestroyImmediate(go);
            }
            else if (Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include) != null)
            {
                Debug.Log("[SceneBuilder] GameScene には既にゲームシステムがあるので何もしません（調整値を残すため）。作り直すときは Recreate GameScene。");
                return;
            }
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponent<Camera>() != null) Object.DestroyImmediate(go);
            if (Object.FindFirstObjectByType<Light>() == null) AddLight();
            AddGround();
            var rules = GameRules.Normal();
            BuildSpiralCourse(out _, rules, rules.checkpointsToClear, goal: true);
            AddSystems(rules, requireBothRoles: true);
            AddRigs();
            FinishScene(scene, GameScenePath);
        }

        // ------------------------------------------------------------------
        // Scenes
        // ------------------------------------------------------------------

        /// <summary>T01: PC の移動・2 段ジャンプ・落下復帰・動く床・エモート。</summary>
        static void BuildT01()
        {
            var scene = NewScene();
            AddLight();
            AddGround();
            var course = new GameObject("Course").transform;
            var track = AddTrack(course, new Vector3(0, 0, -4));

            // 歩いて登れる階段・坂、ジャンプが必要な足場、動く床を並べる
            float x = -9;
            foreach (var id in new[] { 3, 5, 7, 9, 8, 12 })
            {
                PlaceStatic(course, id, new Vector3(x, 0, 4), 0);
                Label(course, PieceName(id), new Vector3(x, 3.2f, 1.5f));
                x += 4f;
            }
            // 2 段ジャンプで届く段差（1.6 m）と届かない段差（3 m）
            Box(course, "Ledge1.6", new Vector3(-6, 0.8f, -8), new Vector3(3, 1.6f, 3), ContentBuilder.PathMaterial);
            Label(course, "1.6m（2段ジャンプ）", new Vector3(-6, 2.6f, -6.4f));
            Box(course, "Ledge3", new Vector3(0, 1.5f, -8), new Vector3(3, 3f, 3), ContentBuilder.PathMaterial);
            Label(course, "3m（届かない）", new Vector3(0, 3.8f, -6.4f));
            // 落下復帰を試す高台（地面が無い穴の上）
            PlaceStatic(course, 3, new Vector3(8, 0, -8), 0);
            Box(course, "HighDeck", new Vector3(8, 1.75f, -4.5f), new Vector3(3, 0.5f, 3), ContentBuilder.PathMaterial);
            Label(course, "落下復帰はスポーンへ", new Vector3(8, 4f, -4.5f));

            Label(course, "T01 PC 移動 / 1〜4: エモート（三人称で確認）", new Vector3(0, 4.5f, 10), 1.4f);

            AddSystems(GameRules.Sandbox(), requireBothRoles: false);
            AddRigs();
            AddTestHarness(PlayerRole.PC, requireBothRoles: false, "pc-jump", "pc-ledge-jump", "pc-fall-respawn", "pc-crouch", "emote");
            FinishScene(scene, T01);
        }

        /// <summary>T02: VR のインベントリ・配置・回転・破壊。中心に VR、まわりにらせんのコース（チェックポイント 1 つ）。</summary>
        static void BuildT02()
        {
            var scene = NewScene();
            AddLight();
            AddGround();
            var rules = GameRules.Sandbox();
            BuildSpiralCourse(out var course, rules, 1, goal: false);

            Label(course, "T02 VR 配置: カプセルを握る→手元に出る→離して確定（カプセルで離すと戻す） / スティック左右で回転\nF9 破壊アイテム / F3 補充", new Vector3(0, 9, 12), 1.2f);

            AddSystems(rules, requireBothRoles: false);
            AddRigs();
            AddTestHarness(PlayerRole.VR, requireBothRoles: false, "vr-place", "vr-destroy", "vr-placer-ui", "vr-zipline", "vr-generated");
            FinishScene(scene, T02);
        }

        /// <summary>T03: 全パズルを並べた展示場。Z X C V で VR の色ボタンを代わりに押せる。</summary>
        static void BuildT03()
        {
            var scene = NewScene();
            AddLight();
            AddGround();
            var course = new GameObject("Course").transform;
            var track = AddTrack(course, new Vector3(0, 0, -6));

            int col = 0;
            foreach (var def in ContentBuilder.BuiltPieces)
            {
                if (def.difficulty < 3 || def.id > 17) continue;
                float px = -14 + col * 4f;
                PlaceStatic(course, def.id, new Vector3(px, 0, 2), 0);
                Label(course, $"{def.displayName}\n難易度{def.difficulty}{(def.requiresVR ? " / VR" : "")}", new Vector3(px, 4.2f, -0.5f), 0.7f);
                col++;
            }
            Label(course, "T03 パズル: E ボタン / Z 赤 X 青 C 黄 V 緑（押している間）", new Vector3(0, 6f, 8), 1.2f);

            AddSystems(GameRules.Sandbox(), requireBothRoles: false);
            AddRigs();
            AddTestHarness(PlayerRole.PC, requireBothRoles: false, "puzzle-button-door", "puzzle-red-bridge", "puzzle-combo-door");
            FinishScene(scene, T03);
        }

        /// <summary>
        /// T06: 追加した道（ID 18〜36）を難易度ごとの列に並べた展示場と、追加オブジェクト（はしご・たいほう・ロープ・ジップライン・バネ・手すり）の見本。
        /// PC で歩いて試せる。Z X C V で VR の色ボタンを代わりに押せる。VR で置いて試すときは F12 で新しい道を渡す。
        /// </summary>
        static void BuildT06()
        {
            var scene = NewScene();
            AddLight();
            AddGround();
            var course = new GameObject("Course").transform;
            AddTrack(course, new Vector3(0, 0, -34));

            // 難易度ごとに 1 列（手前から 1〜5）。各列は x 方向に 7m 間隔
            var byDifficulty = new SortedDictionary<int, List<PathPieceDefinition>>();
            foreach (var def in ContentBuilder.BuiltPieces)
            {
                if (def.id < 18 || def is AttachmentDefinition || def is GeneratedPieceDefinition) continue;
                if (!byDifficulty.TryGetValue(def.difficulty, out var list)) byDifficulty[def.difficulty] = list = new List<PathPieceDefinition>();
                list.Add(def);
            }
            foreach (var kv in byDifficulty)
            {
                float z = -8f + (kv.Key - 1) * 11f;
                float x = -(kv.Value.Count - 1) * 3.5f;
                foreach (var def in kv.Value)
                {
                    PlaceStatic(course, def.id, new Vector3(x, 0, z), 0);
                    Label(course, $"{def.displayName}\n難易度{def.difficulty} / {def.style.ToJapanese()}{(def.climbable ? " / 登れる" : "")}{(def.requiresVR ? " / VR" : "")}",
                        new Vector3(x, 5.5f, z - 4.5f), 0.6f);
                    x += 7f;
                }
            }

            // 追加オブジェクトの見本（z = -14 の列）と、置けるかの判定に使う何も付いていない道（z = -22 の列）
            float az = -20f;
            // ロープ: 4m の隙間をはさんだ 2 本の道にかける
            // ロープ: 道の端に置き、4m の隙間の上に垂らす
            PlaceStatic(course, 1, new Vector3(-16, 0, az - 3), 0);
            PlaceStatic(course, 1, new Vector3(-16, 0, az + 5), 0);
            PlaceStatic(course, 50, new Vector3(-16, 0.5f, az - 1.6f), 0);
            Label(course, "ロープ（E でつかまる / 前後でこぐ / ジャンプで飛び出す）", new Vector3(-16, 6f, az - 6.5f), 0.6f);
            // ジップライン: 高い台の上の道のソケットから、低い道のソケットへ（ゲームでは VR がソケットを選んで張る）
            Box(course, "ZiplineTower", new Vector3(-6, 1.5f, az - 5), new Vector3(2, 3, 4), ContentBuilder.PathMaterial);
            var zipHigh = PlaceStatic(course, 1, new Vector3(-6, 3, az - 5), 0);
            var zipLow = PlaceStatic(course, 1, new Vector3(-6, 0, az + 5), 0);
            var zipDef = ContentBuilder.BuiltPieces.Find(d => d.id == 51) as ZiplineDefinition;
            var socketHigh = zipHigh.GetComponentsInChildren<ZiplineSocket>()[1].transform.position;
            var socketLow = zipLow.GetComponentsInChildren<ZiplineSocket>()[0].transform.position;
            ZiplineVisual.Build(course, zipDef, socketHigh, socketLow, Vector3.forward, "Zipline");
            Label(course, "ジップライン（高い方のゲートで E でつかまる / 端で勢いよく放り出される）\nゲームでは VR が道のソケット 2 か所を選んで張る", new Vector3(-6, 7f, az - 7.5f), 0.6f);
            // バネ
            PlaceStatic(course, 1, new Vector3(4, 0, az), 0);
            PlaceStatic(course, 52, new Vector3(4, 0.5f, az), 0);
            // 高い所から落ちるほど高く跳ね返るのを試す台（3m）
            Box(course, "TrampolineTower", new Vector3(4, 1.5f, az + 3.5f), new Vector3(2, 3, 2), ContentBuilder.PathMaterial);
            Label(course, "トランポリン（落ちてきた高さの 1.3 倍まで跳ね返る）", new Vector3(4, 4.5f, az - 2.5f), 0.6f);
            // 手すり
            PlaceStatic(course, 1, new Vector3(12, 0, az), 0);
            PlaceStatic(course, 53, new Vector3(12, 0.5f, az), 0);
            Label(course, "手すり", new Vector3(12, 3f, az - 2.5f), 0.6f);
            // はしご: 道の上に立てる（前後どちらからでも登れ、登り切ると先端の上に立てる）
            PlaceStatic(course, 1, new Vector3(-26, 0, az), 0);
            PlaceStatic(course, 24, new Vector3(-26, 0.5f, az), 0);
            Label(course, "はしご（前へ進むと登る / 先端の上に立てる）", new Vector3(-26, 5.5f, az - 2.5f), 0.6f);
            // 大砲: 道の上に据える（E で入ると撃ち出される）
            PlaceStatic(course, 1, new Vector3(-36, 0, az), 0);
            PlaceStatic(course, 37, new Vector3(-36, 0.5f, az), 0);
            Label(course, "たいほう（E で入ると撃ち出される）", new Vector3(-36, 5.5f, az - 2.5f), 0.6f);
            // ワープのあな: 低い道の穴と、高い台の上の道の穴を結ぶ（ゲームでは VR がソケット 2 か所を選ぶ）
            var warpLow = PlaceStatic(course, 1, new Vector3(30, 0, az - 4), 0);
            Box(course, "WarpTower", new Vector3(30, 1.5f, az + 6), new Vector3(2, 3, 4), ContentBuilder.PathMaterial);
            var warpHigh = PlaceStatic(course, 1, new Vector3(30, 3, az + 6), 0);
            var warpDef = ContentBuilder.BuiltPieces.Find(d => d.id == 57) as WarpDefinition;
            ZiplineVisual.Build(course, warpDef, warpLow.GetComponentsInChildren<ZiplineSocket>()[1].transform.position,
                warpHigh.GetComponentsInChildren<ZiplineSocket>()[0].transform.position, Vector3.forward, "Warp");
            Label(course, "ワープのあな（乗るともう片方へ）", new Vector3(30, 4f, az - 6.5f), 0.6f);
            // 判定用（何も付いていない 2 本の道）
            var a = PlaceStatic(course, 1, new Vector3(20, 0, az - 4), 0);
            var b = PlaceStatic(course, 1, new Vector3(20, 0, az + 4), 0);
            a.name = "AttachTestA";
            b.name = "AttachTestB";
            Label(course, "（追加オブジェクトの判定用）", new Vector3(20, 3f, az - 6.5f), 0.6f);

            // 形をパターン番号から計算で作る道の見本（地面を奥へ広げた所に、形の特徴ごとに並べる）
            Box(course, "GroundGenerated", new Vector3(0, -0.5f, 112f), new Vector3(80, 1, 144), ContentBuilder.GroundMaterial);
            float gx = -33f;
            foreach (var (id, gz, tags) in new[]
            {
                (60, 50f, new[] { "straight", "turn", "scurve", "stairs", "ramp" }),
                (61, 66f, new[] { "straight", "turn" }),
                (62, 82f, new[] { "single", "cross", "double" }),
                (63, 98f, new[] { "low", "high", "mixed" }),
                (64, 114f, new[] { "gap", "nogap" }),
                (65, 128f, new[] { "alternate", "progressive" }),
                (66, 142f, new[] { "low", "high", "mixed" }),
            })
            {
                var gdef = ContentBuilder.BuiltPieces.Find(d => d.id == id) as GeneratedPieceDefinition;
                gx = -33f;
                foreach (var (variant, tag) in ContentBuilder.SampleVariants(gdef, tags, 2))
                {
                    var go = gdef.Create(variant, course, false, $"{gdef.name}_{tag}_{variant}");
                    go.transform.position = new Vector3(gx, 0, gz);
                    var layout = gdef.GetLayout(variant);
                    Label(course, $"{gdef.displayName}（{tag}）\n#{variant} 長さ {layout.metrics.length:0.0}m 上り {layout.metrics.rise:0.0}m 難易度{layout.Difficulty}",
                        new Vector3(gx, 4f, gz - 2f), 0.5f);
                    gx += 7f;
                }
            }

            // 組み合わせの道（大きいので間を広く）
            {
                var combo = ContentBuilder.BuiltPieces.Find(d => d.id == 67) as GeneratedPieceDefinition;
                float cx = -32f;
                foreach (var (variant, tag) in ContentBuilder.SampleVariants(combo, new[] { "m2", "m3", "rise", "sensors" }, 1))
                {
                    var go = combo.Create(variant, course, false, $"{combo.name}_{tag}_{variant}");
                    go.transform.position = new Vector3(cx, 0, 158f);
                    var layout = combo.GetLayout(variant);
                    string names = string.Join("＋", layout.modules.ConvertAll(m => ContentBuilder.BuiltPieces.Find(d => d.id == m.itemId).displayName));
                    Label(course, $"{combo.displayName}（{tag}）\n#{variant} {names}\n長さ {layout.metrics.length:0.0}m 上り {layout.metrics.rise:0.0}m 難易度{layout.Difficulty}",
                        new Vector3(cx, 5f, 156f), 0.45f);
                    cx += 16f;
                }
            }

            Label(course, "T06 新しい道: Z 赤 X 青 C 黄 V 緑（押している間） / F12 VR に新しい道を渡す", new Vector3(0, 8f, -30), 1.2f);

            AddSystems(GameRules.Sandbox(), requireBothRoles: false);
            AddRigs();
            AddTestHarness(PlayerRole.PC, requireBothRoles: false,
                "pieces-data", "draw-weights", "attach-rules", "pc-run", "pc-crouch", "pad-bounce", "conveyor-wind", "crumble", "ladder-cable", "cannon", "zipline-sockets", "moving-pieces", "color-pieces", "crouch-pieces", "run-pieces", "supply-pieces", "visibility-pieces", "warp", "generated-pieces", "generated-gimmicks", "generated-combo", "puzzle-tuning", "skip-guards");
            FinishScene(scene, T06);
        }

        /// <summary>T04/T05: チェックポイント 2 個＋ゴールの小さなコース。1 人でも F2/F5 で進められる。</summary>
        static void BuildCourseScene(string path, GameRules rules, string title, bool test, params string[] scenarios)
        {
            var scene = NewScene();
            AddLight();
            AddGround();
            BuildSpiralCourse(out var course, rules, 2, goal: rules.mode == GameMode.Normal);
            Label(course, $"{title}\nF2 目の前に配置 / F5 次のチェックポイント", new Vector3(0, 5, -12), 1.2f);
            AddSystems(rules, requireBothRoles: false);
            AddRigs();
            if (test) AddTestHarness(PlayerRole.PC, requireBothRoles: false, scenarios);
            FinishScene(scene, path);
        }

        /// <summary>
        /// 中心（原点）に VR が立ち、PC はまわりをらせん状に登るコース。スポーン → CP0 → … → ゴール。
        /// 位置は CourseTrack がらせんの計算で決める（ここでは同じ計算でエディタ上にも並べておく）。
        /// 足場はチェックポイント・ゴールの子にするので、一緒に動く。
        /// </summary>
        static CourseTrack BuildSpiralCourse(out Transform course, GameRules rules, int checkpointCount, bool goal)
        {
            course = new GameObject("Course").transform;
            var track = AddTrack(course, Vector3.zero, spiral: true);

            for (int i = 0; i < checkpointCount; i++)
            {
                var cp = AddCheckpoint(course, $"Checkpoint {i}", Vector3.zero);
                cp.platform = Box(cp.transform, "Deck", new Vector3(0, -0.25f, 0), new Vector3(4, 0.5f, 4), ContentBuilder.PathMaterial);
                track.checkpoints.Add(cp);
            }
            if (goal)
            {
                track.goal = AddGoal(course, "Goal", Vector3.zero);
                track.goal.platform = Box(track.goal.transform, "Deck", new Vector3(0, -0.25f, 0), new Vector3(4, 0.5f, 4), ContentBuilder.PathMaterial);
            }
            track.ApplySpiralLayout(rules);
            return track;
        }

        // ------------------------------------------------------------------
        // Building blocks
        // ------------------------------------------------------------------

        static int s_NextFixedUid;

        static Scene NewScene()
        {
            s_NextFixedUid = PuzzleHost.k_FixedUidBase;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            return scene;
        }

        static void AddLight()
        {
            var go = new GameObject("Directional Light");
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            light.shadows = LightShadows.Soft;
            go.transform.rotation = Quaternion.Euler(50, -30, 0);
        }

        static void AddGround()
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "Ground";
            g.transform.position = new Vector3(0, -0.5f, 0);
            g.transform.localScale = new Vector3(80, 1, 80);
            g.GetComponent<Renderer>().sharedMaterial = ContentBuilder.GroundMaterial;
            g.isStatic = true;
        }

        /// <param name="spiral">らせんのコースにするか。オフならシーンに置いた位置のまま（機能テストの展示場用）</param>
        static CourseTrack AddTrack(Transform course, Vector3 spawn, bool spiral = false)
        {
            var track = course.gameObject.AddComponent<CourseTrack>();
            track.spiralLayout = spiral;
            var sp = new GameObject("PC Spawn").transform;
            sp.SetParent(course, false);
            sp.position = spawn;
            track.pcSpawn = sp;
            return track;
        }

        static Checkpoint AddCheckpoint(Transform course, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(course, false);
            go.transform.position = position;
            var cp = go.AddComponent<Checkpoint>();
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Indicator";
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0, 0.03f, 0);
            ring.transform.localScale = new Vector3(2.6f, 0.03f, 2.6f);
            ring.GetComponent<Renderer>().sharedMaterial = ContentBuilder.CheckpointMaterial;
            cp.indicator = ring.GetComponent<Renderer>();
            var flag = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            flag.name = "Pole";
            Object.DestroyImmediate(flag.GetComponent<Collider>());
            flag.transform.SetParent(go.transform, false);
            flag.transform.localPosition = new Vector3(1.6f, 1.25f, 0);
            flag.transform.localScale = new Vector3(0.1f, 1.25f, 0.1f);
            flag.GetComponent<Renderer>().sharedMaterial = ContentBuilder.CheckpointMaterial;
            cp.markers = new[] { ring, flag };
            return cp;
        }

        static Goal AddGoal(Transform course, string name, Vector3 position)
        {
            var go = new GameObject(name);
            go.transform.SetParent(course, false);
            go.transform.position = position;
            var goal = go.AddComponent<Goal>();
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "GoalBeam";
            Object.DestroyImmediate(beam.GetComponent<Collider>());
            beam.transform.SetParent(go.transform, false);
            beam.transform.localPosition = new Vector3(0, 5f, 0);
            beam.transform.localScale = new Vector3(2.4f, 5f, 2.4f);
            beam.GetComponent<Renderer>().sharedMaterial = ContentBuilder.GoalMaterial;
            goal.activeVisual = beam;
            return goal;
        }

        static GameObject PlaceStatic(Transform parent, int itemId, Vector3 position, int rotationStep)
        {
            var def = ContentBuilder.BuiltPieces.Find(d => d.id == itemId);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab, parent);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 90 * rotationStep, 0));
            // マップ固定のパズルは uid を固定で振る（配置した道の uid と被らない範囲）
            var host = go.GetComponent<PuzzleHost>();
            if (host != null) host.SetFixedUidForEditor(++s_NextFixedUid);
            return go;
        }

        static string PieceName(int id)
        {
            var def = ContentBuilder.BuiltPieces.Find(d => d.id == id);
            return def != null ? def.displayName : id.ToString();
        }

        static void Label(Transform parent, string text, Vector3 position, float size = 1f)
        {
            var go = new GameObject($"Label: {text.Split('\n')[0]}");
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = text;
            tmp.fontSize = 4f * size;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(12f, 3f);
            tmp.color = Color.white;
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(ContentBuilder.JapaneseFontPath);
            if (font != null) tmp.font = font;
            // スポーン側（-Z）から読めるように
            go.transform.rotation = Quaternion.LookRotation(Vector3.forward);
        }

        /// <summary>
        /// ゲームシステム（プレハブ）を置く。調整値はプレハブで持ち、シーンにはルールと「両ロール必須」だけを上書きとして残す。
        /// コースは GameManager が実行時に探す。
        /// </summary>
        static void AddSystems(GameRules rules, bool requireBothRoles)
        {
            var go = SharedPrefabs.Place(SharedPrefabs.GameSystemsPath);
            var gm = go.GetComponent<GameManager>();
            SharedPrefabs.Override(gm, () => SetFieldValue(gm, "m_Rules", rules));
            SetPrivate(gm, "m_RequireBothRoles", requireBothRoles);
        }

        /// <summary>
        /// PC リグと VR リグ（とスポナー）のプレハブを置く。再生時に LocalRigSpawner がロールに合う方を有効にし、
        /// コースのスポーン位置へ動かす。操作の数値はプレハブ（PC Game Rig / VR Game Rig）で調整する。
        /// </summary>
        static void AddRigs()
        {
            SharedPrefabs.Place(SharedPrefabs.PlayerRigsPath);
        }

        /// <summary>テスト用の接続とシナリオ（プレハブ）を置く。ロールとシナリオだけをシーンの上書きにする。</summary>
        static void AddTestHarness(PlayerRole defaultRole, bool requireBothRoles, params string[] scenarios)
        {
            SharedPrefabs.Place(SharedPrefabs.TestNetworkManagerPath);
            var boot = SharedPrefabs.Place(SharedPrefabs.TestSessionPath);
            var bootstrap = boot.GetComponent<TestSessionBootstrap>();
            SharedPrefabs.Override(bootstrap, () =>
            {
                bootstrap.defaultRole = defaultRole;
                bootstrap.requireBothRoles = requireBothRoles;
            });
            var runner = boot.GetComponent<ScenarioRunner>();
            SharedPrefabs.Override(runner, () => runner.sceneScenarios = scenarios);
        }

        static void FinishScene(Scene scene, string path)
        {
            EnsureFolder(System.IO.Path.GetDirectoryName(path));
            EditorSceneManager.SaveScene(scene, path);

            // シーン内 NetworkObject の GlobalObjectIdHash はシーン保存後でないと決まらないので、保存してから更新する
            var onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var no in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    onValidate?.Invoke(no, null);
                    EditorUtility.SetDirty(no);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, path);
            AddToBuildScenes(path);
            Debug.Log($"[SceneBuilder] scene saved: {path}");
        }

        /// <summary>ビルドのシーン一覧に入れる（入っていないと、再生時に Netcode が追加するか尋ねるダイアログで止まる）。</summary>
        static void AddToBuildScenes(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
