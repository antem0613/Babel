using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>信号の状態をランプの色で見せる。</summary>
    public class SignalLamp : MonoBehaviour
    {
        public SignalRef signal = new();
        public Renderer lampRenderer;
        public Color onColor = new Color(0.3f, 1f, 0.4f);
        public Color offColor = new Color(0.25f, 0.25f, 0.25f);

        MaterialPropertyBlock m_Block;
        bool? m_Last;

        /// <summary>色を変えたあとに呼ぶ（次のフレームで塗り直す）。</summary>
        public void Refresh() => m_Last = null;

        void Update()
        {
            if (lampRenderer == null) return;
            bool on = signal.IsOn;
            if (m_Last == on) return;
            m_Last = on;
            m_Block ??= new MaterialPropertyBlock();
            lampRenderer.GetPropertyBlock(m_Block);
            var c = on ? onColor : offColor;
            m_Block.SetColor("_BaseColor", c);
            m_Block.SetColor("_Color", c);
            lampRenderer.SetPropertyBlock(m_Block);
        }
    }
}
