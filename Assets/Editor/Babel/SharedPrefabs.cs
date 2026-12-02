using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Babel.Gameplay;
using Babel.Testing;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Babel.EditorTools.BuilderUtil;

namespace Babel.EditorTools
{
    /// <summary>
    /// シーンをまたいで共通のオブジェクトのプレハブ。調整値はプレハブで持ち、シーンにはシーンごとに違う値
    /// （ゲームのルール、テストの設定）だけを上書きとして残す。
    /// <list type="bullet">
    /// <item>Game Systems: GameManager とゲーム全体の同期コンポーネント。シーンごとに違うのはルール（m_Rules）だけ</item>
    /// <item>Player Rigs: LocalRigSpawner + PC Rig + VR Rig。位置とコースは実行時に決まるので上書き無し</item>
    /// <item>VR Game Rig: VR Local Player のバリアントに VR のゲーム用コンポーネントを付けたもの</item>
    /// <item>Test NetworkManager / Test Session: テスト用シーンの接続とシナリオ。ロールとシナリオだけ上書き</item>
    /// </list>
    /// 無いときだけ作る（プレハブで調整した値をビルダーの再実行で消さないため）。
    /// </summary>
    public static class SharedPrefabs
    {
        public const string GameSystemsPath = PrefabsDir + "/Game Systems.prefab";
        public const string VRGameRigPath = PrefabsDir + "/VR Game Rig.prefab";
        public const string PlayerRigsPath = PrefabsDir + "/Player Rigs.prefab";
        public const string TestNetworkManagerPath = PrefabsDir + "/Test NetworkManager.prefab";
        public const string TestSessionPath = PrefabsDir + "/Test Session.prefab";

        static readonly System.Type[] k_VRGameComponents =
        {
            typeof(VRPlayerScale), typeof(VRPathPlacer), typeof(VRInventoryView), typeof(VRColorButtons), typeof(VRStationFollower), typeof(VRStatusDisplay),
        };

        public static void EnsureAll()
        {
            EnsureFolder(PrefabsDir);
            if (!Exists(GameSystemsPath)) BuildGameSystems();
            if (!Exists(VRGameRigPath)) BuildVRGameRig();
            else AddMissingVRGameComponents();
            if (!Exists(PlayerRigsPath)) BuildPlayerRigs();
            if (!Exists(TestNetworkManagerPath)) BuildTestNetworkManager();
            if (!Exists(TestSessionPath)) BuildTestSession();
        }

        static bool Exists(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path) != null;
        static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

        static void Save(GameObject root, string path)
        {
            try { PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { Object.DestroyImmediate(root); }
            Debug.Log($"[SharedPrefabs] created {path}");
        }

        // ------------------------------------------------------------------
        // 作成
        // ------------------------------------------------------------------

        static void BuildGameSystems()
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
            SetPrivate(gm, "m_RequireBothRoles", true);
            // コースは m_Track が空なら CourseTrack.Instance を使うので、プレハブでは空のまま
            SetFieldValue(gm, "m_Rules", GameRules.Story());
            SetFieldValue(gm, "m_Visuals", ContentBuilder.CreateVisualSettings());
            go.AddComponent<VRInventory>();
            go.AddComponent<PlacedPieceRegistry>();
            go.AddComponent<PuzzleStateStore>();
            go.AddComponent<ColorSignalHub>();
            go.AddComponent<RisingFloor>();
            Save(go, GameSystemsPath);
        }

        static void BuildVRGameRig()
        {
            // VR Local Player のバリアント（元のプレハブは StartMenu でも使うので直接は変えない）
            var vr = (GameObject)PrefabUtility.InstantiatePrefab(Load(ContentBuilder.VRRigPath));
            vr.name = "VR Game Rig";
            var target = VRGameTarget(vr);
            foreach (var t in k_VRGameComponents) target.AddComponent(t);
            Save(vr, VRGameRigPath);
        }

