using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// みち: 長さ・幅・曲がり（左右 45°/90°・S 字）・上り（階段・坂）がパターンごとに変わる地形の道。
    /// まっすぐ・ながいみち・みじかいみち・カーブ・かいだん・さかをまとめて置き換える試作。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Road", fileName = "Road")]
    public class RoadDefinition : GeneratedPieceDefinition
    {
        [Header("みち")]
        public Vector2 lengthRange = new(4f, 10f);
        public Vector2 widthRange = new(1.5f, 3f);
        [Tooltip("上る高さの最大（m）")]
        public float maxRise = 2f;
        [Tooltip("形の出やすさ（まっすぐ / 曲がる / S 字 / 上る）")]
        public Vector4 shapeWeights = new(0.3f, 0.25f, 0.15f, 0.3f);
        [Tooltip("坂の傾き（度）")]
        public Vector2 rampSlope = new(15f, 30f);

        protected override void Build(PieceLayout layout, PieceRng rng)
        {
            float width = rng.Step(widthRange.x, widthRange.y, 0.5f);
            float length = rng.Step(lengthRange.x, lengthRange.y, 0.5f);
            var spine = new PathSpine(layout, width);
            spine.Socket(-0.5f);

            float r = rng.Value * (shapeWeights.x + shapeWeights.y + shapeWeights.z + shapeWeights.w);
            float radius = Mathf.Max(3f, width + 1.5f);
            if ((r -= shapeWeights.x) < 0f)
            {
                spine.Straight(length);
                layout.tags.Add("straight");
            }
            else if ((r -= shapeWeights.y) < 0f)
            {
                float angle = rng.Chance(0.5f) ? 45f : 90f;
                float arc = radius * angle * Mathf.Deg2Rad;
                float rest = Mathf.Max(1f, length - arc);
                float lead = Mathf.Round(rest * rng.Range(0.3f, 0.7f) * 2f) / 2f;
                spine.Straight(Mathf.Max(0.5f, lead));
                spine.Turn(rng.Chance(0.5f) ? angle : -angle, radius, PartRole.FloorAlt);
                spine.Straight(Mathf.Max(0.5f, rest - lead));
                layout.tags.Add("turn");
            }
            else if ((r -= shapeWeights.z) < 0f)
            {
                float sign = rng.Chance(0.5f) ? 1f : -1f;
                float arc = radius * 45f * Mathf.Deg2Rad;
                float rest = Mathf.Max(1.5f, length - 2f * arc);
                spine.Straight(rest / 3f);
                spine.Turn(45f * sign, radius, PartRole.FloorAlt);
                spine.Straight(rest / 3f);
                spine.Turn(-45f * sign, radius, PartRole.FloorAlt);
                spine.Straight(rest / 3f);
                layout.tags.Add("scurve");
            }
            else
            {
                float rise = rng.Step(0.5f, maxRise, 0.25f);
                bool stairs = rng.Chance(0.5f);
                float riseRun = stairs ? rise / 0.25f * 0.5f : rise / Mathf.Tan(rng.Range(rampSlope.x, rampSlope.y) * Mathf.Deg2Rad);
                float rest = Mathf.Max(1f, length - riseRun);
                float lead = Mathf.Max(0.5f, Mathf.Round(rest * rng.Range(0.3f, 0.7f) * 2f) / 2f);
                spine.Straight(lead);
                if (stairs) spine.Stairs(rise);
                else spine.Ramp(rise, rng.Range(rampSlope.x, rampSlope.y));
                spine.Straight(Mathf.Max(0.5f, rest - lead));
                layout.tags.Add("rise");
                layout.tags.Add(stairs ? "stairs" : "ramp");
            }
            spine.Socket(0.5f);
            spine.Finish();

            // 操作の難しさ: 細いほど・曲がるほど・長いほど少し上がる（地形なので 1〜2）
            layout.execution = 0.6f + (width < 2f ? 0.6f : 0f) + layout.metrics.turns * 0.2f + (layout.metrics.length > 8f ? 0.2f : 0f);
            layout.coop = 0f;
        }
    }
}
