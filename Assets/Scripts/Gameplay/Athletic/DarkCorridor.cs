using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// くらやみのみちの床（列 × 段のマス目）のうち、どこに床があるかをパターン番号から決める。
    /// 床はジグザグにつながり、ところどころ 1 段ぶんのすきま（跳んで越える）がある。それ以外のマスは穴。
    /// パターン番号が無い（シーンに直接置いた）ときは置いた道の uid から決める。全クライアントでそろう。
    /// </summary>
    public class DarkCorridor : MonoBehaviour, IVariantReceiver
    {
        public int columns = 3;
        [Tooltip("床のマス（段ごとに columns 個ずつ、入口側の段から）")]
        public GameObject[] tiles = new GameObject[0];
        [Range(0f, 1f)] public float sideStepChance = 0.5f;
        [Range(0f, 1f)] public float gapChance = 0.25f;
        [Tooltip("同じ列にまっすぐ続く床の数の上限")]
        public int maxStraight = 2;

        int m_AppliedSeed = int.MinValue;
        bool m_HasVariant;

        public int Rows => columns > 0 ? tiles.Length / columns : 0;

        public void ApplyVariant(int variant)
        {
            m_HasVariant = true;
            Apply(variant);
        }

        void Start()
        {
            if (!m_HasVariant) Apply(UidSeed());
        }

        void Update()
        {
            if (m_HasVariant) return;
            int seed = UidSeed();
            if (seed != m_AppliedSeed) Apply(seed);
        }

        int UidSeed()
        {
            var host = GetComponent<PuzzleHost>();
            return host != null ? host.Uid : 0;
        }

        /// <summary>seed のときに床があるマス（段 × 列）。</summary>
        public bool[,] Layout(int seed)
        {
            int rows = Rows;
            var open = new bool[rows, columns];
            var rng = new PieceRng(unchecked(seed * 48271 + 11));
            int col = rng.Range(0, columns);
            int straight = 0;
            bool lastGap = false;
            for (int r = 0; r < rows; r++)
            {
                // 1 段ぶんのすきま（続けて 2 段は空けない。最初と最後の段は空けない）
                if (!lastGap && r > 0 && r < rows - 1 && rng.Chance(gapChance))
                {
                    lastGap = true;
                    continue;
                }
                lastGap = false;
                open[r, col] = true;
                straight++;
                if (r < rows - 1 && (straight >= maxStraight || rng.Chance(sideStepChance)))
                {
                    int dir = col == 0 ? 1 : col == columns - 1 ? -1 : rng.Chance(0.5f) ? 1 : -1;
                    col += dir;
                    open[r, col] = true;
                    straight = 0;
                }
            }
            return open;
        }

        void Apply(int seed)
        {
            m_AppliedSeed = seed;
            var open = Layout(seed);
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    var t = tiles[r * columns + c];
                    if (t != null) t.SetActive(open[r, c]);
                }
        }
    }
}
