using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 形をパターン番号から計算で作る道の基底。プレハブは使わず、<see cref="Build"/> で形のデータを作り、
    /// <see cref="PieceAssembler"/> で組み立てる。外形・難易度・登れるかは形のデータから求める。
    /// 見た目は <see cref="skin"/>（役割ごとの素材・差し替え部品）で決まり、形と遊び方には影響しない。
    /// </summary>
    public abstract class GeneratedPieceDefinition : PathPieceDefinition
    {
        /// <summary>入口の床の上面の高さ。</summary>
        protected const float Top = PathSpine.FloorTop;

        [Header("生成")]
        [Tooltip("見た目の対応表")]
        public PieceSkin skin;
        [Tooltip("形を作るときに前提にする PC の能力")]
        public PlayerAbilities abilities;
        [Tooltip("登れる道として出せるか")]
        public bool canBeClimbable = true;
        [Tooltip("登れない道として出せるか")]
        public bool canBeFlat = true;
        [Tooltip("大きさの上限（外形, m）")]
        public Vector3 maxSize = new(10f, 5f, 10f);

        readonly Dictionary<int, PieceLayout> m_Cache = new();
        const int k_CacheLimit = 256;

        void OnEnable() => m_Cache.Clear();
        void OnValidate() => m_Cache.Clear();

        public override bool UsesVariant => true;
        public override bool CanBeClimbable => canBeClimbable;
        public override bool CanBeFlat => canBeFlat;
        public override int MinDifficulty => difficulty;

        /// <summary>パターン番号 variant の形（同じ番号は覚えておく）。</summary>
        public PieceLayout GetLayout(int variant)
        {
            if (m_Cache.TryGetValue(variant, out var layout)) return layout;
            layout = Generate(variant);
            if (m_Cache.Count >= k_CacheLimit) m_Cache.Clear();
            m_Cache[variant] = layout;
            return layout;
        }

        /// <summary>覚えた結果を使わずに形を作る（テストで同じ番号から同じ形になるかを確かめる用）。</summary>
        public PieceLayout Generate(int variant)
        {
            var layout = new PieceLayout();
            Build(layout, new PieceRng(variant));
            layout.ComputeBounds();
            Validate(layout);
            return layout;
        }

        /// <summary>形のデータを作る。入口は原点・+Z 向き・床の上面 y = 0.5。</summary>
        protected abstract void Build(PieceLayout layout, PieceRng rng);

        /// <summary>渡れるか・大きさの上限に収まるかを確かめる。</summary>
        void Validate(PieceLayout layout)
        {
            var size = layout.bounds.size;
            if (size.x > maxSize.x + 0.01f || size.y > maxSize.y + 0.01f || size.z > maxSize.z + 0.01f)
                layout.Invalidate($"大きすぎる（{size}）");
            if (layout.bounds.min.y < -0.01f) layout.Invalidate("地面より下にはみ出す");
            if (abilities == null) return;
            foreach (var t in layout.transitions)
            {
                if (abilities.Check(t, ref layout.metrics, out var reason)) continue;
                layout.Invalidate(reason);
                break;
            }
        }

        public override Bounds GetBounds(int variant) => GetLayout(variant).bounds;
        public override bool IsClimbable(int variant) => GetLayout(variant).Climbable;
        public override int DifficultyOf(int variant) => GetLayout(variant).Difficulty;

        public override bool TryPickVariant(PieceRng rng, bool? climbable, int maxDifficulty, out int variant)
        {
            variant = rng.NextVariant();
            var layout = GetLayout(variant);
            if (!layout.valid) return false;
            if (climbable.HasValue && climbable.Value != layout.Climbable) return false;
            return layout.Difficulty <= maxDifficulty;
        }

        public override GameObject Create(int variant, Transform parent, bool visualOnly, string name)
        {
            var go = PieceAssembler.Build(GetLayout(variant), skin, parent, visualOnly, name);
            if (!visualOnly) ApplyVariant(go, variant);
            return go;
        }
    }
}
