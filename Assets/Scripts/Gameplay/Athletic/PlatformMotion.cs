using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 動く・回る・傾く床の「このフレームの動き」を記録する。上に乗った PC はこれを使って一緒に運ばれる。
    /// 床を動かすコンポーネント（実行順 -50）のあと、PC の操作（実行順 0）の前に記録する。
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public class PlatformMotion : MonoBehaviour
    {
        Matrix4x4 m_Previous;
        Matrix4x4 m_Current;
        bool m_HasPrevious;

        void OnEnable()
        {
            m_Current = transform.localToWorldMatrix;
            m_HasPrevious = false;
        }

        void Update()
        {
            m_Previous = m_Current;
            m_Current = transform.localToWorldMatrix;
            m_HasPrevious = true;
        }

        /// <summary>前のフレームに point にあった点が、このフレームでどれだけ動いたか（ワールド）。</summary>
        public Vector3 DeltaAt(Vector3 point)
        {
            if (!m_HasPrevious) return Vector3.zero;
            var local = m_Previous.inverse.MultiplyPoint3x4(point);
            return m_Current.MultiplyPoint3x4(local) - point;
        }

        /// <summary>このフレームの水平方向の回転量（度）。回る床に乗った PC の向きも回す。</summary>
        public float YawDelta
        {
            get
            {
                if (!m_HasPrevious) return 0f;
                var before = m_Previous.MultiplyVector(Vector3.forward);
                var after = m_Current.MultiplyVector(Vector3.forward);
                before.y = after.y = 0f;
                if (before.sqrMagnitude < 1e-6f || after.sqrMagnitude < 1e-6f) return 0f;
                return Vector3.SignedAngle(before, after, Vector3.up);
            }
        }
    }
}
