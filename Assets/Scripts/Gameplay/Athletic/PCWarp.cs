using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 2 つの穴を結ぶワープ。どちらかの穴の上に PC の足元が入ると、もう片方の穴の上へ移る。
    /// 移った先の穴からいったん離れるまでは、その穴では移らない（行ったり来たりしないように）。
    /// </summary>
    public class PCWarp : MonoBehaviour
    {
        [Tooltip("2 つの穴の位置（ローカル、足元）")]
        public Vector3 a;
        public Vector3 b;
        [Min(0.1f)] public float radius = 0.6f;

        int m_Blocked = -1; // 移った先の穴（離れるまで使わない）

        /// <summary>最後に PC を移した時刻（テスト用）。</summary>
        public float LastWarpTime { get; private set; } = -1f;

        public Vector3 WorldA => transform.TransformPoint(a);
        public Vector3 WorldB => transform.TransformPoint(b);

        bool Inside(Vector3 feet, Vector3 hole) =>
            new Vector2(feet.x - hole.x, feet.z - hole.z).magnitude <= radius && feet.y > hole.y - 0.3f && feet.y < hole.y + 1.2f;

        void Update()
        {
            var pc = PCPlayerController.Local;
            if (pc == null || pc.IsInCannon || pc.IsOnCable || pc.IsSwinging) return;
            var feet = pc.transform.position;
            var wa = WorldA;
            var wb = WorldB;
            bool inA = Inside(feet, wa), inB = Inside(feet, wb);
            if (m_Blocked == 0 && !inA) m_Blocked = -1;
            if (m_Blocked == 1 && !inB) m_Blocked = -1;
            if (inA && m_Blocked != 0) Warp(pc, wb, 1);
            else if (inB && m_Blocked != 1) Warp(pc, wa, 0);
        }

        void Warp(PCPlayerController pc, Vector3 to, int arrivedAt)
        {
            pc.Teleport(to + Vector3.up * 0.1f, pc.transform.rotation);
            m_Blocked = arrivedAt;
            LastWarpTime = Time.time;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.6f, 0.3f, 1f, 0.8f);
            Gizmos.DrawWireSphere(WorldA, radius);
            Gizmos.DrawWireSphere(WorldB, radius);
            Gizmos.DrawLine(WorldA, WorldB);
        }
    }
}
