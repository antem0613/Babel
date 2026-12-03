using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 当たった PC を弾き飛ばすもの（回るバー、下りてくる天井、閉じるシャッター）。
    /// 判定はこのオブジェクトの箱と、操作中の PC の当たり判定（しゃがむと低くなる）の重なりで見るので、
    /// しゃがんだりジャンプしたりしてかわせる。弾く向きは動いている向き（<see cref="PlatformMotion"/> があれば）か、指定の向き。
    /// </summary>
    public class PCKnockback : MonoBehaviour
    {
        [Tooltip("当たり判定の箱（ローカル）")]
        public Vector3 center;
        public Vector3 size = Vector3.one;
        [Tooltip("動いている向きに弾く（親の PlatformMotion を使う）。false なら direction の向き")]
        public bool alongMotion = true;
        [Tooltip("弾く向き（ローカル）。動きから向きが取れないときもこれを使う")]
        public Vector3 direction = Vector3.right;
        [Tooltip("横に弾く速さ（m/s）")]
        [Min(0f)] public float force = 7f;
        [Tooltip("上に弾く速さ（m/s）")]
        [Min(0f)] public float upward = 4f;
        [Tooltip("動いている間だけ弾く（止まっている扉に歩いてぶつかっても弾かない）")]
        public bool onlyWhileMoving = true;

        PlatformMotion m_Motion;
        float m_CooldownUntil;
        Matrix4x4 m_LastPose;
        bool m_HasPose;
        static readonly Collider[] s_Hits = new Collider[8];

        /// <summary>最後に PC を弾いた時刻（テスト用）。</summary>
        public float LastHitTime { get; private set; } = -1f;

        void Awake() => m_Motion = GetComponentInParent<PlatformMotion>();

        void Update()
        {
            var pose = transform.localToWorldMatrix;
            bool moving = !m_HasPose || pose != m_LastPose;
            m_LastPose = pose;
            m_HasPose = true;
            var pc = PCPlayerController.Local;
            if (pc == null || Time.time < m_CooldownUntil) return;
            if (onlyWhileMoving && !moving) return;
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(center), Vector3.Scale(size * 0.5f, transform.lossyScale),
                s_Hits, transform.rotation, ~0, QueryTriggerInteraction.Collide);
            bool hit = false;
            for (int i = 0; i < n; i++)
                if (s_Hits[i] == pc.CharacterController) { hit = true; break; }
            if (!hit) return;

            var dir = Vector3.zero;
            if (alongMotion && m_Motion != null && Time.deltaTime > 0f)
                dir = m_Motion.DeltaAt(pc.transform.position + Vector3.up * 0.9f);
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) dir = transform.TransformDirection(direction);
            dir.y = 0f;
            dir = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector3.right;

            pc.Launch(dir * force + Vector3.up * upward);
            m_CooldownUntil = Time.time + 0.6f;
            LastHitTime = Time.time;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.6f);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
