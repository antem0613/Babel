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
    /// 板の数（1〜2）・長さ・幅・回る速さと向き・十字の板かどうかがパターンで変わる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Rotating Plank", fileName = "RotatingPlank")]
    public class RotatingPlankDefinition : GeneratedPieceDefinition
    {
        public Vector2 speedRange = new(20f, 60f);

        protected override void Build(PieceLayout l, PieceRng rng)
        {
            float width = rng.Step(1.5f, 2.5f, 0.5f);
            int count = rng.Chance(0.35f) ? 2 : 1;
            float plankLength = count == 2 ? rng.Step(2.5f, 3f, 0.5f) : rng.Step(3f, 5f, 0.5f);
            float plankWidth = rng.Step(0.8f, 1.4f, 0.2f);
            bool cross = rng.Chance(0.3f);
            float speed = rng.Step(speedRange.x, speedRange.y, 5f) * GimmickParts.Sign(rng);

            float padIn = rng.Step(1f, 2f, 0.5f), padOut = rng.Step(1f, 2f, 0.5f);
            // 全長が上限に収まるように、入口と出口の床を短くする
            float planks = count * plankLength + (count - 1);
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
                int g = l.NewGroup(new GroupBehaviour { pivot = pivot, rotate = true, degreesPerSecond = speed, rotatePhase = rng.Range(0f, 360f) });
                l.AddBox(PartRole.FloorAlt, pivot + new Vector3(0f, Top - 0.25f, 0f), new Vector3(plankWidth, 0.5f, plankLength), Quaternion.identity, true, g);
                if (cross) l.AddBox(PartRole.FloorAlt, pivot + new Vector3(0f, Top - 0.25f, 0f), new Vector3(plankLength, 0.5f, plankWidth), Quaternion.identity, true, g);
                // 回った板が届く範囲も外形に含める（ほかの道と重ならないように）
                l.AddBoundsOnly(pivot + new Vector3(0f, Top - 0.25f, 0f), new Vector3(plankLength, 0.5f, plankLength));
                z += plankLength;
                if (i < count - 1)
                {
                    GimmickParts.Pad(l, z, 1f, width);
                    z += 1f;
                }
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
    /// 広さ（幅 3〜4・長さ 5〜8）と、足場の道筋（横移動・1m のすきま）がパターンで変わる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Invisible Floor", fileName = "InvisibleFloor")]
    public class InvisibleFloorDefinition : GeneratedPieceDefinition
    {
        [Range(0f, 1f)] public float sideStepChance = 0.4f;
        [Range(0f, 1f)] public float gapChance = 0.15f;

        protected override void Build(PieceLayout l, PieceRng rng)
        {
            int cols = rng.Range(3, 5);
            int rows = rng.Range(5, 9);
            float width = cols;
            GimmickParts.Pad(l, 0f, 1f, width);
            int g = l.NewGroup(new GroupBehaviour { roleOnly = true, visibleTo = PlayerRole.VR });

            var cells = new HashSet<(int c, int r)>();
            int col = cols / 2;
            int sides = 0, gaps = 0;
            for (int r = 0; r < rows; r++)
            {
                cells.Add((col, r));
                if (rng.Chance(sideStepChance))
                {
                    int next = Mathf.Clamp(col + (rng.Chance(0.5f) ? 1 : -1), 0, cols - 1);
                    if (next != col)
                    {
                        cells.Add((next, r));
                        col = next;
                        sides++;
                    }
                }
                // 1 段とばす（1m のすきまをジャンプで越える）
                if (r + 2 < rows && rng.Chance(gapChance))
                {
                    r++;
                    gaps++;
                    l.transitions.Add(new Transition { gap = 1f, headroom = float.PositiveInfinity });
                }
            }
            foreach (var (c, r) in cells)
            {
                float x = c - (cols - 1) * 0.5f;
                l.AddBox(PartRole.Floor, new Vector3(x, Top - 0.15f, 1f + r + 0.5f), new Vector3(1f, 0.3f, 1f), Quaternion.identity, true, g);
            }
            float end = 1f + rows;
            GimmickParts.Pad(l, end, 1f, width);
            GimmickParts.Finish(l, end + 1f);

            l.tags.Add("invisible");
            l.tags.Add(gaps > 0 ? "gap" : "nogap");
            l.execution = 1f + gaps * 0.4f;
            l.coop = 2.6f + (rows - 5) / 3f * 0.8f + sides * 0.1f;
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
    /// センサーのつうろ（生成版）: 高い帯（しゃがんでくぐる）と低い帯（跳び越える）が並ぶ。触れるとこの道のスタートへ戻される。
    /// 通路の長さ・幅と、帯の数・並び・間隔がパターンで変わる（色ボタンで帯を消す協力版は手作りのまま）。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Sensor Hall", fileName = "SensorHall")]
    public class SensorHallGenDefinition : GeneratedPieceDefinition
    {
        protected override void Build(PieceLayout l, PieceRng rng)
        {
            float width = rng.Step(2f, 3f, 0.5f);
            float length = rng.Step(5f, 9f, 0.5f);
            int maxBeams = Mathf.Clamp(Mathf.FloorToInt((length - 2f) / 1.5f), 2, 5);
            int beams = rng.Range(2, maxBeams + 1);
            GimmickParts.Pad(l, 0f, length, width);
            var respawn = new Vector3(0f, Top + 0.05f, 0.5f);
            int highs = 0;
            for (int i = 0; i < beams; i++)
            {
                float z = 1.5f + (length - 3f) * (beams == 1 ? 0.5f : (float)i / (beams - 1));
                bool high = rng.Chance(0.5f);
                if (high) highs++;
                float h = high ? 0.6f : 0.3f;
                float cy = Top + (high ? 1.35f : 0.3f);
                l.AddBox(PartRole.Pole, new Vector3(-width * 0.5f - 0.1f, Top + 0.75f, z), new Vector3(0.12f, 1.5f, 0.12f), Quaternion.identity);
                l.AddBox(PartRole.Pole, new Vector3(width * 0.5f + 0.1f, Top + 0.75f, z), new Vector3(0.12f, 1.5f, 0.12f), Quaternion.identity);
                var pivot = new Vector3(0f, cy, z);
                int g = l.NewGroup(new GroupBehaviour
                {
                    pivot = pivot,
                    sensor = true, sensorSize = new Vector3(width + 0.1f, h, 0.24f), respawnPoint = respawn,
                });
                l.AddBox(PartRole.Hazard, pivot, new Vector3(width + 0.1f, h, 0.06f), Quaternion.identity, false, g);
                if (high) l.transitions.Add(new Transition { headroom = cy - h * 0.5f - Top });
                else l.transitions.Add(new Transition { rise = cy + h * 0.5f - Top, headroom = float.PositiveInfinity });
            }
            GimmickParts.Finish(l, length);

            l.tags.Add("sensor");
            l.tags.Add(highs == 0 ? "low" : highs == beams ? "high" : "mixed");
            l.execution = 1.6f + beams * 0.35f + (highs > 0 && highs < beams ? 0.3f : 0f);
        }
    }
}
