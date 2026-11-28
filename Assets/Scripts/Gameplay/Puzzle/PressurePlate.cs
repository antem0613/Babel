using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC が乗っている間 on。乗っているかは PC のクライアントだけが判定して権限者へ送る
    /// （PC の CharacterController は PC のクライアントにしか無いため）。
    /// </summary>
    public class PressurePlate : PuzzleElement
    {
        [Tooltip("判定範囲（ローカル）。板の上に少し盛った箱にする。")]
        public Vector3 detectCenter = new Vector3(0f, 0.5f, 0f);
        public Vector3 detectSize = new Vector3(1.2f, 1f, 1.2f);

        bool m_LocalPressed;
        float m_ResendTimer;
        static readonly Collider[] s_Hits = new Collider[8];

        void FixedUpdate()
        {
            var pc = PCPlayerController.Local;
            if (pc == null || Store == null || !Store.IsSpawned) return;

            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(detectCenter), Vector3.Scale(detectSize * 0.5f, transform.lossyScale),
                s_Hits, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            bool pressed = false;
            for (int i = 0; i < n; i++)
                if (s_Hits[i].gameObject == pc.gameObject) { pressed = true; break; }

            // 状態が変わったときに送る。取りこぼし対策で、乗っている間は 1 秒ごとに再送する
            m_ResendTimer -= Time.fixedDeltaTime;
            if (pressed != m_LocalPressed || (pressed && m_ResendTimer <= 0f))
            {
                m_LocalPressed = pressed;
                m_ResendTimer = 1f;
                Store.RequestPlate(this, pressed);
            }
        }

        void OnDisable()
        {
            if (m_LocalPressed && Store != null && Store.IsSpawned) Store.RequestPlate(this, false);
            m_LocalPressed = false;
        }

        public override void AuthorityPlate(bool pressed) => AuthoritySetStored(pressed);

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.5f);
            Gizmos.DrawWireCube(detectCenter, detectSize);
        }
    }
}
