using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 一定の速さで始点から終点まで動き、終点に着いたら始点に戻って繰り返す（センサーのレーザーが前から迫ってくる動き）。
    /// 位置はネットワーク時刻から計算するので、各クライアントでそろう。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class LaserSweep : MonoBehaviour
    {
        [Tooltip("始点から終点までの移動（親のローカル）")]
        public Vector3 travel = new(0f, 0f, -5f);
        [Tooltip("始点から終点まで動く秒数")]
        [Min(0.2f)] public float period = 3f;
        [Tooltip("ずらし（0〜1）")]
        [Range(0f, 1f)] public float phase;

        Vector3 m_Start;

        /// <summary>始点から終点までの進み具合（0〜1）。</summary>
        public float Progress { get; private set; }

        void Awake() => m_Start = transform.localPosition;

        void Update()
        {
            Progress = (float)((NetClock.Now / period + phase) % 1.0);
            transform.localPosition = m_Start + travel * Progress;
        }
    }
}
