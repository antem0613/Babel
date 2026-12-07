using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 決まったロールの画面にだけ見せる（当たり判定はそのまま）。みえないゆか（VR にだけ見える）や、
    /// うそのみちの印（VR にだけ見える）に使う。配置プレビュー・ミニチュアでは関係なく見える（スクリプトが外されるため）。
    /// </summary>
    public class RoleVisibility : MonoBehaviour
    {
        [Tooltip("このロールの画面にだけ見せる")]
        public PlayerRole visibleTo = PlayerRole.VR;

        Renderer[] m_Renderers;

        void Awake() => m_Renderers = GetComponentsInChildren<Renderer>(true);

        void OnEnable()
        {
            RoleResolver.RoleChanged += Apply;
            Apply(RoleResolver.Current);
        }

        void OnDisable() => RoleResolver.RoleChanged -= Apply;

        /// <summary>role の画面での見え方にする（テストからも呼ぶ）。</summary>
        public void Apply(PlayerRole role)
        {
            if (m_Renderers == null) m_Renderers = GetComponentsInChildren<Renderer>(true);
            bool visible = role == visibleTo;
            foreach (var r in m_Renderers) if (r != null) r.enabled = visible;
        }

        public bool IsVisible => m_Renderers != null && m_Renderers.Length > 0 && m_Renderers[0].enabled;
    }
}
