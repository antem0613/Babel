using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>生成するギミックの道で共通に使う小道具。入口は原点・+Z 向き・床の上面 y = 0.5。</summary>
    static class GimmickParts
    {
        public const float Top = PathSpine.FloorTop;

        /// <summary>z0 から長さ length の床（幅 width）。</summary>
        public static void Pad(PieceLayout l, float z0, float length, float width, PartRole role = PartRole.Floor)
        {
            l.AddBox(role, new Vector3(0f, Top - 0.25f, z0 + length * 0.5f), new Vector3(width, 0.5f, length), Quaternion.identity);
        }

        /// <summary>入口と出口のソケット、出口の位置、長さを決める。</summary>
        public static void Finish(PieceLayout l, float endZ, float exitTop = Top)
        {
            l.AddSocket(new Vector3(0f, Top, 0.5f), 0f);
            l.AddSocket(new Vector3(0f, exitTop, endZ - 0.5f), 0f);
            l.exitPosition = new Vector3(0f, exitTop, endZ);
            l.exitYaw = 0f;
            l.metrics.length = endZ;
            l.metrics.rise = exitTop - Top;
        }

        public static float Sign(PieceRng rng) => rng.Chance(0.5f) ? 1f : -1f;
    }

    /// <summary>
    /// まわるあしば（生成版）: 入口と出口の床の間を、縦軸のまわりを回る板でつなぐ。
    /// 入口と出口の床の間は、走ってジャンプでも届かない長さ（<see cref="minSpan"/> m 以上）にする。
    /// 1 枚の長い板か、端どうしで受け渡す 2 枚の板（同じ速さ・同じ向きで回り、そろったときに先端がつながる）。
    /// 板の長さ・幅・十字の板かどうか・回る速さと向きがパターンで変わる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Rotating Plank", fileName = "RotatingPlank")]
    public class RotatingPlankDefinition : GeneratedPieceDefinition
    {
        public Vector2 speedRange = new(20f, 60f);
        [Tooltip("入口の床から出口の床までの長さの最小（m）。走ってジャンプで届く距離より長く")]
        public float minSpan = 6.5f;

        protected override void Build(PieceLayout l, PieceRng rng)
        {
            float width = rng.Step(1.5f, 2.5f, 0.5f);
            int count = rng.Chance(0.35f) ? 2 : 1;
            float plankLength = count == 2 ? rng.Step(minSpan * 0.5f, minSpan * 0.5f + 0.5f, 0.25f) : rng.Step(minSpan, minSpan + 1f, 0.5f);
            float plankWidth = rng.Step(0.8f, 1.4f, 0.2f);
            bool cross = count == 1 && rng.Chance(0.3f);
            float speed = rng.Step(speedRange.x, speedRange.y, 5f) * GimmickParts.Sign(rng);
            float phase = rng.Range(0f, 360f);

            float padIn = rng.Step(1f, 2f, 0.5f), padOut = rng.Step(1f, 2f, 0.5f);
            // 全長が上限に収まるように、入口と出口の床を短くする
            float planks = count * plankLength;
            while (planks + padIn + padOut > maxSize.z && (padIn > 1f || padOut > 1f))
            {
                if (padIn >= padOut) padIn -= 0.5f; else padOut -= 0.5f;
            }
            float z = 0f;
            GimmickParts.Pad(l, z, padIn, width);
            z += padIn;
            for (int i = 0; i < count; i++)
            {
                var pivot = new Vector3(0f, 0f, z + plankLength * 0.5f);
                // 2 枚のときは同じ速さ・同じずらしで回す（いつも平行で、入口から出口の向きにそろったとき先端がつながる）
                int g = l.NewGroup(new GroupBehaviour { pivot = pivot, rotate = true, degreesPerSecond = speed, rotatePhase = phase });
                l.AddBox(PartRole.FloorAlt, pivot + new Vector3(0f, Top - 0.25f, 0f), new Vector3(plankWidth, 0.5f, plankLength), Quaternion.identity, true, g);
                if (cross) l.AddBox(PartRole.FloorAlt, pivot + new Vector3(0f, Top - 0.25f, 0f), new Vector3(plankLength, 0.5f, plankWidth), Quaternion.identity, true, g);
                // 回った板が届く範囲も外形に含める（ほかの道と重ならないように）
                l.AddBoundsOnly(pivot + new Vector3(0f, Top - 0.25f, 0f), new Vector3(plankLength, 0.5f, plankLength));
                z += plankLength;
            }
            GimmickParts.Pad(l, z, padOut, width);
            z += padOut;
            GimmickParts.Finish(l, z);

            l.tags.Add("rotate");
            l.tags.Add(count == 2 ? "double" : cross ? "cross" : "single");
            l.execution = 1.8f + Mathf.Abs(speed) / speedRange.y * 0.8f + (count - 1) * 0.6f + (plankWidth < 1f ? 0.4f : 0f) - (cross ? 0.3f : 0f);
        }
    }

    /// <summary>
    /// まわるバー（生成版）: 道の上で棒が回る。低いバーはジャンプで越え、高いバーはしゃがんでくぐる。当たると弾かれる。
    /// 通路の長さ・幅、バーの本数（1〜3）・高さ・速さ・向きがパターンで変わる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Spin Bars", fileName = "SpinBars")]
    public class SpinBarsDefinition : GeneratedPieceDefinition
    {
        public const float LowHeight = 0.35f;
        public const float HighHeight = 1.25f;
        public Vector2 speedRange = new(80f, 160f);

        protected override void Build(PieceLayout l, PieceRng rng)
        {
            float width = rng.Step(2f, 3f, 0.5f);
            float length = rng.Step(5f, 9f, 0.5f);
            int bars = Mathf.Clamp(rng.Range(1, 4), 1, Mathf.Max(1, Mathf.FloorToInt((length - 2f) / 2.2f)));
            GimmickParts.Pad(l, 0f, length, width);
            float barLength = width + 0.6f;
            int highs = 0;
            float speedSum = 0f;
            for (int i = 0; i < bars; i++)
            {
                float z = 1f + (length - 2f) * (i + 0.5f) / bars;
                bool high = rng.Chance(0.5f);
                if (high) highs++;
                float height = high ? HighHeight : LowHeight;
                float speed = rng.Step(speedRange.x, speedRange.y, 10f) * GimmickParts.Sign(rng);
                speedSum += Mathf.Abs(speed);
                l.AddCylinder(PartRole.Pole, new Vector3(0f, Top + (height + 0.2f) * 0.5f, z), 0.15f, height + 0.2f);
                var pivot = new Vector3(0f, Top + height, z);
                int g = l.NewGroup(new GroupBehaviour
                {
                    pivot = pivot,
                    rotate = true, degreesPerSecond = speed, rotatePhase = rng.Range(0f, 360f),
                    knockback = true, hitSize = new Vector3(barLength, 0.2f, 0.25f), hitAlongMotion = true,
                });
                l.AddBox(PartRole.Hazard, pivot, new Vector3(barLength, 0.15f, 0.15f), Quaternion.identity, false, g);
                l.AddBoundsOnly(pivot, new Vector3(barLength, 0.2f, barLength));
                // 高いバーはしゃがむ高さの天井、低いバーはジャンプで越える段差として確かめる
                if (high) l.transitions.Add(new Transition { headroom = height - 0.075f });
                else l.transitions.Add(new Transition { rise = height + 0.075f, headroom = float.PositiveInfinity });
            }
            GimmickParts.Finish(l, length);

            l.tags.Add("spin");
            l.tags.Add(highs == 0 ? "low" : highs == bars ? "high" : "mixed");
            l.execution = 1.6f + bars * 0.4f + speedSum / bars / speedRange.y * 0.6f + (highs > 0 && highs < bars ? 0.3f : 0f);
        }
    }

    /// <summary>
    /// みえないゆか（生成版）: 1m 四方の足場が VR にしか見えない。PC は VR の案内で渡る。
    /// 広さ（幅 4〜5・足場の長さ 7〜9m）と、足場の道筋（ジグザグ・1m のすきま）がパターンで変わる。
    /// 入口の床から出口の床までは、走ってジャンプしても 1 回では届かない長さにする（<see cref="jumpMargin"/>）。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Invisible Floor", fileName = "InvisibleFloor")]
    public class InvisibleFloorDefinition : GeneratedPieceDefinition
    {
        [Range(0f, 1f)] public float sideStepChance = 0.5f;
        [Range(0f, 1f)] public float gapChance = 0.15f;
        [Tooltip("同じ列にまっすぐ続けてよい足場の数")]
        public int maxStraight = 2;
        [Tooltip("入口の床から出口の床までの長さを、走ってジャンプで届く距離の何倍以上にするか")]
        public float jumpMargin = 1.3f;
        [Tooltip("足場の段数の上限")]
        public int maxRows = 9;

        /// <summary>走ってジャンプで届く距離（m）。</summary>
        public float BlindReach => abilities != null ? abilities.RunJumpDistance : 5.1f;

        protected override void Build(PieceLayout l, PieceRng rng)
        {
            int cols = rng.Range(4, 6);
            // 走ってジャンプ 1 回で入口から出口の床に届かない段数から
            int minRows = MinRows;
            int rows = rng.Range(minRows, Mathf.Max(minRows, maxRows) + 1);
            var cells = Route(rng, cols, rows, out int sides, out int gaps);

            float width = cols;
            GimmickParts.Pad(l, 0f, 1f, width);
            int g = l.NewGroup(new GroupBehaviour { roleOnly = true, visibleTo = PlayerRole.VR });
            foreach (var (c, r) in cells)
            {
                float x = c - (cols - 1) * 0.5f;
                l.AddBox(PartRole.Floor, new Vector3(x, Top - 0.15f, 1f + r + 0.5f), new Vector3(1f, 0.3f, 1f), Quaternion.identity, true, g);
            }
            for (int i = 0; i < gaps; i++) l.transitions.Add(new Transition { gap = 1f, headroom = float.PositiveInfinity });
            float end = 1f + rows;
            GimmickParts.Pad(l, end, 1f, width);
            GimmickParts.Finish(l, end + 1f);

            l.tags.Add("invisible");
            l.tags.Add(gaps > 0 ? "gap" : "nogap");
            l.execution = 1f + gaps * 0.4f;
            l.coop = 2.6f + (rows - minRows) / 2f * 0.8f + sides * 0.08f;
        }

        /// <summary>足場の道筋。行ごとに 1 枚、横へずれるときはずれた先の足場も足す（足場どうしは辺でつながる）。</summary>
        HashSet<(int c, int r)> Route(PieceRng rng, int cols, int rows, out int sides, out int gaps)
        {
            var cells = new HashSet<(int c, int r)>();
            int col = rng.Range(0, cols);
            int straight = 0;
            sides = 0;
            gaps = 0;
            for (int r = 0; r < rows; r++)
            {
                cells.Add((col, r));
                straight++;
                if (straight >= maxStraight || rng.Chance(sideStepChance))
                {
                    int dir = col == 0 ? 1 : col == cols - 1 ? -1 : rng.Chance(0.5f) ? 1 : -1;
                    int steps = rng.Chance(0.4f) ? 2 : 1;
                    for (int s = 0; s < steps; s++)
                    {
                        int next = col + dir;
                        if (next < 0 || next >= cols) break;
                        cells.Add((next, r));
                        col = next;
                    }
                    sides++;
                    straight = 0;
                }
                // 1 段とばす（1m のすきまをジャンプで越える）。同じ列でまっすぐ跳ぶので、まっすぐの数に数える
                if (r + 2 < rows && straight < maxStraight && rng.Chance(gapChance))
                {
                    r++;
                    gaps++;
                }
            }
            return cells;
        }

        /// <summary>入口の床から出口の床まで（= 段数 m）を、走ってジャンプで届く距離の jumpMargin 倍以上にする段数。</summary>
        public int MinRows => Mathf.CeilToInt(BlindReach * jumpMargin);

        /// <summary>形のデータから足場のマス目を読み直す（テスト用）。</summary>
        public static HashSet<(int c, int r)> CellsOf(PieceLayout l, out int cols, out int rows)
        {
            var cells = new HashSet<(int c, int r)>();
            cols = Mathf.RoundToInt(l.parts[0].size.x);
            rows = Mathf.RoundToInt(l.exitPosition.z) - 2; // 入口の床 1m ＋ 足場 rows ＋ 出口の床 1m
            foreach (var p in l.parts)
            {
                if (p.group == 0 || !l.groups.TryGetValue(p.group, out var gb) || !gb.roleOnly) continue;
                cells.Add((Mathf.RoundToInt(p.position.x + (cols - 1) * 0.5f), Mathf.RoundToInt(p.position.z - 1.5f)));
            }
            return cells;
        }
    }

    /// <summary>
    /// うごくかいだん（生成版）: 上下に大きく動く段を登る。段の数・高さ・上下の幅・周期と、
    /// 動き方（となりと逆に動く / 順番にずれて動く）がパターンで変わる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Bobbing Stairs", fileName = "BobbingStairs")]
    public class BobbingStairsDefinition : GeneratedPieceDefinition
    {
        protected override void Build(PieceLayout l, PieceRng rng)
        {
            float width = rng.Step(1.5f, 2.5f, 0.5f);
            float stepRise = rng.Step(0.4f, 0.7f, 0.1f);
            float amplitude = rng.Step(1.5f, 2.6f, 0.1f);
            float period = rng.Step(3f, 5f, 0.5f);
            bool alternate = rng.Chance(0.5f);
            int steps = rng.Range(3, 7);
            // 一番上まで上がったときに高さの上限（5m）に収まる段数まで
            int fit = Mathf.FloorToInt((maxSize.y - Top - amplitude - 0.1f) / stepRise);
            steps = Mathf.Clamp(Mathf.Min(steps, fit), 1, 6);

            float z = 0f;
            GimmickParts.Pad(l, z, 1.5f, width);
            z += 1.5f;
            l.transitions.Add(new Transition { rise = stepRise, headroom = float.PositiveInfinity });
            float top = Top;
            for (int i = 0; i < steps; i++)
            {
                top = Top + stepRise * (i + 1);
                var pivot = new Vector3(0f, top - 0.15f, z + 0.5f);
                int g = l.NewGroup(new GroupBehaviour
                {
                    pivot = pivot,
                    bob = true, travel = new Vector3(0f, amplitude, 0f), period = period,
                    bobPhase = alternate ? (i % 2) * 0.5f : (float)i / steps,
                });
                l.AddBox(i % 2 == 0 ? PartRole.Floor : PartRole.FloorAlt, pivot, new Vector3(width, 0.3f, 1f), Quaternion.identity, true, g);
                // 動く範囲も外形に含める
                l.AddBoundsOnly(pivot + new Vector3(0f, amplitude * 0.5f, 0f), new Vector3(width, amplitude + 0.3f, 1f));
                if (i > 0) l.transitions.Add(new Transition { rise = stepRise, headroom = float.PositiveInfinity });
                z += 1f;
            }
            float landingTop = top + amplitude * 0.5f;
            l.AddBox(PartRole.Floor, new Vector3(0f, landingTop * 0.5f, z + 0.75f), new Vector3(width, landingTop, 1.5f), Quaternion.identity);
            l.transitions.Add(new Transition { rise = amplitude * 0.5f, headroom = float.PositiveInfinity });
            z += 1.5f;
            GimmickParts.Finish(l, z, landingTop);

            l.tags.Add("bob");
            l.tags.Add(alternate ? "alternate" : "progressive");
            l.execution = 2f + amplitude / 2.6f * 0.8f + (period < 4f ? 0.4f : 0f) + steps * 0.1f;
        }
    }

    /// <summary>
    /// センサーのつうろ（生成版）: レーザーの帯が出口側から入口側へ迫ってきて、端まで来ると出口側から繰り返し出てくる。
    /// 高い帯はしゃがんでくぐり、低い帯は跳び越える。触れるとこの道のスタートへ戻される。
    /// 通路の長さ・幅と、帯の数・高さの並び・迫る速さがパターンで変わる（色ボタンで帯を消す協力版は手作りのまま）。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Sensor Hall", fileName = "SensorHall")]
    public class SensorHallGenDefinition : GeneratedPieceDefinition
    {
        public Vector2 speedRange = new(1.5f, 3f);
        [Tooltip("帯どうしの間の最小（m）。しゃがむ・跳ぶの切り替えが間に合う間隔")]
        public float minSpacing = 2f;
        [Tooltip("入口・出口の床の上には帯が来ない幅（m）")]
        public float safeEnd = 1.2f;

        protected override void Build(PieceLayout l, PieceRng rng)
        {
            float width = rng.Step(2f, 3f, 0.5f);
            float length = rng.Step(7f, Mathf.Min(10f, maxSize.z), 0.5f);
            float zFar = length - safeEnd, zNear = safeEnd;
            float run = zFar - zNear;
            int maxBeams = Mathf.Clamp(Mathf.FloorToInt(run / minSpacing), 1, 4);
            int beams = rng.Range(Mathf.Min(2, maxBeams), maxBeams + 1);
            float speed = rng.Step(speedRange.x, speedRange.y, 0.25f);
            float period = run / speed;

            GimmickParts.Pad(l, 0f, length, width);
            var respawn = new Vector3(0f, Top + 0.05f, 0.5f);
            // 帯が出てくる所と消える所の柱（見た目の目印）
            foreach (float pz in new[] { zFar, zNear })
            {
                l.AddBox(PartRole.Pole, new Vector3(-width * 0.5f - 0.1f, Top + 0.9f, pz), new Vector3(0.12f, 1.8f, 0.12f), Quaternion.identity);
                l.AddBox(PartRole.Pole, new Vector3(width * 0.5f + 0.1f, Top + 0.9f, pz), new Vector3(0.12f, 1.8f, 0.12f), Quaternion.identity);
            }
            int highs = 0;
            for (int i = 0; i < beams; i++)
            {
                bool high = rng.Chance(0.5f);
                if (high) highs++;
                float h = high ? 0.6f : 0.3f;
                float cy = Top + (high ? 1.35f : 0.3f);
                var pivot = new Vector3(0f, cy, zFar);
                int g = l.NewGroup(new GroupBehaviour
                {
                    pivot = pivot,
                    sweep = true, sweepTravel = new Vector3(0f, 0f, -run), sweepPeriod = period, sweepPhase = (float)i / beams,
                    sensor = true, sensorSize = new Vector3(width + 0.1f, h, 0.24f), respawnPoint = respawn,
                });
                l.AddBox(PartRole.Hazard, pivot, new Vector3(width + 0.1f, h, 0.06f), Quaternion.identity, false, g);
                if (high) l.transitions.Add(new Transition { headroom = cy - h * 0.5f - Top });
                else l.transitions.Add(new Transition { rise = cy + h * 0.5f - Top, headroom = float.PositiveInfinity });
            }
            // 動く帯が通る範囲も外形に含める
            l.AddBoundsOnly(new Vector3(0f, Top + 0.85f, (zFar + zNear) * 0.5f), new Vector3(width + 0.1f, 1.7f, run));
            GimmickParts.Finish(l, length);

            l.tags.Add("sensor");
            l.tags.Add(highs == 0 ? "low" : highs == beams ? "high" : "mixed");
            l.execution = 1.4f + beams * 0.35f + (speed - speedRange.x) / (speedRange.y - speedRange.x) * 0.8f + (highs > 0 && highs < beams ? 0.3f : 0f);
        }
    }
}
