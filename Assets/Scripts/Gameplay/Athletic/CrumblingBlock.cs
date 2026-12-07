using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC が乗るとしばらくして崩れ（当たり判定と見た目が消える）床。崩れた床は PC がリスポーンしたときに元に戻る
    /// （<see cref="GameManager.PCRespawned"/>。全クライアントに届く）。
    /// 乗っているかは各クライアントが PC の位置（自分の PC かネットワーク上の PC アバター）から判定するので、同期は要らない。
    /// </summary>
    public class CrumblingBlock : MonoBehaviour
    {
        [Tooltip("乗ってから崩れるまでの秒数")]
        [Min(0.05f)] public float delay = 1.5f;
        [Tooltip("崩れる前に揺れる大きさ（m）")]
        public float shake = 0.05f;

        Collider[] m_Colliders;
        Renderer[] m_Renderers;
        Transform m_Visual;
        Vector3 m_VisualBase;
        float m_StoodTime = -1f;
        float m_GoneAt = -1f;

        /// <summary>崩れて消えている間 true。</summary>
        public bool IsGone => m_GoneAt >= 0f;
        /// <summary>崩れ始めている（誰かが乗った）か。</summary>
        public bool IsCrumbling => m_StoodTime >= 0f;

        void Awake()
        {
            m_Colliders = GetComponentsInChildren<Collider>(true);
            // ロールごとに見え方が決まっているもの（うそのみちの印など）は、戻るときに勝手に見せない
            m_Renderers = System.Array.FindAll(GetComponentsInChildren<Renderer>(true), r => r.GetComponentInParent<RoleVisibility>() == null);
            m_Visual = m_Renderers.Length > 0 ? m_Renderers[0].transform : null;
            if (m_Visual != null) m_VisualBase = m_Visual.localPosition;
        }

        void OnEnable() => GameManager.PCRespawned += Restore;
        void OnDisable() => GameManager.PCRespawned -= Restore;

        /// <summary>崩れた床・崩れかけの床を元に戻す（PC がリスポーンしたとき）。</summary>
        public void Restore()
        {
            if (IsGone || IsCrumbling) SetSolid(true);
        }

        void Update()
        {
            if (IsGone) return;

            if (m_StoodTime < 0f)
            {
                if (AnyPCOnTop()) m_StoodTime = Time.time;
                return;
            }

            float elapsed = Time.time - m_StoodTime;
            if (m_Visual != null && shake > 0f)
                m_Visual.localPosition = m_VisualBase + new Vector3(Mathf.Sin(elapsed * 60f), 0f, Mathf.Cos(elapsed * 53f)) * shake * Mathf.Clamp01(elapsed / delay);
            if (elapsed >= delay) SetSolid(false);
        }

        readonly System.Collections.Generic.List<GameObject> m_HiddenMarks = new();

        void SetSolid(bool solid)
        {
            foreach (var c in m_Colliders) if (c != null) c.enabled = solid;
            foreach (var r in m_Renderers) if (r != null) r.enabled = solid;
            // ロールごとの印（RoleVisibility）は、消えている間だけ隠し、戻ったら元どおり出す
            if (!solid)
            {
                m_HiddenMarks.Clear();
                foreach (var v in GetComponentsInChildren<RoleVisibility>())
                {
                    m_HiddenMarks.Add(v.gameObject);
                    v.gameObject.SetActive(false);
                }
            }
            else
            {
                foreach (var go in m_HiddenMarks) if (go != null) go.SetActive(true);
                m_HiddenMarks.Clear();
            }
            if (m_Visual != null) m_Visual.localPosition = m_VisualBase;
            m_GoneAt = solid ? -1f : Time.time;
            m_StoodTime = -1f;
        }

        Bounds WorldBounds()
        {
            var b = new Bounds(transform.position, Vector3.zero);
            bool first = true;
            foreach (var c in m_Colliders)
            {
                if (c == null) continue;
                if (first) { b = c.bounds; first = false; }
                else b.Encapsulate(c.bounds);
            }
            return b;
        }

        bool AnyPCOnTop()
        {
            var b = WorldBounds();
            foreach (var p in PlacementRules.PCFeetPositions())
            {
                // 足元が上面のすぐ上にあり、水平に上面の範囲（体の半径ぶん広げる）に入っている
                if (p.y < b.max.y - 0.1f || p.y > b.max.y + 0.35f) continue;
                if (p.x < b.min.x - 0.3f || p.x > b.max.x + 0.3f || p.z < b.min.z - 0.3f || p.z > b.max.z + 0.3f) continue;
                return true;
            }
            return false;
        }
    }
}