        /// <summary>
        /// 既にある VR Game Rig に、あとから増えたゲーム用コンポーネントを足す（調整した値はそのまま）。
        /// </summary>
        [MenuItem("Babel/Setup/Add Missing VR Game Components", priority = 131)]
        public static void AddMissingVRGameComponents()
        {
            var root = PrefabUtility.LoadPrefabContents(VRGameRigPath);
            try
            {
                var target = VRGameTarget(root);
                bool changed = false;
                foreach (var t in k_VRGameComponents)
                {
                    if (target.GetComponent(t) != null) continue;
                    target.AddComponent(t);
                    changed = true;
                    Debug.Log($"[SharedPrefabs] {VRGameRigPath} に {t.Name} を追加");
                }
                if (changed) PrefabUtility.SaveAsPrefabAsset(root, VRGameRigPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>VR のゲーム用コンポーネントを付ける場所（XR Origin）。</summary>
        static GameObject VRGameTarget(GameObject vrRig)
        {
            var origin = vrRig.GetComponentInChildren<XROrigin>(true);
            return origin != null ? origin.gameObject : vrRig;
        }

        static void BuildPlayerRigs()
        {
            var root = new GameObject("Player Rigs");
            var pc = (GameObject)PrefabUtility.InstantiatePrefab(Load(ContentBuilder.PCRigPath), root.transform);
            pc.name = "PC Rig";
            pc.SetActive(false);
            var vr = (GameObject)PrefabUtility.InstantiatePrefab(Load(VRGameRigPath), root.transform);
            vr.name = "VR Rig";
            vr.SetActive(false);
            // ロールに合う方を有効にし、コースのスポーン位置 / 立ち位置へ動かす（コースは実行時に探す）
            var spawner = root.AddComponent<LocalRigSpawner>();
            SetPrivate(spawner, "m_PCRig", pc);
            SetPrivate(spawner, "m_VRRig", vr);
            SetPrivate(spawner, "m_XRSimulatorPrefab", Load(ContentBuilder.XRSimulatorPath));
            Save(root, PlayerRigsPath);
        }

        static void BuildTestNetworkManager()
        {
            // テスト専用の NetworkManager（クライアント・サーバー型、127.0.0.1）
            var go = new GameObject("Test NetworkManager");
            var nm = go.AddComponent<NetworkManager>();
            var utp = go.AddComponent<UnityTransport>();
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
            Save(go, TestNetworkManagerPath);
        }

        static void BuildTestSession()
        {
            var go = new GameObject("Test Session");
            var bootstrap = go.AddComponent<TestSessionBootstrap>();
            bootstrap.defaultRole = PlayerRole.PC;
            bootstrap.requireBothRoles = false;
            bootstrap.pcNetworkPlayerPrefab = Load(ContentBuilder.PCNetworkPlayerPath);
            bootstrap.vrNetworkPlayerPrefab = Load(ContentBuilder.VRNetworkPlayerPath);
            go.AddComponent<DebugCheats>();
            go.AddComponent<ScenarioRunner>();
            Save(go, TestSessionPath);
        }

        // ------------------------------------------------------------------
        // シーンに置く
        // ------------------------------------------------------------------

        public static GameObject Place(string path)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Load(path));
            return go;
        }

        /// <summary>プレハブのインスタンス上の値を変え、シーンの上書きとして残す。</summary>
        public static void Override(Component target, System.Action change)
        {
            change();
            PrefabUtility.RecordPrefabInstancePropertyModifications(target);
            EditorUtility.SetDirty(target);
        }

        // ------------------------------------------------------------------
        // 既存シーンの移行
        // ------------------------------------------------------------------

        static readonly string[] k_Scenes =
        {
            SceneBuilder.GameScenePath, SceneBuilder.T01, SceneBuilder.T02, SceneBuilder.T03, SceneBuilder.T04, SceneBuilder.T05,
        };

        /// <summary>
        /// 生成済みのシーンの共通オブジェクトをプレハブのインスタンスに置き換える。
        /// プレハブの値は GameScene（テスト用は T04）のものを使い、他のシーンとの違いは上書きとして残してログに出す。
        /// </summary>
        [MenuItem("Babel/Setup/Move Shared Scene Objects To Prefabs", priority = 130)]
        public static void MigrateScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureAll();
            SeedFrom(SceneBuilder.GameScenePath, seedSystems: true, seedVR: true, seedTest: false);
            SeedFrom(SceneBuilder.T04, seedSystems: false, seedVR: false, seedTest: true);
            EditPrefab(TestNetworkManagerPath, dst =>
            {
                var n = dst.GetComponent<NetworkManager>();
                if (n.NetworkConfig.NetworkTransport == null) n.NetworkConfig.NetworkTransport = dst.GetComponent<UnityTransport>();
            });

            foreach (var path in k_Scenes)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var name = System.IO.Path.GetFileNameWithoutExtension(path);

                var systems = Convert(scene, "Game Systems", GameSystemsPath);
                if (systems != null)
                {
                    // コースは実行時に探すので、シーンの参照は外す
                    var gm = systems.GetComponent<GameManager>();
                    var gso = new SerializedObject(gm);
                    var track = gso.FindProperty("m_Track");
                    if (track != null && track.prefabOverride) PrefabUtility.RevertPropertyOverride(track, InteractionMode.AutomatedAction);
                }

                ReplaceRigs(scene, name);
                var nm = Convert(scene, "Test NetworkManager", TestNetworkManagerPath);
                if (nm != null)
                {
                    // 変換時に「同じインスタンス内の UnityTransport への参照」が上書きとして残るので戻す（戻しても参照先は同じ）
                    var nso = new SerializedObject(nm.GetComponent<NetworkManager>());
                    var transport = nso.FindProperty("NetworkConfig.NetworkTransport");
                    if (transport != null && transport.prefabOverride) PrefabUtility.RevertPropertyOverride(transport, InteractionMode.AutomatedAction);
                }
                var session = Convert(scene, "Test Session", TestSessionPath);

                FixNetworkObjectHashes(scene);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);

