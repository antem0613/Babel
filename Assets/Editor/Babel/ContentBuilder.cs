using System;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static Babel.EditorTools.BuilderUtil;

namespace Babel.EditorTools
{
    /// <summary>
    /// 仮素材（プリミティブで作った道・マテリアル・データ・PC リグ・エモートの Animator）を生成する。
    /// 何度実行しても同じ結果になり、既存アセットの GUID は保たれる（参照が切れない）。
    /// 見た目を作り込むときは、生成された Prefab を手で編集するか、ここを書き換える。
    /// </summary>
    public static partial class ContentBuilder
    {
        public const string CatalogPath = DataDir + "/ItemCatalog.asset";
        public const string OpaqueMaterialPath = MaterialsDir + "/Opaque.mat";
        public const string TransparentMaterialPath = MaterialsDir + "/Transparent.mat";
        public const string GridMaterialPath = MaterialsDir + "/PlacementGrid.mat";
        public const string EmoteSetPath = DataDir + "/EmoteSet.asset";
        public const string EmoteControllerPath = AnimationDir + "/PCAvatar.controller";
        public const string PCRigPath = PrefabsDir + "/PC Game Rig.prefab";
        public const string PCNetworkPlayerPath = "Assets/Prefabs/PC Network Player.prefab";
        public const string VRNetworkPlayerPath = "Assets/Prefabs/VR Network Player.prefab";
        /// <summary>プロジェクトの VR リグ（StartMenu で使っているもの）。テンプレートの XR Origin バリアントはメニューが別のマネージャーを要求するので使わない。</summary>
        public const string VRRigPath = "Assets/Prefabs/VR Local Player.prefab";
        public const string XRSimulatorPath = "Assets/Samples/XR Interaction Toolkit/3.2.0/XR Interaction Simulator/XR Interaction Simulator.prefab";
        public const string PlayerPrefabsListPath = "Assets/Prefabs/PlayerPrefabs.asset";
        public const string JapaneseFontPath = "Assets/SU3DJPFont/TextMeshProFont/Dynamic/mplus-2c-medium SDF Dynamic.asset";
        const string VexaAnimDir = "Assets/Vefects/Stylized Female Character - Vexa/Animations";

        /// <summary>道の Prefab と定義（テストシーンでラベルを付けるのに使う）。</summary>
        public static readonly List<PathPieceDefinition> BuiltPieces = new();

        static Mats s_M;

        class Mats
        {
            public Material path, pathDark, button, plate, lamp, door, pole, opaque, transparent, ground, checkpoint, goal;
            public Material belt, crumble, rope, spring, wind, rail;
            public readonly Dictionary<ColorId, Material> solid = new();
            public readonly Dictionary<ColorId, Material> ghost = new();
            public readonly Dictionary<ColorId, Material> locked = new();
        }

        /// <summary>道・追加オブジェクト・カタログだけを作り直す（ロビーや PC リグには触らない）。</summary>
        [MenuItem("Babel/Setup/Build Pieces", priority = 101)]
        public static void BuildPiecesMenu()
        {
            EnsureFolder(Root);
            BuildMaterials();
            var pieces = BuildPieces();
            var destroyer = BuildDestroyer();
            BuildCatalog(pieces, destroyer);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ContentBuilder] {pieces.Count} pieces built");
        }

        [MenuItem("Babel/Setup/Build Content", priority = 100)]
        public static void BuildContentMenu()
        {
            BuildContent();
            AssetDatabase.SaveAssets();
            Debug.Log("[ContentBuilder] content built");
        }

