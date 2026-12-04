using System.Collections.Generic;
using Babel.Gameplay;
using UnityEditor;
using UnityEngine;
using static Babel.EditorTools.BuilderUtil;

namespace Babel.EditorTools
{
    /// <summary>
    /// 形をパターン番号から計算で作る道（ID 60〜）と、その見た目の対応表（スキン）・PC の能力のアセット。
    /// </summary>
    public static partial class ContentBuilder
    {
        public const string SkinPath = DataDir + "/PieceSkin.asset";
        public const string AbilitiesPath = DataDir + "/PlayerAbilities.asset";

        static void BuildGeneratedPieces()
        {
            var skin = BuildSkin();
            var abilities = BuildAbilities();

            var road = Generated<RoadDefinition>(60, "Road", "みち", 1, k_D1, skin, abilities, PieceStyle.Terrain, canClimb: true, canFlat: true);
            var crumble = Generated<CrumbleRoadDefinition>(61, "CrumbleRoad", "くずれるゆか", 2, k_D3, skin, abilities, PieceStyle.Athletic, canClimb: false, canFlat: true);
            var plank = Generated<RotatingPlankDefinition>(62, "RotatingPlank", "まわるあしば", 2, k_D3, skin, abilities, PieceStyle.Athletic, canClimb: false, canFlat: true);
            var bars = Generated<SpinBarsDefinition>(63, "SpinBars", "まわるバー", 2, k_D3, skin, abilities, PieceStyle.Athletic, canClimb: false, canFlat: true);
            Generated<InvisibleFloorDefinition>(64, "InvisibleFloor", "みえないゆか", 3, k_D4, skin, abilities, PieceStyle.Puzzle, canClimb: false, canFlat: true, requiresVR: true, maxSize: new Vector3(10f, 5f, 12f));
            var bobbing = Generated<BobbingStairsDefinition>(65, "BobbingStairs", "うごくかいだん", 3, k_D3, skin, abilities, PieceStyle.Athletic, canClimb: true, canFlat: false);
            var sensors = Generated<SensorHallGenDefinition>(66, "SensorHall", "センサーのつうろ", 2, k_D3, skin, abilities, PieceStyle.Athletic, canClimb: false, canFlat: true);

            // 組み合わせの道: 上のギミック（VR の案内が要るみえないゆかは除く）と、つなぎのみち
            var combo = Generated<ComboPieceDefinition>(67, "Combo", "くみあわせのみち", 3, k_D5, skin, abilities, PieceStyle.Athletic, canClimb: true, canFlat: true, maxSize: new Vector3(12f, 5f, 14f));
            combo.road = road;
            combo.gimmicks = new GeneratedPieceDefinition[] { crumble, plank, bars, bobbing, sensors };
            EditorUtility.SetDirty(combo);

            RetireOldPieces(road);
        }

        /// <summary>生成の道に置き換えた手作りの道（抽選に出さない。テストと展示のために残す）。</summary>
        public static readonly int[] RetiredPieces = { 1, 2, 3, 5, 6, 18, 19, 20, 27, 28, 29, 39, 54 };
        const string k_OldSuffix = "（旧）";
        const string k_GeneratedSuffix = "（生成）";

        static void RetireOldPieces(PathPieceDefinition road)
        {
            foreach (var def in BuiltPieces)
            {
                if (System.Array.IndexOf(RetiredPieces, def.id) >= 0)
                {
                    def.weight = 0f;
                    if (!def.displayName.EndsWith(k_OldSuffix)) def.displayName += k_OldSuffix;
                }
                else if (def is GeneratedPieceDefinition && def.displayName.EndsWith(k_GeneratedSuffix))
                    def.displayName = def.displayName.Substring(0, def.displayName.Length - k_GeneratedSuffix.Length);
                EditorUtility.SetDirty(def);
            }
            // みちは、外したまっすぐ・曲がり角・階段・坂など 8 種類の分を引き受けるので、出やすくする（調整した値は残す）
            if (Mathf.Approximately(road.weight, 1f)) road.weight = 4f;
            EditorUtility.SetDirty(road);
        }

