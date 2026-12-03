using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 複数の信号を組み合わせる。状態は持たず、入力から毎回計算するので同期不要。
    /// 例: 「赤ボタン AND 感圧板 → 扉」。
    /// </summary>
    public class LogicGate : MonoBehaviour, ISignal
    {
        public enum Operation { And, Or, Xor, Not, Nand }

        public Operation operation = Operation.And;

        [Tooltip("ISignal を実装したコンポーネント（PuzzleElement / LogicGate）")]
        public MonoBehaviour[] inputs = new MonoBehaviour[0];

        int m_Depth; // 循環配線の保険

        public bool IsOn
        {
            get
            {
                if (m_Depth > 8) return false;
                m_Depth++;
                try { return Evaluate(); }
                finally { m_Depth--; }
            }
        }

        bool Evaluate()
        {
            int count = 0, onCount = 0;
            foreach (var mb in inputs)
            {
                if (mb is not ISignal s) continue;
                count++;
                if (s.IsOn) onCount++;
            }
            if (count == 0) return false;
            return operation switch
            {
                Operation.And => onCount == count,
                Operation.Or => onCount > 0,
                Operation.Xor => onCount % 2 == 1,
                Operation.Not => onCount == 0,
                Operation.Nand => onCount != count,
                _ => false,
            };
        }
    }

    /// <summary>信号の参照と反転。出力部品で共通に使う。</summary>
    [System.Serializable]
    public class SignalRef
    {
        [Tooltip("ISignal を実装したコンポーネント。未設定なら常に on。")]
        public MonoBehaviour source;
        public bool invert;

        public bool IsOn
        {
            get
            {
                bool on = source is ISignal s ? s.IsOn : true;
                return invert ? !on : on;
            }
        }

        public bool HasSource => source is ISignal;
    }
}
