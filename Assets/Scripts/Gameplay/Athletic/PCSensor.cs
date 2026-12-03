using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 触れた PC を道のスタート（<see cref="respawn"/>）へ戻すセンサーの帯。判定は箱と PC の当たり判定の重なり
    /// （しゃがむと低くなる）。このオブジェクトを無効にすればセンサーも止まる（VR の色ボタンで消すとき）。
    /// </summary>
    public class PCSensor : MonoBehaviour
    {
        [Tooltip("判定の箱（ローカル）")]
        public Vector3 center;
        public Vector3 size = new(2f, 0.1f, 0.1f);
        [Tooltip("触れたら戻す場所（足元）")]
        public Transform respawn;

        static readonly Collider[] s_Hits = new Collider[8];

        /// <summary>最後に PC を戻した時刻（テスト用）。</summary>
        public static float LastTripTime { get; private set; } = -1f;

        void Update()
        {
            var pc = PCPlayerController.Local;
            if (pc == null || respawn == null) return;
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(center), Vector3.Scale(size * 0.5f, transform.lossyScale),
                s_Hits, transform.rotation, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                if (s_Hits[i] != pc.CharacterController) continue;
                pc.Teleport(respawn.position, respawn.rotation);
                LastTripTime = Time.time;
                return;
            }
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.1f, 0.1f, 0.8f);
            Gizmos.DrawWireCube(center, size);
        }
    }
}
