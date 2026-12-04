using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// くずれるゆか（生成版）: 長さ・幅・曲がりと、崩れる床の並び・崩れるまでの時間がパターンごとに変わる。
    /// 入口と出口の 1m は崩れない。崩れる床は乗ってから delay 秒で消え、しばらくすると戻る。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Generated/Crumble Road", fileName = "CrumbleRoad")]
    public class CrumbleRoadDefinition : GeneratedPieceDefinition
    {
        [Header("くずれるゆか")]
        public Vector2 lengthRange = new(4f, 10f);
        public Vector2 widthRange = new(1.5f, 2.5f);
        [Tooltip("崩れる床の割合の範囲")]
        public Vector2 densityRange = new(0.3f, 1f);
        [Tooltip("乗ってから崩れるまでの秒数の範囲")]
        public Vector2 delayRange = new(0.6f, 1.6f);
        [Tooltip("床 1 枚の長さ（m）")]
        public float tileLength = 1f;
        public float respawn = 4f;
        [Range(0f, 1f)] public float turnChance = 0.35f;

        protected override void Build(PieceLayout layout, PieceRng rng)
        {
            float width = rng.Step(widthRange.x, widthRange.y, 0.5f);
            float length = rng.Step(lengthRange.x, lengthRange.y, 0.5f);
            float density = rng.Range(densityRange.x, densityRange.y);
            // 床 1 枚を歩いて渡り切る時間より短いと、止まらなくても落ちてしまう
            float walk = abilities != null ? abilities.walkSpeed : 3f;
            float minDelay = tileLength / walk + 0.2f;
            float delay = Mathf.Max(minDelay, Mathf.Round(rng.Range(delayRange.x, delayRange.y) * 10f) / 10f);

            var spine = new PathSpine(layout, width);
            spine.Socket(-0.5f);
            spine.Straight(1f);

            int crumbles = 0;
            spine.tileStyle = () =>
            {
                if (!rng.Chance(density)) return (PartRole.Floor, 0);
                int g = layout.NewGroup(new GroupBehaviour { crumble = true, delay = delay, respawn = respawn });
                crumbles++;
                return (PartRole.Crumble, g);
            };

            float middle = Mathf.Max(tileLength * 2f, length - 2f);
            if (rng.Chance(turnChance))
            {
                float radius = Mathf.Max(3f, width + 1.5f);
                float angle = rng.Chance(0.5f) ? 45f : 90f;
                float arc = radius * angle * Mathf.Deg2Rad;
                float straight = Mathf.Max(tileLength, middle - arc);
                float lead = Mathf.Max(tileLength, Mathf.Round(straight * 0.5f));
                spine.Straight(lead, PartRole.Floor, tileLength);
                spine.Turn(rng.Chance(0.5f) ? angle : -angle, radius);
                spine.Straight(Mathf.Max(tileLength, straight - lead), PartRole.Floor, tileLength);
                layout.tags.Add("turn");
            }
            else
            {
                spine.Straight(middle, PartRole.Floor, tileLength);
                layout.tags.Add("straight");
            }

            spine.tileStyle = null;
            spine.Straight(1f);
            spine.Socket(0.5f);
            spine.Finish();

            // 操作の難しさ: 崩れる床が多いほど・早く崩れるほど・細いほど・曲がるほど上がる（2〜4）
            float ratio = crumbles / Mathf.Max(1f, layout.metrics.length - 2f);
            layout.execution = 1.2f + Mathf.Clamp01(ratio) * 1.4f + Mathf.Clamp01((delayRange.y - delay) / Mathf.Max(0.1f, delayRange.y - delayRange.x)) * 0.6f
                + (width < 2f ? 0.3f : 0f) + layout.metrics.turns * 0.2f;
            layout.coop = 0f;
            layout.tags.Add("crumble");
        }
    }
}
