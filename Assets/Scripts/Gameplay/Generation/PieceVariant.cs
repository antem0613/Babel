using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>パターン番号を受け取って中身を変える部品（色の入れ替え、にせものの配置など）。</summary>
    public interface IVariantReceiver
    {
        void ApplyVariant(int variant);
    }

    /// <summary>この道のパターン番号（実体を作ったときに付く）。</summary>
    public class PieceVariant : MonoBehaviour
    {
        public int variant;
    }

    /// <summary>
    /// どの端末でも同じ結果になる小さな乱数（xorshift32）。形の生成とパターン番号の抽選に使う
    /// （.NET や Unity の乱数は実装によって結果が変わりうるため使わない）。
    /// </summary>
    public class PieceRng
    {
        uint m_State;

        public PieceRng(int seed)
        {
            // 0 にならないように混ぜる
            unchecked
            {
                uint s = (uint)seed * 2654435761u + 0x9E3779B9u;
                m_State = s == 0 ? 0x6D2B79F5u : s;
            }
            for (int i = 0; i < 4; i++) NextUInt();
        }

        public uint NextUInt()
        {
            uint x = m_State;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            m_State = x;
            return x;
        }

        /// <summary>0 以上 1 未満。</summary>
        public float Value => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>min 以上 max 未満の整数。</summary>
        public int Range(int min, int max) => max <= min ? min : min + (int)(NextUInt() % (uint)(max - min));

        /// <summary>min 以上 max 以下の値。</summary>
        public float Range(float min, float max) => min + (max - min) * Value;

        /// <summary>step 刻みで min 以上 max 以下の値。</summary>
        public float Step(float min, float max, float step)
        {
            int n = Mathf.Max(0, Mathf.FloorToInt((max - min) / step + 1e-4f));
            return min + Range(0, n + 1) * step;
        }

        public bool Chance(float p) => Value < p;

        /// <summary>パターン番号（1 以上）。0 は「パターンなし」なので使わない。</summary>
        public int NextVariant() => 1 + (int)(NextUInt() & 0x7FFFFFFE);
    }
}
