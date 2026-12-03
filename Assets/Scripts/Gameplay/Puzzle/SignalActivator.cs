using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>信号が on の間だけオブジェクトを出す（色ブロック、橋など）。</summary>
    public class SignalActivator : MonoBehaviour
    {
        public SignalRef signal = new();
        [Tooltip("on のとき有効にするもの")]
        public GameObject[] targets = new GameObject[0];
        [Tooltip("off のときに半透明で残す見た目（任意）")]
        public GameObject[] offVisuals = new GameObject[0];

        bool? m_Last;

        void Update()
        {
            bool on = signal.IsOn;
            if (m_Last == on) return;
            m_Last = on;
            foreach (var t in targets) if (t != null) t.SetActive(on);
            foreach (var t in offVisuals) if (t != null) t.SetActive(!on);
        }
    }
}