        public static void BuildContent()
        {
            EnsureFolder(Root);
            BuildMaterials();
            var pieces = BuildPieces();
            var destroyer = BuildDestroyer();
            BuildCatalog(pieces, destroyer);
            var emoteSet = BuildEmotes();
            PatchPCNetworkPlayer(emoteSet);
            PatchLobbyPrefabs();
            BuildPCRig();
            SharedPrefabs.EnsureAll();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------
        // Materials / settings
        // ------------------------------------------------------------------

        static void BuildMaterials()
        {
            s_M = new Mats
            {
                path = Material("Path", new Color(0.82f, 0.76f, 0.64f)),
                pathDark = Material("PathDark", new Color(0.55f, 0.5f, 0.42f)),
                button = Material("Button", new Color(0.95f, 0.45f, 0.2f)),
                plate = Material("Plate", new Color(0.35f, 0.35f, 0.4f)),
                lamp = Material("Lamp", new Color(0.3f, 0.3f, 0.3f), smoothness: 0.8f),
                door = Material("Door", new Color(0.45f, 0.42f, 0.5f)),
                pole = Material("Pole", new Color(0.25f, 0.25f, 0.28f)),
                opaque = Material("Opaque", Color.white),
                transparent = Material("Transparent", new Color(1f, 1f, 1f, 0.4f), transparent: true),
                ground = Material("Ground", new Color(0.36f, 0.42f, 0.36f)),
                checkpoint = Material("Checkpoint", new Color(1f, 0.85f, 0.2f)),
                goal = Material("Goal", new Color(0.4f, 1f, 0.6f, 0.35f), transparent: true),
                belt = Material("Belt", new Color(0.22f, 0.22f, 0.25f)),
                crumble = Material("Crumble", new Color(0.72f, 0.55f, 0.38f)),
                rope = Material("Rope", new Color(0.55f, 0.4f, 0.22f)),
                spring = Material("Spring", new Color(0.3f, 0.85f, 0.9f)),
                wind = Material("Wind", new Color(0.75f, 0.9f, 1f, 0.25f), transparent: true),
                rail = Material("Rail", new Color(0.6f, 0.62f, 0.66f), smoothness: 0.6f),
            };
            foreach (ColorId c in Enum.GetValues(typeof(ColorId)))
            {
                s_M.solid[c] = Material($"Color_{c}", c.ToColor());
                var g = c.ToColor();
                g.a = 0.25f;
                s_M.ghost[c] = Material($"Color_{c}_Ghost", g, transparent: true);
                var faint = c.ToColor();
                faint.a = 0.08f;
                s_M.locked[c] = Material($"Color_{c}_Locked", faint, transparent: true);
            }
        }

        public static Material GroundMaterial => s_M != null ? s_M.ground : Material("Ground", new Color(0.36f, 0.42f, 0.36f));
        public static Material PathMaterial => s_M != null ? s_M.path : Material("Path", new Color(0.82f, 0.76f, 0.64f));
        public static Material CheckpointMaterial => s_M != null ? s_M.checkpoint : Material("Checkpoint", new Color(1f, 0.85f, 0.2f));
        public static Material GoalMaterial => s_M != null ? s_M.goal : Material("Goal", new Color(0.4f, 1f, 0.6f, 0.35f), transparent: true);

        /// <summary>GameManager に持たせる見た目の設定（素材の参照）。色はクラスの既定値。</summary>
        public static VisualSettings CreateVisualSettings() => new VisualSettings
        {
            transparent = AssetDatabase.LoadAssetAtPath<Material>(TransparentMaterialPath),
            opaque = AssetDatabase.LoadAssetAtPath<Material>(OpaqueMaterialPath),
            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(JapaneseFontPath),
            grid = AssetDatabase.LoadAssetAtPath<Material>(GridMaterialPath),
        };

        // ------------------------------------------------------------------
        // Path pieces
        // ------------------------------------------------------------------

        delegate void PieceBody(Transform root);

        static List<PathPieceDefinition> BuildPieces()
        {
            BuiltPieces.Clear();
            var white = new Color(0.95f, 0.92f, 0.85f);
            var d2 = new Color(0.55f, 0.8f, 1f);
            var d3 = new Color(1f, 0.6f, 0.3f);
            var d5 = new Color(0.75f, 0.45f, 1f);

            // ---- 難易度 1: 地形だけ ----
            Piece(1, "Straight", "真っすぐな道", 1, white, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 4), r =>
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 4), s_M.path));

            Piece(2, "LongStraight", "長い道", 1, white, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 6), r =>
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 6), s_M.path));

            Piece(3, "Stairs", "階段", 1, white, new Vector3(0, 1f, 0), new Vector3(2, 2f, 4), r =>
            {
                // 段差 0.25 m（CharacterController の stepOffset 0.3 で歩いて登れる）
                for (int i = 0; i < 8; i++)
                {
                    float h = (i + 1) * 0.25f;
                    Box(r, $"Step{i}", new Vector3(0, h / 2f, -2f + i * 0.5f + 0.25f), new Vector3(2, h, 0.5f), i % 2 == 0 ? s_M.path : s_M.pathDark);
                }
            }, climbable: true);

            Piece(4, "Platform", "広場", 1, white, new Vector3(0, 0.25f, 0), new Vector3(3, 0.5f, 3), r =>
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(3, 0.5f, 3), s_M.path));

            Piece(5, "Ramp", "坂", 1, white, new Vector3(0, 1f, 0), new Vector3(2, 2f, 4.3f), r =>
            {
                float angle = Mathf.Atan2(1.5f, 4f) * Mathf.Rad2Deg;
                var slab = Box(r, "Slope", new Vector3(0, 0.9f, 0), new Vector3(2, 0.3f, 4.3f), s_M.path);
                slab.transform.localRotation = Quaternion.Euler(-angle, 0, 0);
            }, climbable: true);

            Piece(6, "Corner", "曲がり角", 1, white, new Vector3(1, 0.25f, 0), new Vector3(4, 0.5f, 4), r =>
            {
                Box(r, "SlabA", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 4), s_M.path);
                Box(r, "SlabB", new Vector3(2, 0.25f, 1), new Vector3(2, 0.5f, 2), s_M.path);
            });

            // ---- 難易度 2: ジャンプ・動く床 ----
            Piece(7, "GapJump", "隙間", 2, d2, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 4.5f), r =>
            {
                Box(r, "SlabA", new Vector3(0, 0.25f, -1.5f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                Box(r, "SlabB", new Vector3(0, 0.25f, 1.5f), new Vector3(2, 0.5f, 1.5f), s_M.path);
            }, style: PieceStyle.Athletic);

            // 入口と出口の床の間は 6.5m（走ってジャンプでも届かない）
            Piece(8, "MovingFloor", "動く床", 2, d2, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 8.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -3.75f), new Vector3(2, 0.5f, 1), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 3.75f), new Vector3(2, 0.5f, 1), s_M.path);
                var mover = Empty(r, "Mover", new Vector3(0, 0, -2.35f));
                Box(mover.transform, "Floor", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 1.8f), s_M.pathDark);
                var mp = mover.AddComponent<MovingPlatform>();
                mp.mode = MovingPlatform.Mode.PingPong;
                mp.travel = new Vector3(0, 0, 4.7f);
                mp.period = 6f;
            }, style: PieceStyle.Athletic);

            Piece(9, "Pillars", "足場", 2, d2, new Vector3(0, 1f, 0), new Vector3(1, 2f, 5), r =>
            {
                Box(r, "P1", new Vector3(0, 0.5f, -2), new Vector3(1, 1f, 1), s_M.path);
                Box(r, "P2", new Vector3(0, 0.75f, 0), new Vector3(1, 1.5f, 1), s_M.path);
                Box(r, "P3", new Vector3(0, 1f, 2), new Vector3(1, 2f, 1), s_M.path);
            }, climbable: true, style: PieceStyle.Athletic);

            // ---- 難易度 3: PC だけで解けるパズル ----
            Piece(10, "ButtonDoor", "ボタン扉", 3, d3, new Vector3(0, 1.75f, 0), new Vector3(2.4f, 3.5f, 5), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 5), s_M.path);
                var button = AddButton(r, new Vector3(-0.7f, 0.5f, -1.8f), SwitchMode.Timed, 6f, "押す");
                AddDoor(r, new Vector3(0, 0.5f, 1f), button, s_M.door);
                Tune(r, button, "duration", 4.5f, 7f, 0.5f, harderWhenHigh: false);
            }, style: PieceStyle.Puzzle);

            // 橋の長さは 6.5m（走ってジャンプでも届かない）
            Piece(11, "TimedBridge", "時限式の橋", 3, d3, new Vector3(0, 0.75f, 0), new Vector3(2, 1.5f, 9.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -4f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 4f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                var button = AddButton(r, new Vector3(0.7f, 0.5f, -4.35f), SwitchMode.Timed, 5f, "押す");
                Tune(r, button, "duration", 3.5f, 6f, 0.5f, harderWhenHigh: false);
                AddBridge(r, new Vector3(0, 0.35f, 0), new Vector3(2, 0.3f, 6.5f), button, s_M.pathDark, s_M.ghost[ColorId.Yellow]);
            }, style: PieceStyle.Puzzle);

            Piece(12, "Elevator", "エレベーター", 3, d3, new Vector3(0, 2.5f, 1), new Vector3(2, 5f, 4), r =>
            {
                Box(r, "Base", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 2), s_M.pathDark);
                Box(r, "Landing", new Vector3(0, 4.45f, 2), new Vector3(2, 0.5f, 2), s_M.path);
                var lift = Empty(r, "Lift", new Vector3(0, 0.6f, 0));
                Box(lift.transform, "LiftFloor", Vector3.zero, new Vector3(1.6f, 0.2f, 1.6f), s_M.plate);
                var plate = lift.AddComponent<PressurePlate>();
                plate.detectCenter = new Vector3(0, 0.6f, 0);
                plate.detectSize = new Vector3(1.4f, 1f, 1.4f);
                var mp = lift.AddComponent<MovingPlatform>();
                mp.mode = MovingPlatform.Mode.HoldToEnd;
                mp.travel = new Vector3(0, 4f, 0);
                mp.speed = 1.5f;
                mp.signal.source = plate;
            }, climbable: true, style: PieceStyle.Puzzle);

            // ---- 難易度 4: VR の色ボタン 1 色 ----
            Piece(13, "RedBridge", "色の橋", 4, ColorId.Red.ToColor(), new Vector3(0, 0.75f, 0), new Vector3(2, 1.5f, 9.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -4f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 4f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                var rx = AddColorPole(r, new Vector3(-0.8f, 0.5f, -4.45f), ColorId.Red, SwitchMode.Hold, 0f);
                AddBridge(r, new Vector3(0, 0.35f, 0), new Vector3(2, 0.3f, 6.5f), rx, s_M.solid[ColorId.Red], s_M.ghost[ColorId.Red]);
            }, requiresVR: true, style: PieceStyle.Puzzle);

            Piece(14, "BlueDoor", "色の扉", 4, ColorId.Blue.ToColor(), new Vector3(0, 1.75f, 0), new Vector3(2.4f, 3.5f, 5), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 5), s_M.path);
                var rx = AddColorPole(r, new Vector3(-0.8f, 0.5f, -2.2f), ColorId.Blue, SwitchMode.Toggle, 0f);
                AddDoor(r, new Vector3(0, 0.5f, 1f), rx, s_M.solid[ColorId.Blue]);
            }, requiresVR: true, style: PieceStyle.Puzzle);

            // 出口は入口より 2m 高い（ジャンプ 1 回では届かない）。0.4m ずつの段を 4 つ
            Piece(15, "GreenSteps", "色の段", 4, ColorId.Green.ToColor(), new Vector3(0, 1.25f, 0.75f), new Vector3(2, 2.5f, 6.5f), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -1.75f), new Vector3(2, 0.5f, 1.5f), s_M.path);
                Box(r, "End", new Vector3(0, 1.25f, 3.5f), new Vector3(2, 2.5f, 1f), s_M.path);
                var rx = AddColorPole(r, new Vector3(-0.8f, 0.5f, -2.2f), ColorId.Green, SwitchMode.Timed, 6f);
                Tune(r, rx, "duration", 4f, 7f, 0.5f, harderWhenHigh: false);
                var steps = new List<GameObject>();
                var ghosts = new List<GameObject>();
                for (int i = 0; i < 4; i++)
                {
                    var pos = new Vector3(0, 0.5f + 0.4f * (i + 1) - 0.125f, -0.5f + i * 1f);
                    steps.Add(Box(r, $"Step{i}", pos, new Vector3(2, 0.25f, 1f), s_M.solid[ColorId.Green]));
                    ghosts.Add(Box(r, $"StepGhost{i}", pos, new Vector3(2, 0.25f, 1f), s_M.ghost[ColorId.Green], collider: false));
                }
                var act = r.gameObject.AddComponent<SignalActivator>();
                act.signal.source = rx;
                act.targets = steps.ToArray();
                act.offVisuals = ghosts.ToArray();
            }, requiresVR: true, climbable: true, style: PieceStyle.Puzzle);

            // ---- 難易度 5: 複数色・PC と VR の連携 ----
            // 色の床は 7 枚（7m。走ってジャンプでも届かない）
            Piece(16, "Alternating", "交互に変わる色", 5, d5, new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 9), r =>
            {
                Box(r, "Start", new Vector3(0, 0.25f, -4f), new Vector3(2, 0.5f, 1f), s_M.path);
                Box(r, "End", new Vector3(0, 0.25f, 4f), new Vector3(2, 0.5f, 1f), s_M.path);
                var yellow = AddColorPole(r, new Vector3(-0.8f, 0.5f, -4.2f), ColorId.Yellow, SwitchMode.Hold, 0f);
                var green = AddColorPole(r, new Vector3(0.8f, 0.5f, -4.2f), ColorId.Green, SwitchMode.Hold, 0f);
                for (int i = 0; i < 7; i++)
                {
                    var color = i % 2 == 0 ? ColorId.Yellow : ColorId.Green;
                    var rx = color == ColorId.Yellow ? yellow : green;
                    var block = Box(r, $"Block{i}", new Vector3(0, 0.3f, -3f + i), new Vector3(2, 0.4f, 1f), s_M.solid[color]);
                    var ghost = Box(r, $"BlockGhost{i}", new Vector3(0, 0.3f, -3f + i), new Vector3(2, 0.4f, 1f), s_M.ghost[color], collider: false);
                    var holder = Empty(r, $"Switch{i}", Vector3.zero);
                    var act = holder.AddComponent<SignalActivator>();
                    act.signal.source = rx;
                    act.targets = new[] { block };
                    act.offVisuals = new[] { ghost };
                }
            }, requiresVR: true, style: PieceStyle.Both);

            Piece(17, "ComboDoor", "一緒に開ける扉", 5, d5, new Vector3(0, 1.75f, 0), new Vector3(2.4f, 3.5f, 5), r =>
            {
                Box(r, "Slab", new Vector3(0, 0.25f, 0), new Vector3(2, 0.5f, 5), s_M.path);
                var button = AddButton(r, new Vector3(0.7f, 0.5f, -1.8f), SwitchMode.Timed, 6f, "押す");
                Tune(r, button, "duration", 4f, 7f, 0.5f, harderWhenHigh: false);
                var red = AddColorPole(r, new Vector3(-0.8f, 0.5f, -2.2f), ColorId.Red, SwitchMode.Hold, 0f);
                var gate = r.gameObject.AddComponent<LogicGate>();
                gate.operation = LogicGate.Operation.And;
                gate.inputs = new MonoBehaviour[] { button, red };
                AddDoor(r, new Vector3(0, 0.5f, 1f), gate, s_M.door);
            }, requiresVR: true, style: PieceStyle.Both);

            BuildNewPieces();
            return BuiltPieces;
        }

        static void Piece(int id, string assetName, string displayName, int difficulty, Color capsule, Vector3 boundsCenter, Vector3 boundsSize, PieceBody body,
            bool requiresVR = false, bool climbable = false, PieceStyle style = PieceStyle.Terrain, float weight = 1f)
        {
            var def = LoadOrCreate<PathPieceDefinition>($"{ItemsDir}/{id:00}_{assetName}.asset", out bool created);
            SavePiece(def, created, id, assetName, displayName, difficulty, capsule, boundsCenter, boundsSize, body, requiresVR, climbable, style, weight);
        }

        static void SavePiece(PathPieceDefinition def, bool created, int id, string assetName, string displayName, int difficulty, Color capsule,
            Vector3 boundsCenter, Vector3 boundsSize, PieceBody body, bool requiresVR, bool climbable, PieceStyle style, float weight)
        {
            EnsureFolder(PiecesDir);
            var root = new GameObject(assetName);
            try
            {
                body(root.transform);
                AddZiplineSockets(root.transform, id);
                ShowColorGhostsToPCOnly(root.transform);
                AddColorShuffle(root);
                // パズル部品があればホストを付ける（配置時に uid が入る）
                if (root.GetComponentInChildren<PuzzleElement>(true) != null && root.GetComponent<PuzzleHost>() == null)
                    root.AddComponent<PuzzleHost>();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PiecesDir}/{assetName}.prefab");

                // 形に結びつく値は毎回そろえる
                def.id = id;
                def.prefab = prefab;
                def.requiresVR = requiresVR;
                def.boundsCenter = boundsCenter;
                def.boundsSize = boundsSize;
                def.climbable = climbable;
                def.style = style;
                // パターン番号で中身が変わる部品（色の入れ替え・にせものの配置など）があれば、補充のときに番号を決める
                def.randomizeVariant = System.Array.Exists(root.GetComponentsInChildren<MonoBehaviour>(true), m => m is IVariantReceiver);
                // 調整値は最初に作ったときだけ（以降はインスペクターで変えた値を残す）
                if (created)
                {
                    def.displayName = displayName;
                    def.difficulty = difficulty;
                    def.capsuleColor = capsule;
                    def.weight = weight;
                }
                EditorUtility.SetDirty(def);
                BuiltPieces.Add(def);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        /// <summary>
        /// 道ごとのジップラインのソケット（ゲートを立てられる場所、ローカル）。道の端や上の足場に置く。
        /// </summary>
        static readonly Dictionary<int, Vector3[]> k_ZiplineSockets = new()
        {
            [1] = new[] { new Vector3(0, 0.5f, -1.5f), new Vector3(0, 0.5f, 1.5f) },
            [2] = new[] { new Vector3(0, 0.5f, -2.5f), new Vector3(0, 0.5f, 2.5f) },
            [3] = new[] { new Vector3(0, 0.25f, -1.75f), new Vector3(0, 2f, 1.75f) },
            [4] = new[] { new Vector3(0, 0.5f, 0) },
            [6] = new[] { new Vector3(0, 0.5f, -1.5f), new Vector3(2.5f, 0.5f, 1f) },
            [12] = new[] { new Vector3(0, 4.7f, 2f) },
            [18] = new[] { new Vector3(0, 0.5f, 0) },
            [22] = new[] { new Vector3(0, 1.5f, -1f), new Vector3(0, 3f, 1f) },
            [25] = new[] { new Vector3(0, 0.5f, -3.5f), new Vector3(0, 0.5f, 3.5f) },
            [29] = new[] { new Vector3(0, 3.6f, 3.25f) },
            [31] = new[] { new Vector3(0, 2.3f, 3.75f) },
            [32] = new[] { new Vector3(0, 3.3f, 1.75f) },
            [34] = new[] { new Vector3(0, 3f, 3.5f) },
            [43] = new[] { new Vector3(0, 3.3f, 1.35f) },
            [45] = new[] { new Vector3(0, 0.5f, -3f), new Vector3(0, 0.5f, 3f) },
            [46] = new[] { new Vector3(0, 0.5f, -3.5f), new Vector3(0, 0.5f, 3.5f) },
            [47] = new[] { new Vector3(0, 0.5f, -4.5f), new Vector3(0, 0.5f, 4.5f) },
            [48] = new[] { new Vector3(0, 0.5f, -1f) },
            [54] = new[] { new Vector3(0, 0.5f, -4f), new Vector3(0, 0.5f, 4f) },
            [56] = new[] { new Vector3(0, 0.5f, -4.2f), new Vector3(0, 0.5f, 4.2f) },
        };

        /// <summary>色付きで半透明の見た目（色ボタンで出る床の「まだ出ていない」姿など）か。</summary>
        public static bool IsColorGhost(Material m) =>
            m != null && m.name.StartsWith("Color_") && (m.name.EndsWith("_Ghost") || m.name.EndsWith("_Locked"));

        /// <summary>色付きで半透明の見た目は PC の画面にだけ出す（VR には見せない）。</summary>
        static void ShowColorGhostsToPCOnly(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!IsColorGhost(r.sharedMaterial) || r.GetComponent<RoleVisibility>() != null) continue;
                r.gameObject.AddComponent<RoleVisibility>().visibleTo = PlayerRole.PC;
            }
        }

        /// <summary>
        /// 手作りの道の調整値を、パターン番号で min〜max（step 刻み）に変える項目を足す。
        /// harderWhenHigh は値が大きいほど難しいか。axis は Vector3 の成分（float なら -1）。
        /// </summary>
        static void Tune(Transform root, Component target, string field, float min, float max, float step, bool harderWhenHigh = true, int axis = -1)
        {
            var tuning = root.GetComponent<VariantTuning>() ?? root.gameObject.AddComponent<VariantTuning>();
            var list = new List<VariantTuning.Entry>(tuning.entries)
            {
                new VariantTuning.Entry { target = target, field = field, axis = axis, min = min, max = max, step = step, harderWhenHigh = harderWhenHigh },
            };
            tuning.entries = list.ToArray();
        }

        /// <summary>色ボタンに反応する道には、置くたびに色の組み合わせを入れ替える ColorShuffle を付ける。</summary>
        static void AddColorShuffle(GameObject root)
        {
            if (root.GetComponentInChildren<ColorReceiver>(true) == null) return;
            var shuffle = root.GetComponent<ColorShuffle>() ?? root.AddComponent<ColorShuffle>();
            for (int i = 0; i < ColorIdExtensions.Count; i++)
            {
                var c = (ColorId)i;
                shuffle.solid[i] = s_M.solid[c];
                shuffle.ghost[i] = s_M.ghost[c];
                shuffle.locked[i] = s_M.locked[c];
            }
        }

        static void AddZiplineSockets(Transform root, int id)
        {
            if (!k_ZiplineSockets.TryGetValue(id, out var sockets)) return;
            for (int i = 0; i < sockets.Length; i++)
                Empty(root, $"ZiplineSocket{i}", sockets[i]).AddComponent<ZiplineSocket>();
        }

        static PCButton AddButton(Transform r, Vector3 basePos, SwitchMode mode, float duration, string prompt)
        {
            Box(r, "ButtonPedestal", basePos + new Vector3(0, 0.45f, 0), new Vector3(0.35f, 0.9f, 0.35f), s_M.pole);
            var cap = Box(r, "Button", basePos + new Vector3(0, 0.95f, 0), new Vector3(0.28f, 0.1f, 0.28f), s_M.button);
            var b = cap.AddComponent<PCButton>();
            b.mode = mode;
            b.duration = duration;
            b.prompt = prompt;
            AddLamp(r, basePos + new Vector3(0, 1.1f, 0), b);
            return b;
        }

        static ColorReceiver AddColorPole(Transform r, Vector3 basePos, ColorId color, SwitchMode mode, float duration)
        {
            // どの色を押せばいいか PC から見える標識（PC はボイスチャットで VR に伝える）
            Cylinder(r, $"{color}Pole", basePos + new Vector3(0, 0.6f, 0), 0.12f, 1.2f, s_M.pole, collider: false);
            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = $"{color}Signal";
            head.transform.SetParent(r, false);
            head.transform.localPosition = basePos + new Vector3(0, 1.35f, 0);
            head.transform.localScale = Vector3.one * 0.35f;
            UnityEngine.Object.DestroyImmediate(head.GetComponent<Collider>());
            head.GetComponent<Renderer>().sharedMaterial = s_M.solid[color];
            var rx = head.AddComponent<ColorReceiver>();
            rx.color = color;
            rx.mode = mode;
            rx.duration = duration > 0 ? duration : 5f;
            var lamp = Box(r, $"{color}Lamp", basePos + new Vector3(0, 1.6f, 0), new Vector3(0.18f, 0.08f, 0.18f), s_M.lamp, collider: false);
            var sl = lamp.AddComponent<SignalLamp>();
            sl.lampRenderer = lamp.GetComponent<Renderer>();
            sl.signal.source = rx;
            sl.onColor = color.ToColor();
            return rx;
        }

        static void AddLamp(Transform r, Vector3 pos, MonoBehaviour source)
        {
            var lamp = Box(r, "Lamp", pos, new Vector3(0.15f, 0.08f, 0.15f), s_M.lamp, collider: false);
            var sl = lamp.AddComponent<SignalLamp>();
            sl.lampRenderer = lamp.GetComponent<Renderer>();
            sl.signal.source = source;
        }

        static void AddDoor(Transform r, Vector3 basePos, MonoBehaviour source, Material mat)
        {
            var door = Empty(r, "Door", basePos);
            Box(door.transform, "Panel", new Vector3(0, 1.4f, 0), new Vector3(2.4f, 2.8f, 0.3f), mat);
            var sd = door.AddComponent<SlidingDoor>();
            sd.openOffset = new Vector3(0, -2.75f, 0); // 床の下に沈む
            sd.speed = 4f;
            sd.signal.source = source;
            // 上に乗れないよう、下がった扉の天面は床の下に隠れる
        }

        static void AddBridge(Transform r, Vector3 pos, Vector3 size, MonoBehaviour source, Material solid, Material ghost)
        {
            var bridge = Box(r, "Bridge", pos, size, solid);
            var ghostGo = Box(r, "BridgeGhost", pos, size, ghost, collider: false);
            var act = r.gameObject.AddComponent<SignalActivator>();
            act.signal.source = source;
            act.targets = new[] { bridge };
            act.offVisuals = new[] { ghostGo };
        }

        static DestroyerDefinition BuildDestroyer()
        {
            var d = LoadOrCreate<DestroyerDefinition>($"{ItemsDir}/100_Destroyer.asset", out bool created);
            d.id = 100;
            if (created)
            {
                d.displayName = "破壊ハンマー";
                d.capsuleColor = new Color(0.6f, 0.05f, 0.05f);
                d.weight = 1f;
                d.maxRange = 30f;
            }
            EditorUtility.SetDirty(d);
            return d;
        }

        static void BuildCatalog(List<PathPieceDefinition> pieces, DestroyerDefinition destroyer)
        {
            var catalog = LoadOrCreate<ItemCatalog>(CatalogPath);
            catalog.items = pieces.Cast<ItemDefinition>().Append(destroyer).ToList();
            EditorUtility.SetDirty(catalog);
        }

        // ------------------------------------------------------------------
        // Emotes
        // ------------------------------------------------------------------

        static readonly (string clip, string label)[] k_Emotes =
        {
            ("Appearance", "ポーズ"),
            ("SnappySpell", "指パッチン"),
            ("Healing", "いのる"),
            ("MagicWand", "まほう"),
        };

        static AnimationClip LoadClip(string name)
        {
            var path = $"{VexaAnimDir}/{name}_Vexa.fbx";
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        /// <summary>
        /// エモートのコントローラーと一覧を、無ければ作る。あるものは作り直さない（エモートの追加・変更は EmoteSet を編集する）。
        /// エモートのステートは <see cref="EmoteAnimatorSync"/> が EmoteSet に合わせる。
        /// </summary>
        static EmoteSet BuildEmotes()
        {
            EnsureFolder(AnimationDir);

            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(EmoteControllerPath);
            if (controller == null)
                controller = AnimatorController.CreateAnimatorControllerAtPath(EmoteControllerPath);
            var sm = controller.layers[0].stateMachine;
            if (!sm.states.Any(s => s.state.name == "Idle"))
            {
                var idleState = sm.AddState("Idle", new Vector3(300, 0, 0));
                idleState.motion = LoadClip("IdleChill") ?? LoadClip("Idle");
                sm.defaultState = idleState;
                EditorUtility.SetDirty(controller);
            }

            var set = LoadOrCreate<EmoteSet>(EmoteSetPath);
            if (set.animatorController == null) set.animatorController = controller;
            if (string.IsNullOrEmpty(set.idleState)) set.idleState = "Idle";
            if (set.Count == 0)
            {
                set.entries = new List<EmoteSet.Entry>();
                foreach (var (clipName, label) in k_Emotes)
                {
                    var clip = LoadClip(clipName);
                    if (clip == null) Debug.LogWarning($"[ContentBuilder] emote clip not found: {clipName}");
                    set.entries.Add(new EmoteSet.Entry { displayName = label, clip = clip });
                }
            }
            EditorUtility.SetDirty(set);
            EmoteAnimatorSync.Sync(set);
            return set;
        }

        /// <summary>PC Network Player にエモートを付け、アバターの Animator を差し替える。</summary>
        static void PatchPCNetworkPlayer(EmoteSet set)
        {
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(EmoteControllerPath);
            var root = PrefabUtility.LoadPrefabContents(PCNetworkPlayerPath);
            try
            {
                var animator = root.GetComponentInChildren<Animator>(true);
                if (animator != null) animator.runtimeAnimatorController = controller;
                else Debug.LogWarning("[ContentBuilder] PC Network Player に Animator がありません");

                if (!root.TryGetComponent<PCEmoteController>(out var emote)) emote = root.AddComponent<PCEmoteController>();
                SetPrivate(emote, "m_EmoteSet", set);
                SetPrivate(emote, "m_Animator", animator);

                // ピン（値はプレハブで調整するので、付いていないときだけ付ける）
                if (!root.TryGetComponent<PCPingController>(out _))
                {
                    var ping = root.AddComponent<PCPingController>();
                    SetPrivate(ping, "m_Material", AssetDatabase.LoadAssetAtPath<Material>(TransparentMaterialPath));
                }
                PrefabUtility.SaveAsPrefabAsset(root, PCNetworkPlayerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        public const string NetworkManagerPrefabPath = "Assets/Prefabs/Network Manager.prefab";
        public const string LobbyUIPrefabPath = "Assets/Prefabs/Lobby UI.prefab";
        public const string InputFieldPrefabPath = "Assets/VRMPAssets/Prefabs/UIPrefabs/XRI_InputField.prefab";

        /// <summary>
        /// ロビーまわりの Prefab に部品を付ける（何度実行しても同じ）。
        /// Network Manager: 待機画面へ戻るときの複製を捨てるガード
        /// Lobby UI: 起動のしかたを選ぶ画面（LaunchModeScreen）、一覧画面の名前欄、「LAN で作る」ボタン
        /// </summary>
        [MenuItem("Babel/Setup/Patch Lobby Prefabs", priority = 110)]
        public static void PatchLobbyPrefabs()
        {
            var nm = PrefabUtility.LoadPrefabContents(NetworkManagerPrefabPath);
            try
            {
                if (!nm.TryGetComponent<PersistentManagerGuard>(out _))
                {
                    nm.AddComponent<PersistentManagerGuard>();
                    PrefabUtility.SaveAsPrefabAsset(nm, NetworkManagerPrefabPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(nm); }

            var lobby = PrefabUtility.LoadPrefabContents(LobbyUIPrefabPath);
            try
            {
                // 以前の起動画面（StartScreen）は消した。外れたスクリプトを取り除く
                foreach (var t in lobby.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);

                if (!lobby.TryGetComponent<LaunchModeScreen>(out var launch)) launch = lobby.AddComponent<LaunchModeScreen>();
                SetPrivate(launch, "m_Font", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(JapaneseFontPath));

                foreach (var list in lobby.GetComponentsInChildren<LobbyList>(true)) PatchLobbyList(list);
                PrefabUtility.SaveAsPrefabAsset(lobby, LobbyUIPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(lobby); }
        }

        /// <summary>一覧画面に名前欄、作成画面に「LAN で作る」ボタンを足す。LAN の IP 入力など古い呼び出しは外す。</summary>
        static void PatchLobbyList(LobbyList list)
        {
            var root = list.transform;

            // 名前欄: 部屋コードの入力欄を複製して一覧画面の右上に置く
            var panel = root.Find("0_ConnectionPanel");
            // 名前に "/" が入っているので Find のパス指定は使えない
            var column = panel != null ? Child(panel, "Lan / Offline") : null;
            var template = column != null ? Child(column, "RoomCodeInput") : null;
            if (panel != null && template != null)
            {
                var nameRow = panel.Find("PlayerNameInput");
                if (nameRow == null)
                {
                    nameRow = UnityEngine.Object.Instantiate(template.gameObject, panel).transform;
                    nameRow.name = "PlayerNameInput";
                    ClearPersistentCalls(nameRow.gameObject);
                }
                var rt = (RectTransform)nameRow;
                rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                // タイトルの右、上の帯の高さに合わせる
                rt.sizeDelta = new Vector2(230f, 46f);
                rt.anchoredPosition = new Vector2(-30f, -10f);
                foreach (var text in nameRow.GetComponentsInChildren<TMP_Text>(true))
                    if (text.name.StartsWith("Hint")) text.text = "名前";
                SetPrivate(list, "m_PlayerNameInput", nameRow.GetComponentInChildren<TMP_InputField>(true));
            }

            // 作成ボタン: 「オンラインで作る」と「LAN で作る」
            var buttons = root.Find("1_CreateRoomPanel/ButtonLayout");
            var online = buttons != null ? buttons.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => CallsMethod(b, nameof(LobbyList.CreateLobby))) : null;
            if (online != null)
            {
                SetLabel(online, "オンラインで作る");
                var lan = buttons.Find("CreateLanRoom Button");
                if (lan == null)
                {
                    lan = UnityEngine.Object.Instantiate(online.gameObject, online.transform.parent).transform;
                    lan.name = "CreateLanRoom Button";
                    ClearPersistentCalls(lan.gameObject);
                    UnityEditor.Events.UnityEventTools.AddPersistentListener(lan.GetComponent<UnityEngine.UI.Button>().onClick, list.CreateLanLobby);
                }
                var ort = (RectTransform)online.transform;
                var lrt = (RectTransform)lan;
                lrt.anchorMin = ort.anchorMin;
                lrt.anchorMax = ort.anchorMax;
                lrt.pivot = ort.pivot;
                lrt.sizeDelta = ort.sizeDelta;
                // 下から「キャンセル」「LAN で作る」「オンラインで作る」の順に積む（何度実行しても同じ位置）
                var cancel = buttons.GetComponentsInChildren<UnityEngine.UI.Button>(true).FirstOrDefault(b => b.name.Contains("Cancel"));
                float step = ort.rect.height + 12f;
                var basePos = cancel != null ? ((RectTransform)cancel.transform).anchoredPosition : ort.anchoredPosition - new Vector2(0f, step * 2f);
                lrt.anchoredPosition = basePos + new Vector2(0f, step + 10f);
                ort.anchoredPosition = lrt.anchoredPosition + new Vector2(0f, step);
                SetLabel(lan.GetComponent<UnityEngine.UI.Button>(), "LAN で作る");
            }

            // LAN の IP 入力・参加ボタン（一覧から入るようにしたので不要）
            RemovePersistentCalls(root.gameObject, "SetIP", "JoinLocalRoom");
        }

        static Transform Child(Transform parent, string name)
        {
            foreach (Transform c in parent) if (c.name == name) return c;
            return null;
        }

        static void SetLabel(UnityEngine.UI.Button button, string label)
        {
            var text = button.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = label;
        }

        static bool CallsMethod(UnityEngine.UI.Button button, string method)
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentMethodName(i) == method) return true;
            return false;
        }

        /// <summary>go と子のコンポーネントにあるインスペクターのイベントの登録を全部消す（複製した部品が元の操作を呼ばないように）。</summary>
        static void ClearPersistentCalls(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                var so = new SerializedObject(c);
                var it = so.GetIterator();
                bool changed = false;
                while (it.Next(true))
                {
                    if (it.isArray && it.propertyPath.EndsWith("m_PersistentCalls.m_Calls") && it.arraySize > 0)
                    {
                        it.ClearArray();
                        changed = true;
                    }
                }
                if (changed) so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>go と子のイベントから、指定した名前のメソッドを呼ぶ登録を消す。</summary>
        static void RemovePersistentCalls(GameObject go, params string[] methods)
        {
            foreach (var c in go.GetComponentsInChildren<Component>(true))
            {
                if (c == null) continue;
                var so = new SerializedObject(c);
                var it = so.GetIterator();
                bool changed = false;
                while (it.Next(true))
                {
                    if (!it.isArray || !it.propertyPath.EndsWith("m_PersistentCalls.m_Calls")) continue;
                    for (int i = it.arraySize - 1; i >= 0; i--)
                    {
                        var name = it.GetArrayElementAtIndex(i).FindPropertyRelative("m_MethodName").stringValue;
                        if (Array.IndexOf(methods, name) < 0) continue;
                        it.DeleteArrayElementAtIndex(i);
                        changed = true;
                    }
                }
                if (changed) so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ------------------------------------------------------------------
        // PC rig
        // ------------------------------------------------------------------

        /// <summary>PC のリグ。既にあれば作らない（プレハブで調整した値を残すため）。</summary>
        static void BuildPCRig()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PCRigPath) != null) return;
            EnsureFolder(PrefabsDir);
            var root = new GameObject("PC Game Rig");
            try
            {
                var cc = root.AddComponent<CharacterController>();
                cc.height = 1.8f;
                cc.radius = 0.35f;
                cc.center = new Vector3(0, 0.9f, 0);
                cc.stepOffset = 0.3f;
                cc.slopeLimit = 50f;
                cc.skinWidth = 0.05f;

                var neck = Empty(root.transform, "Neck", new Vector3(0, 1.6f, 0));
                var camGo = Empty(neck.transform, "Camera", Vector3.zero);
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<Camera>();
                cam.nearClipPlane = 0.05f;
                cam.fieldOfView = 70f;
                var camData = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                camData.allowXRRendering = false; // HMD が繋がっていても PC 画面として描く
                camGo.AddComponent<AudioListener>();

                var pov = root.AddComponent<PCPlayerPOV>();
                pov.neck = neck.transform;
                pov.sensitivity = 0.12f;
                var controller = root.AddComponent<PCPlayerController>();
                SetPrivate(controller, "targetCamera", cam);
                SetPrivate(controller, "playerPOV", pov);
                root.AddComponent<PCInputRouter>();
                root.AddComponent<PCInteractor>();
                root.AddComponent<PCRespawner>();
                root.AddComponent<PCEmoteInput>();
                root.AddComponent<PCEmoteWheel>();
                root.AddComponent<PCHud>();

                PrefabUtility.SaveAsPrefabAsset(root, PCRigPath);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
