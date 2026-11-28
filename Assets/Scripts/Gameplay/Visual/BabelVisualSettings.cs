using TMPro;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 実行時に作る見た目（プレビュー、カプセル、HUD）で使う素材。
    /// ビルドに含めるため、シェーダーを Shader.Find せずアセットで参照する。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Visual Settings", fileName = "BabelVisualSettings")]
    public class BabelVisualSettings : ScriptableObject
    {
        [Tooltip("半透明のマテリアル。色は MaterialPropertyBlock で変える。")]
        public Material transparent;
        [Tooltip("不透明のマテリアル（カプセル内のミニチュア等）")]
        public Material opaque;
        public TMP_FontAsset font;

        public Color ghostValid = new Color(1f, 1f, 1f, 0.45f);
        public Color ghostInvalid = new Color(1f, 0.2f, 0.2f, 0.45f);
        public Color destroyTarget = new Color(1f, 0.15f, 0.1f, 0.35f);
        public Color capsuleEmpty = new Color(1f, 1f, 1f, 0.08f);
        public float capsuleAlpha = 0.25f;

        static BabelVisualSettings s_Fallback;

        /// <summary>シーンのゲームマネージャーから引く。無ければ実行時に作る（エディタ用の保険）。</summary>
        public static BabelVisualSettings Current
        {
            get
            {
                var gm = BabelGameManager.Instance;
                if (gm != null && gm.Visuals != null) return gm.Visuals;
                if (s_Fallback == null)
                {
                    s_Fallback = CreateInstance<BabelVisualSettings>();
                    s_Fallback.hideFlags = HideFlags.DontSave;
                }
                return s_Fallback;
            }
        }

        public Material Transparent => transparent != null ? transparent : (transparent = CreateTransparentFallback());
        public Material Opaque => opaque != null ? opaque : (opaque = CreateOpaqueFallback());

        static Material CreateTransparentFallback()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
            var m = new Material(shader) { name = "Babel Transparent (runtime)", hideFlags = HideFlags.DontSave };
            MakeTransparent(m);
            return m;
        }

        static Material CreateOpaqueFallback()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return new Material(shader) { name = "Babel Opaque (runtime)", hideFlags = HideFlags.DontSave };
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
