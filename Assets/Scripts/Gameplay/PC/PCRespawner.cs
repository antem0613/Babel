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
            if (fellTooFar || belowWorld || LandedBelowCheckpoint(game, track, y)) Respawn();
        }

        /// <summary>
        /// 今のチェックポイントより下の階層（前の区間の道や地面）に着地したか。
        /// 下の道からは戻れないことがあり、VR もそこへは道を置けないので、チェックポイントへ戻す。
        /// 今の区間に置いた道はチェックポイントより低く置かれることがあるので対象外。
        /// </summary>
        bool LandedBelowCheckpoint(GameManager game, CourseTrack track, float y)
        {
            if (game == null || !game.IsSpawned || game.Rules == null) return false;
            float depth = game.Rules.belowCheckpointRespawnDepth;
            if (depth <= 0f || game.CurrentCheckpoint < 0 || !m_Controller.IsGrounded) return false;

            float checkpointY = track.RespawnPose(game.CurrentCheckpoint, game.Rules).position.y;
            if (y >= checkpointY - depth) return false;

            // 足元が分からないとき（テレポート直後など）は戻さない
            if (!m_Controller.TryGetGround(out var hit)) return false;
            var piece = PlacedPieceInstance.FromCollider(hit.collider);
            return piece == null || piece.Section < game.Section;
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