        static T Generated<T>(int id, string assetName, string displayName, int minDifficulty, Color capsule, PieceSkin skin, PlayerAbilities abilities,
            PieceStyle style, bool canClimb, bool canFlat, bool requiresVR = false, Vector3? maxSize = null) where T : GeneratedPieceDefinition
        {
            var def = LoadOrCreate<T>($"{ItemsDir}/{id:00}_{assetName}.asset", out bool created);
            def.id = id;
            def.prefab = null; // 形は計算で作る
            def.skin = skin;
            def.abilities = abilities;
            def.style = style;
            def.canBeClimbable = canClimb;
            def.canBeFlat = canFlat;
            def.climbable = canClimb && !canFlat;
            def.requiresVR = requiresVR;
            if (created)
            {
                def.displayName = displayName;
                def.difficulty = minDifficulty;
                def.capsuleColor = capsule;
                def.weight = 1f;
                if (maxSize.HasValue) def.maxSize = maxSize.Value;
            }
            EditorUtility.SetDirty(def);
            BuiltPieces.Add(def);
            return def;
        }

        /// <summary>
        /// 見た目の対応表。初期値はこれまでの素材そのまま。足りない役割だけ足し、調整した素材・部品は上書きしない。
        /// </summary>
        static PieceSkin BuildSkin()
        {
            var skin = LoadOrCreate<PieceSkin>(SkinPath, out bool created);
            var defaults = new Dictionary<PartRole, Material>
            {
                [PartRole.Floor] = s_M.path,
                [PartRole.FloorAlt] = s_M.pathDark,
                [PartRole.Step] = s_M.path,
                [PartRole.Crumble] = s_M.crumble,
                [PartRole.Edge] = s_M.rail,
                [PartRole.Pole] = s_M.pole,
                [PartRole.Button] = s_M.button,
                [PartRole.Hazard] = s_M.solid[ColorId.Red],
                [PartRole.Decoration] = s_M.pole,
            };
            foreach (var kv in defaults)
            {
                if (skin.Find(kv.Key) != null) continue;
                skin.entries.Add(new PieceSkin.Entry { role = kv.Key, material = kv.Value });
            }
            if (skin.fallback == null) skin.fallback = s_M.path;
            EditorUtility.SetDirty(skin);
            return skin;
        }

        /// <summary>PC の能力。PC Game Rig の設定（速さ・ジャンプ・重力・段差・しゃがみ）から毎回写す。</summary>
        static PlayerAbilities BuildAbilities()
        {
            var a = LoadOrCreate<PlayerAbilities>(AbilitiesPath);
            var rig = AssetDatabase.LoadAssetAtPath<GameObject>(PCRigPath);
            var pc = rig != null ? rig.GetComponent<PCPlayerController>() : null;
            if (pc != null)
            {
                var so = new SerializedObject(pc);
                float F(string name, float fallback) { var p = so.FindProperty(name); return p != null ? p.floatValue : fallback; }
                a.walkSpeed = F("speed", a.walkSpeed);
                a.runSpeed = F("runSpeed", a.runSpeed);
                a.jumpSpeed = F("jumpSpeed", a.jumpSpeed);
                a.gravity = F("gravity", a.gravity);
                float ratio = F("crouchHeightRatio", 0.5f);
                var cc = rig.GetComponent<CharacterController>();
                if (cc != null)
                {
                    a.stepOffset = cc.stepOffset;
                    a.standHeight = cc.height;
                    a.crouchHeight = cc.height * ratio;
                }
            }
            EditorUtility.SetDirty(a);
            return a;
        }

        /// <summary>形の特徴ごとに 1 つずつ、見本にするパターン番号を選ぶ（T06 の展示用）。</summary>
        public static List<(int variant, string tag)> SampleVariants(GeneratedPieceDefinition def, string[] tags, int perTag = 1)
        {
            var result = new List<(int, string)>();
            var count = new Dictionary<string, int>();
            for (int v = 1; v < 4000 && result.Count < tags.Length * perTag; v++)
            {
                var layout = def.GetLayout(v);
                if (!layout.valid) continue;
                foreach (var tag in tags)
                {
                    if (!layout.tags.Contains(tag)) continue;
                    count.TryGetValue(tag, out int c);
                    if (c >= perTag) continue;
                    count[tag] = c + 1;
                    result.Add((v, tag));
                    break;
                }
            }
            return result;
        }
    }
}
