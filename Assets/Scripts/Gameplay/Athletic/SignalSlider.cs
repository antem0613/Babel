using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 信号が on の間だけ終点へ向かって動き、off の間は止まる（または始点へ戻る）もの。
    /// 風のみちの風よけで使う: VR が色ボタンを押している間だけ奥へ動くので、押したり離したりして PC の横に合わせる。
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class SignalSlider : MonoBehaviour
    {
        public SignalRef signal = new();
        [Tooltip("始点からの移動量（ローカル）")]
        public Vector3 travel = new(0f, 0f, 4.5f);
        [Tooltip("on の間に終点へ向かう速さ（m/s）")]
        [Min(0.1f)] public float speed = 2f;
        [Tooltip("off の間に始点へ戻る速さ（m/s）。0 ならその場で止まる")]
        [Min(0f)] public float returnSpeed;
        [Tooltip("終点に着いたあと、off にしたら始点まで一気に戻す（次の PC のために）")]
        public bool resetAtEnd = true;

        Vector3 m_Start;
        bool m_Returning;

        /// <summary>始点から終点までの位置（0〜1）。</summary>
        public float Progress { get; private set; }

        void Awake() => m_Start = transform.localPosition;

        void Update()
        {
            float length = travel.magnitude;
            if (length < 1e-4f) return;
            bool on = signal.IsOn;
            if (on) m_Returning = false;
            else if (resetAtEnd && Progress >= 0.999f) m_Returning = true;

            float rate;
            if (on) rate = speed;
            else if (m_Returning) rate = -Mathf.Max(returnSpeed, speed * 2f);
            else rate = -returnSpeed;

            Progress = Mathf.Clamp01(Progress + rate * Time.deltaTime / length);
            if (Progress <= 0f) m_Returning = false;
            transform.localPosition = m_Start + travel * Progress;
        }
    }
}
