using Unity.XR.CoreUtils;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤー（XR Origin）をコースの中心（らせんの軸）に立たせる。
    /// 開始時とチェックポイントが更新されたとき、床の高さを PC プレイヤーの足元（スポーン地点・最後のチェックポイントの
    /// 復帰位置）に合わせ、PC プレイヤーのいる方を向かせる。しゃがむと PC プレイヤーの足元の高さに手が届く。
    /// 酔い対策で連続移動はしない。
    /// </summary>
    public class VRCourseFollower : MonoBehaviour
    {
        [Tooltip("床の高さを PC プレイヤーの足元に合わせる。オフなら中心の高さ（スポーンの高さ）のまま")]
        [SerializeField] bool m_MatchPCFootHeight = true;
        [Tooltip("移動したとき、PC プレイヤーの復帰地点の方を向かせる")]
        [SerializeField] bool m_FacePC = true;

        XROrigin m_Origin;
        int m_CurrentCheckpoint = int.MinValue;
        CourseTrack m_Track;

        void Start()
        {
            m_Origin = GetComponentInParent<XROrigin>();
            if (m_Origin == null) m_Origin = FindFirstObjectByType<XROrigin>();
        }

        void LateUpdate()
        {
            var game = GameManager.Instance;
            if (m_Origin == null || game == null || game.Track == null) return;

            // 接続前（Waiting）でもスポーン基準で立たせる
            int checkpoint = game.IsSpawned ? game.CurrentCheckpoint : -1;
            if (game.Track == m_Track && checkpoint == m_CurrentCheckpoint) return;
            m_Track = game.Track;
            m_CurrentCheckpoint = checkpoint;
            MoveTo(PoseFor(game.Track, checkpoint, game.Rules));
        }

        /// <summary>チェックポイント（-1 = スポーン）のときの立ち位置。</summary>
        public Pose PoseFor(CourseTrack track, int checkpoint, GameRules rules)
        {
            var center = track.Center;
            var pc = track.RespawnPoint(checkpoint, rules);
            var position = new Vector3(center.x, m_MatchPCFootHeight ? pc.y : center.y, center.z);
            var look = Vector3.ProjectOnPlane(pc - center, Vector3.up);
            var rotation = m_FacePC && look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(look, Vector3.up) : m_Origin.transform.rotation;
            return new Pose(position, rotation);
        }

        public void MoveTo(Pose pose)
        {
            // 自前の CharacterController があると位置を戻されるので一時的に止める
            var cc = m_Origin.GetComponent<CharacterController>();
            bool ccEnabled = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;

            m_Origin.transform.SetPositionAndRotation(pose.position, pose.rotation);

            // 頭（カメラ）の向きを指定の向きに、頭の真下を指定の位置に合わせる
            if (m_Origin.Camera != null)
            {
                var forward = pose.rotation * Vector3.forward;
                m_Origin.MatchOriginUpCameraForward(Vector3.up, forward);
                var camFloor = m_Origin.Camera.transform.position;
                camFloor.y = pose.position.y;
                m_Origin.transform.position += pose.position - camFloor;
            }

            if (cc != null) cc.enabled = ccEnabled;
        }
    }
}
