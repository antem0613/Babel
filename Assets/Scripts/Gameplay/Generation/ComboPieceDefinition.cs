using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// くみあわせのみち: 生成のギミック（崩れる床・回る板・回るバー・動く階段・センサー）と、つなぎのみちを
    /// 2〜3 個、前の出口に次の入口を合わせてつなぐ。どの部品をどのパターンで使うかもパターン番号から決まる。
    /// 部品はそれぞれ単体と同じ形（向きと位置だけ変える）なので、単体で覚えた遊び方がそのまま通じる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Combo", fileName = "Combo")]
    public class ComboPieceDefinition : GeneratedPieceDefinition
    {
        [Tooltip("つなぎに使うみち")]
        public GeneratedPieceDefinition road;
        [Tooltip("組み合わせるギミック（単体の生成の道）")]
        public GeneratedPieceDefinition[] gimmicks = new GeneratedPieceDefinition[0];
        [Tooltip("つなぎのみちの長さの上限（m）")]
        public float maxRoadLength = 6f;
        [Tooltip("3 つの部品にする確率")]
        [Range(0f, 1f)] public float threeChance = 0.4f;
        [Tooltip("形が収まらないときに選び直す回数")]
        public int attempts = 24;

        /// <summary>部品どうしの重なりを調べるときに、つなぎ目の接触として許す幅（m）。</summary>
        const float k_Touch = 0.25f;

        protected override void Build(PieceLayout l, PieceRng rng)
        {
            if (road == null || gimmicks == null || gimmicks.Length == 0) { l.Invalidate("部品が無い"); return; }
            int count = rng.Chance(threeChance) ? 3 : 2;
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                // 3 つで収まらなければ、後半は 2 つで選び直す
                if (attempt == attempts / 2) count = 2;
                var seq = PickSequence(rng, count);
                var picks = new List<(GeneratedPieceDefinition def, int variant)>();
                foreach (var def in seq)
                {
                    int v = PickModuleVariant(def, rng, count);
                    if (v == 0) break;
                    picks.Add((def, v));
                }
                if (picks.Count != seq.Count) continue;

                var trial = new PieceLayout();
                Compose(trial, picks);
                trial.ComputeBounds();
                var size = trial.bounds.size;
                if (size.x > maxSize.x || size.y > maxSize.y || size.z > maxSize.z || trial.bounds.min.y < -0.01f) continue;
                if (Overlaps(trial, picks)) continue;
                Compose(l, picks);
                return;
            }
            l.Invalidate("収まる組み合わせが無い");
        }

        /// <summary>部品の並び。ギミックは 1〜2 個で、同じギミックは続けない。</summary>
        List<GeneratedPieceDefinition> PickSequence(PieceRng rng, int count)
        {
            var g1 = gimmicks[rng.Range(0, gimmicks.Length)];
            var g2 = gimmicks[rng.Range(0, gimmicks.Length)];
            if (g2 == g1 && gimmicks.Length > 1) g2 = gimmicks[(System.Array.IndexOf(gimmicks, g1) + 1 + rng.Range(0, gimmicks.Length - 1)) % gimmicks.Length];
            if (count == 3) return new List<GeneratedPieceDefinition> { g1, road, g2 };
            return rng.Range(0, 3) switch
            {
                0 => new List<GeneratedPieceDefinition> { g1, road },
                1 => new List<GeneratedPieceDefinition> { road, g1 },
                _ => new List<GeneratedPieceDefinition> { g1, g2 },
            };
        }

        int PickModuleVariant(GeneratedPieceDefinition def, PieceRng rng, int count)
        {
            float maxLength = def == road ? maxRoadLength : count == 3 ? 7f : 9f;
            for (int i = 0; i < 12; i++)
            {
                int v = rng.NextVariant();
                var m = def.GetLayout(v);
                if (!m.valid || m.metrics.length > maxLength) continue;
                // 下る形は組み合わせに使わない（地面より下にはみ出しやすい）
                if (m.exitPosition.y < Top - 0.01f) continue;
                return v;
            }
            return 0;
        }

        /// <summary>部品を順につなぐ。部品の入口（床の上面）を前の部品の出口に合わせる。</summary>
        void Compose(PieceLayout l, List<(GeneratedPieceDefinition def, int variant)> picks)
        {
            var entryLocal = new Vector3(0f, Top, 0f);
            var pos = entryLocal;
            float yaw = 0f;
            float maxExec = 0f, sumExec = 0f, coop = 0f;
            int gimmickCount = 0;
            for (int i = 0; i < picks.Count; i++)
            {
                var (def, variant) = picks[i];
                var m = def.GetLayout(variant);
                var rot = Quaternion.Euler(0f, yaw, 0f);
                Vector3 P(Vector3 p) => pos + rot * (p - entryLocal);

                foreach (var p in m.parts)
                {
                    var q = p;
                    q.position = P(p.position);
                    q.rotation = rot * p.rotation;
                    q.group = 0;
                    if (p.group != 0 && m.groups.TryGetValue(p.group, out _)) q.group = -1 - p.group; // 後で番号を振り直す
                    l.parts.Add(q);
                }
                // まとまりの番号を振り直す（部品ごとに別のまとまり）
                var remap = new Dictionary<int, int>();
                foreach (var kv in m.groups)
                {
                    var b = kv.Value;
                    b.pivot = P(b.pivot);
                    b.yaw += yaw;
                    b.travel = rot * b.travel;
                    b.sweepTravel = rot * b.sweepTravel;
                    b.respawnPoint = P(b.respawnPoint);
                    b.respawnYaw += yaw;
                    remap[kv.Key] = l.NewGroup(b);
                }
                for (int k = l.parts.Count - m.parts.Count; k < l.parts.Count; k++)
                {
                    var q = l.parts[k];
                    if (q.group < 0) { q.group = remap[-1 - q.group]; l.parts[k] = q; }
                }
                foreach (var a in m.anchors)
                {
                    if (a.kind == LayoutAnchor.Kind.ZiplineSocket) continue;
                    var b = a;
                    b.position = P(a.position);
                    b.rotation = rot * a.rotation;
                    l.anchors.Add(b);
                }
                l.transitions.AddRange(m.transitions);
                foreach (var t in m.tags) l.tags.Add(t);
                l.tags.Add(ModuleTag(def));

                var mb = TransformBounds(m.bounds, pos, rot, entryLocal);
                l.modules.Add(new LayoutModule { itemId = def.id, variant = variant, entry = pos, yaw = yaw, bounds = mb });
                l.metrics.length += m.metrics.length;
                l.metrics.turns += m.metrics.turns;
                if (def != road)
                {
                    gimmickCount++;
                    sumExec += m.execution;
                    maxExec = Mathf.Max(maxExec, m.execution);
                }
                coop = Mathf.Max(coop, m.coop);

                pos = P(m.exitPosition);
                yaw += m.exitYaw;
            }

            l.exitPosition = pos;
            l.exitYaw = yaw;
            l.metrics.rise = pos.y - Top;
            l.AddSocket(new Vector3(0f, Top, 0.5f), 0f);
            l.AddSocket(pos - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 0.5f, yaw);
            // 一番難しいギミックに、ほかのギミックと長さの分を少し足す
            l.execution = Mathf.Min(5f, maxExec + (sumExec - maxExec) * 0.15f + (picks.Count == 3 ? 0.2f : 0f) + (l.metrics.length > 12f ? 0.2f : 0f));
            l.coop = coop;
            l.tags.Add("combo");
            l.tags.Add(picks.Count == 3 ? "m3" : "m2");
            l.tags.Add(gimmickCount >= 2 ? "g2" : "g1");
            if (l.Climbable) l.tags.Add("rise");
        }

        /// <summary>違う部品どうしの部品の箱（向きを含めた外形）が重ならないか。つなぎ目の接触は許す。</summary>
        static bool Overlaps(PieceLayout l, List<(GeneratedPieceDefinition def, int variant)> picks)
        {
            var owner = new List<(Bounds b, int module)>();
            int module = 0, start = 0;
            for (int i = 0; i < picks.Count; i++)
            {
                int n = picks[i].def.GetLayout(picks[i].variant).parts.Count;
                for (int k = start; k < start + n; k++) owner.Add((PartBounds(l.parts[k]), module));
                start += n;
                module++;
            }
            for (int a = 0; a < owner.Count; a++)
                for (int b = a + 1; b < owner.Count; b++)
                {
                    int gap = Mathf.Abs(owner[a].module - owner[b].module);
                    if (gap == 0) continue;
                    // となりの部品とはつなぎ目で触れるので、横方向に少し縮めて比べる
                    var shrink = gap == 1 ? new Vector3(k_Touch, 0.02f, k_Touch) : new Vector3(0.02f, 0.02f, 0.02f);
                    if (Shrink(owner[a].b, shrink).Intersects(Shrink(owner[b].b, shrink))) return true;
                }
            return false;
        }

        static Bounds Shrink(Bounds b, Vector3 by)
        {
            var e = b.extents;
            b.extents = new Vector3(Mathf.Max(0f, e.x - by.x), Mathf.Max(0f, e.y - by.y), Mathf.Max(0f, e.z - by.z));
            return b;
        }

        static Bounds PartBounds(LayoutPart p)
        {
            var half = p.size * 0.5f;
            var b = new Bounds(p.position, Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var c = new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
                b.Encapsulate(p.position + p.rotation * c);
            }
            return b;
        }

        static Bounds TransformBounds(Bounds b, Vector3 pos, Quaternion rot, Vector3 entryLocal)
        {
            var r = new Bounds(pos + rot * (b.center - entryLocal), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                r.Encapsulate(pos + rot * (c - entryLocal));
            }
            return r;
        }

        static string ModuleTag(GeneratedPieceDefinition def) => def switch
        {
            RoadDefinition => "road",
            CrumbleRoadDefinition => "crumble",
            RotatingPlankDefinition => "plank",
            SpinBarsDefinition => "bars",
            BobbingStairsDefinition => "bobbing",
            SensorHallGenDefinition => "sensors",
            _ => def.name,
        };
    }
}
