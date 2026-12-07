using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC が落ちたら最後に通過したチェックポイント（未通過ならスポーン）へ戻す。ローカルだけで完結する。
    /// </summary>
    [RequireComponent(typeof(PCPlayerController))]
    public class PCRespawner : MonoBehaviour
    {
        [Tooltip("スポーンの高さからこれ以上下に落ちたら必ず復帰 (m)")]
        [SerializeField] float m_KillDepthBelowSpawn = 40f;

        PCPlayerController m_Controller;

        public event System.Action Respawned;

        void Awake() => m_Controller = GetComponent<PCPlayerController>();

        void Update()
        {
            var game = GameManager.Instance;
            var track = game != null ? game.Track : CourseTrack.Instance;
            if (track == null) return;

            float fallLimit = game != null && game.Rules != null ? game.Rules.fallRespawnDistance : 30f;
            float y = transform.position.y;
            bool fellTooFar = y < m_Controller.LastGroundedY - fallLimit;
            bool belowWorld = y < track.SpawnHeight - m_KillDepthBelowSpawn;
            if (fellTooFar || belowWorld) Respawn();
        }

        public void Respawn()
        {
            var game = GameManager.Instance;
            var track = game != null ? game.Track : CourseTrack.Instance;
            if (track == null) return;
            int last = game != null && game.IsSpawned ? game.CurrentCheckpoint : -1;
            var pose = track.RespawnPose(last, game != null ? game.Rules : null);
            m_Controller.Teleport(pose.position, pose.rotation);
            Respawned?.Invoke();
            GameManager.NotifyPCRespawned();
        }
    }
}
