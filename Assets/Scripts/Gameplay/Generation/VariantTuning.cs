using System;
using System.Reflection;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 手作りの道（協力パズルなど）の調整値を、パターン番号から決める。形はそのままで、ボタンの時間・動く速さ・風の強さなどが変わる。
    /// 各項目は「どの部品のどの値を、どの範囲で」変えるか。値は全員の画面で同じパターン番号から同じに決まる。
    /// 難しくなる向きも持たせ、全体として難しい組み合わせなら難易度を 1 上げる（<see cref="PathPieceDefinition.DifficultyOf"/>）。
    /// </summary>
    public class VariantTuning : MonoBehaviour, IVariantReceiver
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("変える部品")]
            public Component target;
            [Tooltip("値の名前（float か Vector3 のフィールド）")]
            public string field;
            [Tooltip("Vector3 のときの成分（0=x, 1=y, 2=z）。float なら -1")]
            public int axis = -1;
            public float min;
            public float max;
            [Tooltip("刻み（0 なら連続）")]
            public float step;
            [Tooltip("値が大きいほど難しいか（小さいほど難しいなら false）")]
            public bool harderWhenHigh = true;
        }

        public Entry[] entries = new Entry[0];

        [Tooltip("全体の難しさ（0〜1）がこれ以上なら難易度を 1 上げる")]
        [Range(0f, 1f)] public float hardThreshold = 0.7f;

        /// <summary>色の入れ替えなど、同じパターン番号を使うほかの部品と偏らないようにずらす値。</summary>
        const int k_Salt = 0x2F6B1D3;

        /// <summary>パターン番号 variant のときの各項目の値（項目の順）。</summary>
        public float[] Values(int variant)
        {
            var rng = new PieceRng(variant ^ k_Salt);
            var values = new float[entries.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                values[i] = e.step > 0f ? rng.Step(e.min, e.max, e.step) : rng.Range(e.min, e.max);
            }
            return values;
        }

        /// <summary>全体の難しさ（0 = いちばん易しい、1 = いちばん難しい）。</summary>
        public float Hardness(int variant)
        {
            if (entries.Length == 0) return 0f;
            var values = Values(variant);
            float sum = 0f;
            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                float t = Mathf.Approximately(e.max, e.min) ? 0.5f : Mathf.InverseLerp(e.min, e.max, values[i]);
                sum += e.harderWhenHigh ? t : 1f - t;
            }
            return sum / entries.Length;
        }

        /// <summary>難易度に足す値（0 か 1）。</summary>
        public int DifficultyOffset(int variant) => Hardness(variant) >= hardThreshold ? 1 : 0;

        public void ApplyVariant(int variant)
        {
            if (variant == 0) return; // 番号の無い道（シーンに直接置いたもの）は作ったときの値のまま
            var values = Values(variant);
            for (int i = 0; i < entries.Length; i++) Set(entries[i], values[i]);
        }

        static void Set(Entry e, float value)
        {
            if (e.target == null || string.IsNullOrEmpty(e.field)) return;
            var f = FindField(e.target.GetType(), e.field);
            if (f == null)
            {
                Debug.LogWarning($"[VariantTuning] {e.target.GetType().Name}.{e.field} が見つからない");
                return;
            }
            if (f.FieldType == typeof(float)) f.SetValue(e.target, value);
            else if (f.FieldType == typeof(Vector3) && e.axis >= 0 && e.axis <= 2)
            {
                var v = (Vector3)f.GetValue(e.target);
                v[e.axis] = value;
                f.SetValue(e.target, v);
            }
        }

        /// <summary>今の値（テスト用）。</summary>
        public static float Get(Entry e)
        {
            var f = e.target != null ? FindField(e.target.GetType(), e.field) : null;
            if (f == null) return float.NaN;
            if (f.FieldType == typeof(float)) return (float)f.GetValue(e.target);
            if (f.FieldType == typeof(Vector3) && e.axis >= 0 && e.axis <= 2) return ((Vector3)f.GetValue(e.target))[e.axis];
            return float.NaN;
        }

        static FieldInfo FindField(Type type, string name)
        {
            for (var t = type; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (f != null) return f;
            }
            return null;
        }
    }
}