                foreach (var root in new[] { systems, nm, session, Find(scene, "Player Rigs") })
                    if (root != null) LogOverrides(name, root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[SharedPrefabs] scenes migrated");
        }

        static GameObject Find(Scene scene, string name) => scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);

        /// <summary>プレハブの値を、既存シーンの調整済みの値で上書きする。</summary>
        static void SeedFrom(string scenePath, bool seedSystems, bool seedVR, bool seedTest)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null) return;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            if (seedSystems)
            {
                var src = Find(scene, "Game Systems");
                if (src != null && !PrefabUtility.IsPartOfPrefabInstance(src))
                    EditPrefab(GameSystemsPath, dst =>
                    {
                        CopyComponents(src, dst, typeof(NetworkObject));
                        var gm = dst.GetComponent<GameManager>();
                        SetPrivate(gm, "m_Track", (Object)null);
                    });
            }
            if (seedVR)
            {
                var src = Find(scene, "VR Rig");
                if (src != null)
                    EditPrefab(VRGameRigPath, dst =>
                    {
                        var from = VRGameTarget(src);
                        var to = VRGameTarget(dst);
                        foreach (var t in k_VRGameComponents)
                        {
                            var a = from.GetComponent(t);
                            var b = to.GetComponent(t);
                            if (a != null && b != null) EditorUtility.CopySerialized(a, b);
                        }
                    });
            }
            if (seedTest)
            {
                var nm = Find(scene, "Test NetworkManager");
                if (nm != null && !PrefabUtility.IsPartOfPrefabInstance(nm))
                    EditPrefab(TestNetworkManagerPath, dst =>
                    {
                        CopyComponents(nm, dst);
                        // シーンの UnityTransport への参照は写せない（空になる）ので、プレハブ内のものを指し直す
                        dst.GetComponent<NetworkManager>().NetworkConfig.NetworkTransport = dst.GetComponent<UnityTransport>();
                    });
                var session = Find(scene, "Test Session");
                if (session != null && !PrefabUtility.IsPartOfPrefabInstance(session))
                    EditPrefab(TestSessionPath, dst =>
                    {
                        CopyComponents(session, dst);
                        // ロールとシナリオはシーンごとの上書きにするので、プレハブは既定に戻す
                        var b = dst.GetComponent<TestSessionBootstrap>();
                        b.defaultRole = PlayerRole.PC;
                        b.requireBothRoles = false;
                        dst.GetComponent<ScenarioRunner>().sceneScenarios = new string[0];
                    });
            }
        }

        static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        static void CopyComponents(GameObject from, GameObject to, params System.Type[] skip)
        {
            foreach (var src in from.GetComponents<Component>())
            {
                if (src == null || src is Transform || skip.Contains(src.GetType())) continue;
                var dst = to.GetComponent(src.GetType());
                if (dst != null) EditorUtility.CopySerialized(src, dst);
            }
        }

        static GameObject Convert(Scene scene, string rootName, string prefabPath)
        {
            var go = Find(scene, rootName);
            if (go == null) return null;
            if (PrefabUtility.IsPartOfPrefabInstance(go)) return go;
            var settings = new ConvertToPrefabInstanceSettings
            {
                componentsNotMatchedBecomesOverride = true,
                gameObjectsNotMatchedBecomesOverride = true,
                recordPropertyOverridesOfMatches = true,
                changeRootNameToAssetName = false,
                logInfo = false,
            };
            PrefabUtility.ConvertToPrefabInstance(go, Load(prefabPath), settings, InteractionMode.AutomatedAction);
            return Find(scene, rootName);
        }

        static void ReplaceRigs(Scene scene, string sceneName)
        {
            if (Find(scene, "Player Rigs") != null) return;
            var old = new[] { "Local Rig Spawner", "PC Rig", "VR Rig" }.Select(n => Find(scene, n)).Where(g => g != null).ToList();
            if (old.Count == 0) return;
            foreach (var g in old) Object.DestroyImmediate(g);
            var rigs = Place(PlayerRigsPath);
            SceneManager.MoveGameObjectToScene(rigs, scene);
        }

        static void FixNetworkObjectHashes(Scene scene)
        {
            // シーン内 NetworkObject の GlobalObjectIdHash はシーン保存後でないと決まらないので、保存してから更新する
            EditorSceneManager.SaveScene(scene);
            var onValidate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var root in scene.GetRootGameObjects())
                foreach (var no in root.GetComponentsInChildren<NetworkObject>(true))
                {
                    onValidate?.Invoke(no, null);
                    EditorUtility.SetDirty(no);
                }
        }

        static readonly HashSet<string> k_IgnoredOverrides = new()
        {
            "m_Name", "m_IsActive", "GlobalObjectIdHash", "m_RootOrder",
            "m_LocalPosition.x", "m_LocalPosition.y", "m_LocalPosition.z",
            "m_LocalRotation.w", "m_LocalRotation.x", "m_LocalRotation.y", "m_LocalRotation.z",
            "m_LocalEulerAnglesHint.x", "m_LocalEulerAnglesHint.y", "m_LocalEulerAnglesHint.z",
        };

        static void LogOverrides(string sceneName, GameObject root)
        {
            var mods = PrefabUtility.GetPropertyModifications(root) ?? new PropertyModification[0];
            var names = mods.Where(m => !k_IgnoredOverrides.Contains(m.propertyPath))
                .Select(m => (m.target != null ? m.target.GetType().Name + "." : "") + m.propertyPath.Split('.')[0])
                .Distinct().ToList();
            var added = PrefabUtility.GetAddedComponents(root).Count;
            var removed = PrefabUtility.GetRemovedComponents(root).Count;
            Debug.Log($"[SharedPrefabs] {sceneName} / {root.name}: overrides [{string.Join(", ", names)}]" +
                      (added + removed > 0 ? $" added={added} removed={removed}" : ""));
        }
    }
}
