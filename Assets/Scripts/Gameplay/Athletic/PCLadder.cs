using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// はしご。範囲の中で前へ進む入力をしている間、PC は重力を受けずに上へ登る。上まで登ると上の足場へ出られる。
    /// </summary>
    public class PCLadder : MonoBehaviour
    {
        static readonly List<PCLadder> s_All = new();

        [Tooltip("登れる範囲（ローカル）。はしごの前面に、上の足場より少し高くまで取る")]
        public Vector3 center = new(0f, 2f, -0.4f);
        public Vector3 size = new(1.6f, 4.6f, 0.8f);
        [Tooltip("登る速さ（m/s）")]
        [Min(0.1f)] public float climbSpeed = 2.5f;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        public bool Contains(Vector3 worldPoint)
        {
            var local = transform.InverseTransformPoint(worldPoint) - center;
            var half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>point（PC の体の中心）が入っているはしご。無ければ null。</summary>
        public static PCLadder Find(Vector3 point)
        {
            foreach (var l in s_All)
                if (l != null && l.Contains(point)) return l;
            return null;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.6f, 1f, 0.4f, 0.5f);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
