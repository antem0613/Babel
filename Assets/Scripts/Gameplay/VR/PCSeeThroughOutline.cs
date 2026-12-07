using HighlightPlus;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤーの画面でだけ、PC プレイヤーが壁や道に隠れたときに輪郭を表示する（Highlight Plus の透視表示）。
    /// PC Network Player に付ける。見えているときは何も描かない。
    /// URP のレンダラーに Highlight Plus の Renderer Feature が入っている必要がある。
    /// </summary>
    public class PCSeeThroughOutline : MonoBehaviour
    {
        [Tooltip("隠れているときの輪郭の色")]
        [SerializeField] Color m_Color = new(0.3f, 0.9f, 1f, 1f);
        [Tooltip("輪郭の太さ")]
        [Range(0.05f, 2f)] [SerializeField] float m_Width = 0.6f;
        [Tooltip("輪郭の内側を薄く塗る濃さ（0 で輪郭だけ）")]
        [Range(0f, 1f)] [SerializeField] float m_FillAlpha = 0.15f;

        HighlightEffect m_Effect;

        void Start()
        {
            m_Effect = GetComponent<HighlightEffect>();
            if (m_Effect == null) m_Effect = gameObject.AddComponent<HighlightEffect>();
            Apply();
            RoleResolver.RoleChanged += OnRoleChanged;
        }

        void OnDestroy() => RoleResolver.RoleChanged -= OnRoleChanged;

        void OnRoleChanged(PlayerRole role) => Apply();

        void OnValidate()
        {
            if (m_Effect != null) Apply();
        }

        void Apply()
        {
            m_Effect.effectGroup = TargetOptions.Children;
            m_Effect.outline = 0f;
            m_Effect.glow = 0f;
            m_Effect.overlay = 0f;
            m_Effect.innerGlow = 0f;
            m_Effect.seeThrough = SeeThroughMode.AlwaysWhenOccluded;
            m_Effect.seeThroughIntensity = 1f;
            m_Effect.seeThroughTintColor = m_Color;
            m_Effect.seeThroughTintAlpha = m_FillAlpha;
            m_Effect.seeThroughBorder = 1f;
            m_Effect.seeThroughBorderColor = m_Color;
            m_Effect.seeThroughBorderWidth = m_Width;
            m_Effect.seeThroughBorderOnly = m_FillAlpha <= 0f;
            // VR のクライアントでだけ描く（PC 本人の画面では不要）
            m_Effect.enabled = RoleResolver.IsVR;
            m_Effect.Refresh();
        }
    }
}
