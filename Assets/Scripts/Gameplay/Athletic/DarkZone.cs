using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 中に入った PC の画面を暗くする区間（くらやみのみち）。<see cref="lit"/> の信号が on の間（VR が色ボタンを押している間）は照らされて見える。
    /// 暗さは PC の画面だけ（PCHud が重ねる）。VR からは中がふつうに見える。
    /// </summary>
    public class DarkZone : MonoBehaviour
    {
        static readonly List<DarkZone> s_All = new();

        [Tooltip("範囲（ローカル）")]
        public Vector3 center = new(0f, 1.2f, 0f);
        public Vector3 size = new(3f, 2.4f, 8f);
        [Tooltip("on の間は照らされる")]
        public SignalRef lit = new();
        [Tooltip("照らされていないときの暗さ（0〜1）")]
        [Range(0f, 1f)] public float darkness = 0.96f;
        [Tooltip("照らされているときに出すもの（ライトなど）")]
        public GameObject[] lights = new GameObject[0];

        bool? m_LastLit;

        public bool IsLit => lit.HasSource && lit.IsOn;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        void Update()
        {
            bool isLit = IsLit;
            if (m_LastLit == isLit) return;
            m_LastLit = isLit;
            foreach (var l in lights) if (l != null) l.SetActive(isLit);
        }

        public bool Contains(Vector3 point)
        {
            var local = transform.InverseTransformPoint(point) - center;
            var half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>point（PC の目の位置）の暗さ（0 なら暗くない）。</summary>
        public static float DarknessAt(Vector3 point)
        {
            float d = 0f;
            foreach (var z in s_All)
                if (z != null && !z.IsLit && z.Contains(point)) d = Mathf.Max(d, z.darkness);
            return d;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 0.2f, 0.4f, 0.6f);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
