using System;
using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 全アイテムの一覧と抽選。抽選の数値（高さ別の解禁など）は GameRules にある。
    /// 抽選は純粋な計算なので、同じ seed と回数を渡せばどのクライアントでも同じ結果になる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Item Catalog", fileName = "ItemCatalog")]
    public class ItemCatalog : ScriptableObject
    {
        public List<ItemDefinition> items = new();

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

        /// <summary>高さ height で抽選対象になる道（追加オブジェクトは除く）と、その重み。</summary>
        public List<(PathPieceDefinition def, float weight)> BuildPathPool(float height, GameRules rules) =>
            BuildPool(height, rules, attachments: false);

        /// <summary>高さ height で抽選対象になる追加オブジェクトと、その重み。</summary>
        public List<(PathPieceDefinition def, float weight)> BuildAttachmentPool(float height, GameRules rules) =>
            BuildPool(height, rules, attachments: true);

        List<(PathPieceDefinition def, float weight)> BuildPool(float height, GameRules rules, bool attachments)
        {
            int maxDifficulty = rules.MaxDifficultyAt(height);
            var pool = new List<(PathPieceDefinition, float)>();
            foreach (var item in items)
            {
                if (item is not PathPieceDefinition path || path.weight <= 0f) continue;
                if ((path is AttachmentDefinition) != attachments) continue;
                if (path.MinDifficulty > maxDifficulty) continue;
                float w = path.weight;
                if (maxDifficulty > 1 && path.MinDifficulty == maxDifficulty) w *= rules.latestDifficultyWeightMultiplier;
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
        /// 補充分のアイテム（種類とパターン番号）を抽選する。drawIndex は「何回目の抽選か」で、seed と組み合わせて乱数を作る。
        /// 道は「登れる道か」を割合で決めてから種類を選び、その条件と高さの難易度に合うパターンを探す。
        /// </summary>
        public List<InventoryItem> PickRefill(int seed, int drawIndex, float height, int count, GameRules rules, bool allowDestroyer = true)
        {
            var result = new List<InventoryItem>(count);
            if (count <= 0) return result;

            var rng = new PieceRng(unchecked(seed * 486187739 + drawIndex * 16777619));
            int maxDifficulty = rules.MaxDifficultyAt(height);
            var pool = BuildPathPool(height, rules);
            var climbable = pool.FindAll(p => p.def.CanBeClimbable);
            var flat = pool.FindAll(p => p.def.CanBeFlat);
            var attachments = BuildAttachmentPool(height, rules);

            int destroyerSlot = -1;
            var destroyer = allowDestroyer ? FindDestroyer() : null;
            if (destroyer != null && rng.Value < rules.destroyerChancePerRefill)
                destroyerSlot = rng.Range(0, count);

            int attachmentSlot = -1;
            if (attachments.Count > 0 && rng.Value < rules.attachmentChancePerRefill)
            {
                attachmentSlot = rng.Range(0, count);
                // 破壊アイテムと同じ枠になったら隣へ（1 個しかなければ破壊アイテムを優先）
                if (attachmentSlot == destroyerSlot) attachmentSlot = count > 1 ? (attachmentSlot + 1) % count : -1;
            }

            for (int i = 0; i < count; i++)
            {
                if (i == destroyerSlot)
                {
                    result.Add(new InventoryItem(destroyer.id));
                    continue;
                }
                if (i == attachmentSlot)
                {
                    if (TryPick(attachments, rng, null, maxDifficulty, out var att)) result.Add(att);
                    continue;
                }
                // まず「登れる道か」を割合で決め、その中で重みで選ぶ（片方が空ならもう片方）
                bool wantClimb = rng.Value < rules.climbableShare;
                var sub = wantClimb ? climbable : flat;
                if (sub.Count == 0) { sub = wantClimb ? flat : climbable; wantClimb = !wantClimb; }
                if (TryPick(sub, rng, wantClimb, maxDifficulty, out var picked)) result.Add(picked);
            }
            return result;
        }

        /// <summary>補給の箱から出すアイテム。kind で種類を絞る（Any はふつうの補充と同じ）。</summary>
        public List<InventoryItem> PickSupply(int seed, int drawIndex, float height, int count, GameRules rules, SupplyKind kind)
        {
            if (kind == SupplyKind.Any) return PickRefill(seed, drawIndex, height, count, rules, allowDestroyer: false);
            var rng = new PieceRng(unchecked(seed * 31337 + drawIndex * 7919 + (int)kind));
            int maxDifficulty = rules.MaxDifficultyAt(height);
            var pool = kind == SupplyKind.Attachment ? BuildAttachmentPool(height, rules) : BuildPathPool(height, rules);
            bool? climb = kind == SupplyKind.Climbable ? true : kind == SupplyKind.Flat ? false : null;
            if (climb == true) pool = pool.FindAll(p => p.def.CanBeClimbable);
            if (climb == false) pool = pool.FindAll(p => p.def.CanBeFlat);
            var result = new List<InventoryItem>(count);
            for (int i = 0; i < count; i++)
                if (TryPick(pool, rng, climb, maxDifficulty, out var picked)) result.Add(picked);
            return result;
        }

        /// <summary>
        /// 重みで種類を選び、条件に合うパターンを探す。合うパターンが見つからない種類は外して選び直す。
        /// </summary>
        static bool TryPick(List<(PathPieceDefinition def, float weight)> pool, PieceRng rng, bool? climbable, int maxDifficulty, out InventoryItem item)
        {
            const int k_VariantTries = 32;
            var candidates = new List<(PathPieceDefinition def, float weight)>(pool);
            while (candidates.Count > 0)
            {
                var def = PickWeighted(candidates, rng);
                if (def == null) break;
                for (int t = 0; t < k_VariantTries; t++)
                {
                    if (def.TryPickVariant(rng, climbable, maxDifficulty, out int variant))
                    {
                        item = new InventoryItem(def.id, variant);
                        return true;
                    }
                    if (!def.UsesVariant) break; // パターンが無い道は何度やっても同じ
                }
                candidates.RemoveAll(c => c.def == def);
            }
            item = default;
            return false;
        }

        static PathPieceDefinition PickWeighted(List<(PathPieceDefinition def, float weight)> pool, PieceRng rng)
        {
            float total = 0f;
            foreach (var p in pool) total += p.weight;
            if (total <= 0f) return null;

            double r = rng.Value * total;
            foreach (var p in pool)
            {
                r -= p.weight;
                if (r <= 0) return p.def;
            }
            return pool[pool.Count - 1].def;
        }
    }
}
