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
        public const string T04 = TestScenesDir + "/T04_StoryFlow.unity";
        public const string T05 = TestScenesDir + "/T05_Endless.unity";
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
            if (Need(T04)) BuildCourseScene(T04, GameRules.Story(), "T04 ストーリー通し", true, "vr-place", "story-flow", "story-gameover-retry", "rising-floor");
            if (Need(T05)) BuildCourseScene(T05, GameRules.Endless(), "T05 エンドレス", true, "endless-generate", "rising-floor");
            EditorSceneManager.OpenScene(T04);
        }

        [MenuItem("Babel/Tests/Open T01 PC Movement", priority = 220)] static void OpenT01() => Open(T01);
        [MenuItem("Babel/Tests/Open T02 VR Placement", priority = 221)] static void OpenT02() => Open(T02);
        [MenuItem("Babel/Tests/Open T03 Puzzles", priority = 222)] static void OpenT03() => Open(T03);
        [MenuItem("Babel/Tests/Open T04 Story Flow", priority = 223)] static void OpenT04() => Open(T04);
        [MenuItem("Babel/Tests/Open T05 Endless", priority = 224)] static void OpenT05() => Open(T05);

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

        static readonly string[] k_GeneratedRoots = { "Course", "Ground", "Game Systems", "Local Rig Spawner", "PC Rig", "VR Rig" };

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
            var track = BuildStoryCourse(out _);
            AddSystems(GameRules.Story(), track, requireBothRoles: true);
            AddRigs(track);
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

            AddSystems(GameRules.Sandbox(), track, requireBothRoles: false);
            AddRigs(track);
            AddTestHarness(PlayerRole.PC, requireBothRoles: false, "pc-jump", "pc-ledge-jump", "pc-fall-respawn", "emote");
            FinishScene(scene, T01);
        }

        /// <summary>T02: VR のインベントリ・配置・回転・破壊。</summary>
        static void BuildT02()
        {
            var scene = NewScene();
            AddLight();
            AddGround();
            var course = new GameObject("Course").transform;
            var track = AddTrack(course, new Vector3(0, 0, -2));

            // 配置範囲: スポーンの前方 20 m 四方、高さ 12 m
            var station = AddStation(course, "Station 0", new Vector3(-12, 5, 8), new Vector3(1, 0, 0),
                new Vector3(0, 6, 10), Quaternion.identity, new Vector3(20, 12, 20));
            track.stations.Add(station);

            // 目標のチェックポイント（高台）
            Box(course, "TargetDeck", new Vector3(4, 5.75f, 16), new Vector3(4, 0.5f, 4), ContentBuilder.PathMaterial);
            var cp = AddCheckpoint(course, "Checkpoint 0", new Vector3(4, 6, 16));
            track.checkpoints.Add(cp);
            var station1 = AddStation(course, "Station 1", new Vector3(-8, 11, 20), new Vector3(1, 0, 0),
                new Vector3(4, 12, 22), Quaternion.identity, new Vector3(16, 12, 12));
            track.stations.Add(station1);

            Label(course, "T02 VR 配置: カプセルを握る→トリガーで確定 / スティック左右で回転\nF9 破壊アイテム / F3 補充", new Vector3(0, 9, 22), 1.2f);

            AddSystems(GameRules.Sandbox(), track, requireBothRoles: false);
            AddRigs(track);
            AddTestHarness(PlayerRole.VR, requireBothRoles: false, "vr-place", "vr-destroy", "vr-placer-ui");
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
                if (def.difficulty < 3) continue;
                float px = -14 + col * 4f;
                PlaceStatic(course, def.id, new Vector3(px, 0, 2), 0);
                Label(course, $"{def.displayName}\n難易度{def.difficulty}{(def.requiresVR ? " / VR" : "")}", new Vector3(px, 4.2f, -0.5f), 0.7f);
                col++;
            }
            Label(course, "T03 パズル: E ボタン / Z 赤 X 青 C 黄 V 緑（押している間）", new Vector3(0, 6f, 8), 1.2f);

            AddSystems(GameRules.Sandbox(), track, requireBothRoles: false);
            AddRigs(track);
            AddTestHarness(PlayerRole.PC, requireBothRoles: false, "puzzle-button-door", "puzzle-red-bridge", "puzzle-combo-door");
            FinishScene(scene, T03);
        }

        /// <summary>T04/T05: チェックポイント 2 個＋ゴールの小さなコース。1 人でも F2/F5 で進められる。</summary>
        static void BuildCourseScene(string path, GameRules rules, string title, bool test, params string[] scenarios)
        {
            var scene = NewScene();
            AddLight();
            AddGround();
            var track = BuildStoryCourse(out var course);
            Label(course, $"{title}\nF2 目の前に配置 / F5 次のチェックポイント", new Vector3(0, 5, -8), 1.2f);
            AddSystems(rules, track, requireBothRoles: false);
            AddRigs(track);
            if (test) AddTestHarness(PlayerRole.PC, requireBothRoles: false, scenarios);
            FinishScene(scene, path);
        }

        /// <summary>スポーン → CP0 → CP1 → ゴール。区間ごとに VR の立ち位置と配置範囲がある。</summary>
        static CourseTrack BuildStoryCourse(out Transform course)
        {
            course = new GameObject("Course").transform;
            var track = AddTrack(course, new Vector3(0, 0, 0));

            var points = new[]
            {
                new Vector3(0, 0, 0),      // spawn
                new Vector3(0, 6, 14),     // CP0
                new Vector3(14, 12, 14),   // CP1
                new Vector3(14, 18, 0),    // goal
            };

            for (int i = 1; i < points.Length; i++)
            {
                var p = points[i];
                Box(course, $"Deck{i}", p + new Vector3(0, -0.25f, 0), new Vector3(4, 0.5f, 4), ContentBuilder.PathMaterial);
                if (i < points.Length - 1) track.checkpoints.Add(AddCheckpoint(course, $"Checkpoint {i - 1}", p));
                else track.goal = AddGoal(course, "Goal", p);
            }

            for (int s = 0; s < points.Length - 1; s++)
                track.stations.Add(AddSectionStation(course, s, points[s], points[s + 1]));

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

        static CourseTrack AddTrack(Transform course, Vector3 spawn)
        {
            var track = course.gameObject.AddComponent<CourseTrack>();
            var sp = new GameObject("PC Spawn").transform;
            sp.SetParent(course, false);
            sp.position = spawn;
            track.pcSpawn = sp;
            return track;
        }

        static VRStation AddStation(Transform course, string name, Vector3 position, Vector3 lookDir, Vector3 volumeCenter, Quaternion volumeRot, Vector3 volumeSize)
        {
            var go = new GameObject(name);
            go.transform.SetParent(course, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(lookDir, Vector3.up);
            var st = go.AddComponent<VRStation>();
            // 立ち位置の足場（見えるように）
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "StationFloor";
            floor.transform.SetParent(go.transform, false);
            floor.transform.localPosition = new Vector3(0, -0.05f, 0);
            floor.transform.localScale = new Vector3(2f, 0.05f, 2f);
            floor.GetComponent<Renderer>().sharedMaterial = ContentBuilder.CheckpointMaterial;
            floor.AddComponent<PlacementIgnore>();

            var vol = new GameObject($"{name} PlacementVolume");
            vol.transform.SetParent(course, false);
            vol.transform.SetPositionAndRotation(volumeCenter, volumeRot);
            var box = vol.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = volumeSize;
            st.placementVolume = box;
            return st;
        }

        /// <summary>from → to の区間用。VR は区間の横・少し上から見下ろす。</summary>
        static VRStation AddSectionStation(Transform course, int section, Vector3 from, Vector3 to)
        {
            var flat = Vector3.ProjectOnPlane(to - from, Vector3.up);
            var dir = flat.normalized;
            var side = Vector3.Cross(Vector3.up, dir);
            var mid = (from + to) * 0.5f;
            var pos = mid - side * 11f + Vector3.up * 5f;
            var look = Vector3.ProjectOnPlane(mid - pos, Vector3.up);
            float height = Mathf.Abs(to.y - from.y) + 10f;
            var size = new Vector3(14f, height, flat.magnitude + 8f);
            return AddStation(course, $"Station {section}", pos, look, mid + Vector3.up * 2f, Quaternion.LookRotation(dir, Vector3.up), size);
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

        static void AddSystems(GameRules rules, CourseTrack track, bool requireBothRoles)
        {
            var go = new GameObject("Game Systems");
            var no = go.AddComponent<NetworkObject>();
            // DA ではセッションオーナーが常に持つ（オーナー交代で引き継ぐ）
            var so = new SerializedObject(no);
            var ownership = so.FindProperty("Ownership");
            if (ownership != null)
            {
                ownership.intValue = (int)NetworkObject.OwnershipStatus.SessionOwner;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            var gm = go.AddComponent<GameManager>();
            SetPrivate(gm, "m_Catalog", AssetDatabase.LoadAssetAtPath<ItemCatalog>(ContentBuilder.CatalogPath));
            SetPrivate(gm, "m_Track", track);
            SetPrivate(gm, "m_RequireBothRoles", requireBothRoles);
            // ルールと見た目はシーンに直接持たせる（インスペクターで調整）
            SetField(gm, "m_Rules", rules);
            SetField(gm, "m_Visuals", ContentBuilder.CreateVisualSettings());
            go.AddComponent<VRInventory>();
            go.AddComponent<PlacedPieceRegistry>();
            go.AddComponent<PuzzleStateStore>();
            go.AddComponent<ColorSignalHub>();
            go.AddComponent<RisingFloor>();
        }

        static void SetField(Object target, string field, object value)
        {
            var f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            f.SetValue(target, value);
            EditorUtility.SetDirty(target);
        }

        /// <summary>
        /// PC リグと VR リグをシーンに置く（どちらも非アクティブ）。再生時に LocalRigSpawner がロールに合う方を有効にする。
        /// 操作の数値は各リグのコンポーネントをインスペクターで調整する。
        /// </summary>
        static void AddRigs(CourseTrack track)
        {
            var spawnPose = track.SpawnPose;
            var pc = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ContentBuilder.PCRigPath));
            pc.name = "PC Rig";
            pc.transform.SetPositionAndRotation(spawnPose.position, spawnPose.rotation);
            pc.SetActive(false);

            var vr = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ContentBuilder.VRRigPath));
            vr.name = "VR Rig";
            if (track.stations.Count > 0) vr.transform.SetPositionAndRotation(track.stations[0].StandPose.position, track.stations[0].StandPose.rotation);
            // VR のゲーム用コンポーネントは XR Origin に付ける（シーン上の上書きとして持つ）
            var origin = vr.GetComponentInChildren<Unity.XR.CoreUtils.XROrigin>(true);
            var target = origin != null ? origin.gameObject : vr;
            target.AddComponent<VRPathPlacer>();
            target.AddComponent<VRInventoryView>();
            target.AddComponent<VRColorButtons>();
            target.AddComponent<VRStationFollower>();
            target.AddComponent<VRStatusDisplay>();
            vr.SetActive(false);

            var go = new GameObject("Local Rig Spawner");
            var spawner = go.AddComponent<LocalRigSpawner>();
            SetPrivate(spawner, "m_PCRig", pc);
            SetPrivate(spawner, "m_VRRig", vr);
            SetPrivate(spawner, "m_XRSimulatorPrefab", AssetDatabase.LoadAssetAtPath<GameObject>(ContentBuilder.XRSimulatorPath));
            SetPrivate(spawner, "m_Track", track);
        }

        static void AddTestHarness(PlayerRole defaultRole, bool requireBothRoles, params string[] scenarios)
        {
            // テスト専用の NetworkManager（クライアント・サーバー型、127.0.0.1）
            var nmGo = new GameObject("Test NetworkManager");
            var nm = nmGo.AddComponent<NetworkManager>();
            var utp = nmGo.AddComponent<UnityTransport>();
            utp.SetConnectionData("127.0.0.1", 7777, "0.0.0.0");
            nm.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = utp,
                EnableSceneManagement = true,
                ConnectionApproval = true,
                TickRate = 30,
                ForceSamePrefabs = true,
            };
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(ContentBuilder.PlayerPrefabsListPath);
            if (list != null) nm.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(list);

            var boot = new GameObject("Test Session");
            var bootstrap = boot.AddComponent<TestSessionBootstrap>();
            bootstrap.defaultRole = defaultRole;
            bootstrap.requireBothRoles = requireBothRoles;
            bootstrap.pcNetworkPlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ContentBuilder.PCNetworkPlayerPath);
            bootstrap.vrNetworkPlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ContentBuilder.VRNetworkPlayerPath);
            boot.AddComponent<DebugCheats>();
            var runner = boot.AddComponent<ScenarioRunner>();
            runner.sceneScenarios = scenarios;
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
            Debug.Log($"[SceneBuilder] scene saved: {path}");
        }
    }
}
