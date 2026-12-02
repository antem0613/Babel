using System;
using TMPro;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 実行時に作る見た目（プレビュー、カプセル、HUD）の素材と色。GameManager のインスペクターで調整する。
    /// ビルドに含めるため、シェーダーを Shader.Find せずマテリアルを参照で持つ。
    /// </summary>
    [Serializable]
    public class VisualSettings
    {
        [Tooltip("半透明のマテリアル。色は MaterialPropertyBlock で変える。")]
        public Material transparent;
        [Tooltip("不透明のマテリアル（カプセル内のミニチュア等）")]
        public Material opaque;
        public TMP_FontAsset font;

        public Color ghostValid = new Color(1f, 1f, 1f, 0.45f);
        public Color ghostInvalid = new Color(1f, 0.2f, 0.2f, 0.45f);
        public Color destroyTarget = new Color(1f, 0.15f, 0.1f, 0.35f);
        [Tooltip("配置中に出す補助のマス目の色")]
        public Color gridColor = new Color(1f, 1f, 1f, 0.35f);
        public Color capsuleEmpty = new Color(1f, 1f, 1f, 0.08f);
        public float capsuleAlpha = 0.25f;

        static VisualSettings s_Fallback;

        [NonSerialized] Material m_TransparentFront, m_GridLines;

        /// <summary>
        /// 手前に描く半透明（配置プレビュー用）。奥行きを書き込み、<see cref="GridLines"/> より先に描くので、
        /// 補助のマス目がプレビューに重なってもプレビューの上には線が出ない。
        /// </summary>
        public Material TransparentFront => m_TransparentFront != null ? m_TransparentFront
            : (m_TransparentFront = Variant("Transparent Front (runtime)", zWrite: true, queueOffset: -10, cullOff: false));

        /// <summary>補助のマス目の線。半透明のあとに描き、奥行きを書き込まない。縦の面もどちらからでも見えるよう両面。</summary>
        public Material GridLines => m_GridLines != null ? m_GridLines
            : (m_GridLines = Variant("Grid Lines (runtime)", zWrite: false, queueOffset: 10, cullOff: true));

        Material Variant(string name, bool zWrite, int queueOffset, bool cullOff)
        {
            var m = new Material(Transparent) { name = name, hideFlags = HideFlags.DontSave };
            m.SetFloat("_ZWrite", zWrite ? 1f : 0f);
            if (cullOff) m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + queueOffset;
            return m;
        }

        /// <summary>シーンの GameManager から引く。無ければ既定値（エディタ用の保険）。</summary>
        public static VisualSettings Current
        {
            get
            {
                var gm = GameManager.Instance;
                if (gm != null && gm.Visuals != null) return gm.Visuals;
                return s_Fallback ??= new VisualSettings();
            }
        }

        public Material Transparent => transparent != null ? transparent : (transparent = CreateTransparentFallback());
        public Material Opaque => opaque != null ? opaque : (opaque = CreateOpaqueFallback());

        static Material CreateTransparentFallback()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = "Transparent (runtime)", hideFlags = HideFlags.DontSave };
            MakeTransparent(m);
            return m;
        }

        static Material CreateOpaqueFallback()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return new Material(shader) { name = "Opaque (runtime)", hideFlags = HideFlags.DontSave };
        }

        /// <summary>URP の Lit/Unlit マテリアルを半透明に設定する。エディタの素材生成でも使う。</summary>
        public static void MakeTransparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
        }
    }
}
