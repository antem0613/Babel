using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 動く床。
    /// <list type="bullet">
    /// <item>PingPong: 2 点間を往復。位置はネットワーク時刻から計算するので各クライアントでほぼ一致する。信号を付けると on の間だけ動き、off で始点に戻る。</item>
    /// <item>HoldToEnd: 信号が on の間は終点へ、off で始点へ一定速度で動く（エレベーター）。</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MovingPlatform : MonoBehaviour
    {
        public enum Mode { PingPong, HoldToEnd }

        public Mode mode = Mode.PingPong;
        public SignalRef signal = new();
        [Tooltip("始点からの移動量（ローカル）")]
        public Vector3 travel = new Vector3(0f, 0f, 4f);
        [Tooltip("PingPong の往復周期 (秒)")]
        [Min(0.5f)] public float period = 4f;
        [Tooltip("HoldToEnd の速さ、PingPong で off のとき始点へ戻る速さ (m/s)")]
        public float speed = 2f;
        [Tooltip("PingPong の往復のずらし（0〜1 周期）。同じ周期の床を順番に動かすのに使う")]
        [Range(0f, 1f)] public float phase;

        Vector3 m_StartLocal;
        bool m_Initialized;

        /// <summary>このフレームの移動量（ワールド）。上に乗っている PC が使う。</summary>
        public Vector3 FrameDelta { get; private set; }

        void Awake()
        {
            m_StartLocal = transform.localPosition;
            m_Initialized = true;
        }

        static double Now
        {
            get
            {
                var nm = Unity.Netcode.NetworkManager.Singleton;
                return nm != null && nm.IsListening ? nm.ServerTime.Time : Time.timeAsDouble;
            }
        }

        void Update()
        {
            if (!m_Initialized) return;
            var before = transform.position;
            bool on = signal.IsOn;

            if (mode == Mode.PingPong && on)
            {
                // 0→1→0 を period 秒で往復（滑らかに）
                double phase = ((Now / period) + this.phase) % 1.0;
                float t = 0.5f - 0.5f * Mathf.Cos((float)(phase * 2.0 * Mathf.PI));
                var target = m_StartLocal + travel * t;
                // 信号で動き始めたときに瞬間移動しないよう、離れていれば寄せる
                transform.localPosition = signal.HasSource
                    ? Vector3.MoveTowards(transform.localPosition, target, Mathf.Max(speed, travel.magnitude * 2f / period * 2f) * Time.deltaTime)
                    : target;
            }
            else
            {
                var target = mode == Mode.HoldToEnd && on ? m_StartLocal + travel : m_StartLocal;
                transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, speed * Time.deltaTime);
            }
            FrameDelta = transform.position - before;
        }

        void OnDrawGizmosSelected()
        {
            var start = Application.isPlaying && transform.parent != null ? transform.parent.TransformPoint(m_StartLocal) : transform.position;
            var end = start + (transform.parent != null ? transform.parent.TransformVector(travel) : travel);
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawWireSphere(end, 0.15f);
        }
    }
}
