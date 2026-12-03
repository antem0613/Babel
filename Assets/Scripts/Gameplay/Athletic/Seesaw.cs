using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// シーソー。PC が乗っている側へ傾く（ローカル X 軸まわり。+Z 側に乗ると +Z 側が下がる）。
    /// 固定の信号が on の間は今の角度のまま止まる（VR が色ボタンで押さえる）。
    /// 板（このオブジェクト）は支点に置き、子に板の見た目と当たり判定を置く。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(PlatformMotion))]
    public class Seesaw : MonoBehaviour
    {
        [Tooltip("傾きの最大（度）")]
        [Range(1f, 40f)] public float maxAngle = 20f;
        [Tooltip("誰も乗っていないときの角度（度）。負なら -Z 側が下がる")]
        public float restAngle = -20f;
        [Tooltip("傾く速さ（度/秒）")]
        [Min(1f)] public float speed = 40f;
        [Tooltip("on の間は今の角度で止まる")]
        public SignalRef hold = new();
        [Tooltip("板の上に乗っているとみなす範囲（ローカル、支点基準）")]
        public Vector3 boardHalfSize = new(1f, 1.2f, 3f);

        float m_Angle;
        Quaternion m_Base;

        public float Angle => m_Angle;
        public bool IsHeld => hold.HasSource && hold.IsOn;

        void Awake()
        {
            m_Base = transform.localRotation;
            m_Angle = restAngle;
            Apply();
        }

        void Update()
        {
            if (!IsHeld)
            {
                float target = restAngle;
                if (TryGetRiderSide(out float side)) target = side > 0f ? maxAngle : -maxAngle;
                m_Angle = Mathf.MoveTowards(m_Angle, target, speed * Time.deltaTime);
            }
            Apply();
        }

        void Apply() => transform.localRotation = m_Base * Quaternion.Euler(m_Angle, 0f, 0f);

        /// <summary>板に乗っている PC が支点の +Z 側（+1）か -Z 側（-1）か。</summary>
        bool TryGetRiderSide(out float side)
        {
            side = 0f;
            foreach (var p in PlacementRules.PCFeetPositions())
            {
                // 板の傾きに沿った座標で見る
                var local = Quaternion.Inverse(transform.rotation) * (p - transform.position);
                if (Mathf.Abs(local.x) > boardHalfSize.x || Mathf.Abs(local.z) > boardHalfSize.z) continue;
                if (local.y < -0.3f || local.y > boardHalfSize.y) continue;
                if (Mathf.Abs(local.z) < 0.3f) continue; // 支点の真上ではどちらにも傾けない
                side = Mathf.Sign(local.z);
                return true;
            }
            return false;
        }
    }
}
