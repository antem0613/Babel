using System;
using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 全アイテムの一覧と、高さに応じた抽選ルール。抽選は純粋な計算なので、
    /// 同じ seed と回数を渡せばどのクライアントでも同じ結果になる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Item Catalog", fileName = "ItemCatalog")]
    public class ItemCatalog : ScriptableObject
    {
        [Serializable]
        public struct DifficultyUnlock
        {
            [Tooltip("PC の最高到達高さ (m) がこれ以上なら")]
            public float minHeight;
            [Tooltip("この難易度までがプールに入る")]
            [Range(1, 5)] public int maxDifficulty;
        }

        public List<ItemDefinition> items = new();

        [Tooltip("高さごとの解禁表。minHeight の昇順で並べる。")]
        public List<DifficultyUnlock> unlocks = new()
        {
            new DifficultyUnlock { minHeight = 0f, maxDifficulty = 1 },
            new DifficultyUnlock { minHeight = 15f, maxDifficulty = 2 },
            new DifficultyUnlock { minHeight = 30f, maxDifficulty = 3 },
            new DifficultyUnlock { minHeight = 50f, maxDifficulty = 4 },
            new DifficultyUnlock { minHeight = 75f, maxDifficulty = 5 },
        };

        [Tooltip("最新に解禁された難易度の重み倍率。上に行くほど難しい道が出やすくなる。")]
        [Min(1f)] public float latestDifficultyWeightMultiplier = 2f;

        [Tooltip("補充 1 回ごとに、そのうち 1 個が破壊アイテムになる確率")]
        [Range(0f, 1f)] public float destroyerChancePerRefill = 0.15f;

        Dictionary<int, ItemDefinition> m_ById;

        public ItemDefinition Get(int id)
        {
            if (m_ById == null || m_ById.Count != items.Count) BuildIndex();
            return id != 0 && m_ById.TryGetValue(id, out var def) ? def : null;
        }

        public T Get<T>(int id) where T : ItemDefinition => Get(id) as T;

        void BuildIndex()
        {
            m_ById = new Dictionary<int, ItemDefinition>();
            foreach (var item in items)
            {
                if (item == null) continue;
                if (m_ById.ContainsKey(item.id))
                    Debug.LogError($"[ItemCatalog] duplicate id {item.id}: {item.name} / {m_ById[item.id].name}", this);
                else
                    m_ById.Add(item.id, item);
            }
        }

        void OnValidate() => m_ById = null;

        public int MaxDifficultyAt(float height)
        {
            int max = 1;
            foreach (var u in unlocks)
                if (height >= u.minHeight) max = Mathf.Max(max, u.maxDifficulty);
            return max;
        }

        /// <summary>高さ height で抽選対象になる道と、その重み。</summary>
        public List<(PathPieceDefinition def, float weight)> BuildPathPool(float height)
        {
            int maxDifficulty = MaxDifficultyAt(height);
            var pool = new List<(PathPieceDefinition, float)>();
            foreach (var item in items)
            {
                if (item is not PathPieceDefinition path || path.weight <= 0f) continue;
                if (path.difficulty > maxDifficulty) continue;
                float w = path.weight;
                if (maxDifficulty > 1 && path.difficulty == maxDifficulty) w *= latestDifficultyWeightMultiplier;
                pool.Add((path, w));
            }
            return pool;
        }

        public DestroyerDefinition FindDestroyer()
        {
            foreach (var item in items)
                if (item is DestroyerDefinition d && d.weight > 0f) return d;
            return null;
        }

        /// <summary>
        /// 補充分のアイテム ID を抽選する。drawIndex は「何回目の抽選か」で、seed と組み合わせて乱数を作る。
        /// </summary>
        public List<int> PickRefill(int seed, int drawIndex, float height, int count, bool allowDestroyer = true)
        {
            var result = new List<int>(count);
            if (count <= 0) return result;

            var rng = new System.Random(unchecked(seed * 486187739 + drawIndex * 16777619));
            var pool = BuildPathPool(height);

            int destroyerSlot = -1;
            var destroyer = allowDestroyer ? FindDestroyer() : null;
            if (destroyer != null && rng.NextDouble() < destroyerChancePerRefill)
                destroyerSlot = rng.Next(count);

            for (int i = 0; i < count; i++)
            {
                if (i == destroyerSlot)
                {
                    result.Add(destroyer.id);
                    continue;
                }
                var pick = PickWeighted(pool, rng);
                if (pick != null) result.Add(pick.id);
            }
            return result;
        }

        static PathPieceDefinition PickWeighted(List<(PathPieceDefinition def, float weight)> pool, System.Random rng)
        {
            float total = 0f;
            foreach (var p in pool) total += p.weight;
            if (total <= 0f) return null;

            double r = rng.NextDouble() * total;
            foreach (var p in pool)
            {
                r -= p.weight;
                if (r <= 0) return p.def;
            }
            return pool[pool.Count - 1].def;
        }
    }
}
