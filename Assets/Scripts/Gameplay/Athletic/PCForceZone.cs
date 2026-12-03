using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 範囲に入った PC を押し流す（風）。止める信号が on の間は止まる。
    /// PC と風上の間に <see cref="WindBlocker"/> があれば、その PC には風が当たらない（風よけ）。
    /// </summary>
    public class PCForceZone : MonoBehaviour
    {
        static readonly List<PCForceZone> s_All = new();

        [Tooltip("範囲（ローカル）")]
        public Vector3 center = new(0f, 1f, 0f);
        public Vector3 size = new(2f, 2f, 4f);
        [Tooltip("押す速さ（ローカルの向き、m/s）")]
        public Vector3 push = new(-3f, 0f, 0f);
        [Tooltip("on の間は止まる（未設定なら止まらない）")]
        public SignalRef stop = new();
        [Tooltip("しゃがんでいる PC にかかる力の倍率（1 ならしゃがんでも同じ）")]
        [Range(0f, 1f)] public float crouchMultiplier = 1f;
        [Tooltip("風上へこの距離（m）まで風よけを探す")]
        [Min(0.1f)] public float blockerCheckDistance = 3f;
        [Tooltip("風の見た目。止まっている間は隠す")]
        public GameObject[] visuals = new GameObject[0];

        bool? m_LastActive;

        public bool IsActive => !(stop.HasSource && stop.IsOn);

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        void Update()
        {
            bool active = IsActive;
            if (m_LastActive == active) return;
            m_LastActive = active;
            foreach (var v in visuals) if (v != null) v.SetActive(active);
        }

        public bool Contains(Vector3 worldPoint)
        {
            var local = transform.InverseTransformPoint(worldPoint) - center;
            var half = size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        static readonly RaycastHit[] s_Hits = new RaycastHit[8];

        /// <summary>point から風上を見て、風よけがあるか。</summary>
        public bool IsBlocked(Vector3 point)
        {
            var dir = -transform.TransformDirection(push).normalized;
            int n = Physics.RaycastNonAlloc(point, dir, s_Hits, blockerCheckDistance, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
                if (s_Hits[i].collider != null && s_Hits[i].collider.GetComponentInParent<WindBlocker>() != null) return true;
            return false;
        }

        /// <summary>point（PC の体の中心）にかかる押す速さの合計（ワールド、m/s）。crouching ならしゃがみの倍率を掛ける。</summary>
        public static Vector3 TotalAt(Vector3 point, bool crouching = false)
        {
            var sum = Vector3.zero;
            foreach (var z in s_All)
                if (z != null && z.IsActive && z.Contains(point) && !z.IsBlocked(point))
                    sum += z.transform.TransformDirection(z.push) * (crouching ? z.crouchMultiplier : 1f);
            return sum;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.5f, 0.8f, 1f, 0.5f);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
