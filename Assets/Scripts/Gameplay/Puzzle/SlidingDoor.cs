using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>信号が on で開く扉。開くと openOffset だけ移動する。</summary>
    public class SlidingDoor : MonoBehaviour
    {
        public SignalRef signal = new();
        public Vector3 openOffset = new Vector3(0f, 3f, 0f);
        public float speed = 3f;

        Vector3 m_ClosedLocal;

        void Awake() => m_ClosedLocal = transform.localPosition;

        void Update()
        {
            var target = signal.IsOn ? m_ClosedLocal + openOffset : m_ClosedLocal;
            transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, speed * Time.deltaTime);
        }
    }
}
