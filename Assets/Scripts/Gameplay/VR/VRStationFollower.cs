using Unity.XR.CoreUtils;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 開始時とチェックポイントが更新されたとき、VR プレイヤー（XR Origin）を区間の立ち位置へ瞬間移動させる。
    /// 床の高さは PC プレイヤーの足元（スポーン地点・最後のチェックポイントの復帰位置）に合わせるので、
    /// しゃがむと PC プレイヤーの足元の高さに手が届く。水平の位置と向きは立ち位置のもの。
    /// 酔い対策で連続移動はしない。
    /// </summary>
    public class VRStationFollower : MonoBehaviour
    {
        [Tooltip("床の高さを PC プレイヤーの足元に合わせる。オフなら立ち位置の高さのまま")]
        [SerializeField] bool m_MatchPCFootHeight = true;

        XROrigin m_Origin;
        VRStation m_Current;
        int m_CurrentCheckpoint = int.MinValue;

        void Start()
        {
            m_Origin = GetComponentInParent<XROrigin>();
            if (m_Origin == null) m_Origin = FindFirstObjectByType<XROrigin>();
        }

        void LateUpdate()
        {
            var game = GameManager.Instance;
            if (m_Origin == null || game == null) return;

            // 接続前（Waiting）でも区間 0 の立ち位置に立たせる
            var station = game.IsSpawned ? game.CurrentStation : (game.Track != null ? game.Track.GetStation(0, game.Rules) : null);
            int checkpoint = game.IsSpawned ? game.CurrentCheckpoint : -1;
            if (station == null || (station == m_Current && checkpoint == m_CurrentCheckpoint)) return;
            m_Current = station;
            m_CurrentCheckpoint = checkpoint;

            var pose = station.StandPose;
            if (m_MatchPCFootHeight && game.Track != null)
                pose.position.y = game.Track.FootHeight(checkpoint, game.Rules);
            MoveTo(pose);
        }

        public void MoveTo(Pose pose)
        {
            // 自前の CharacterController があると位置を戻されるので一時的に止める
            var cc = m_Origin.GetComponent<CharacterController>();
            bool ccEnabled = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;

            m_Origin.transform.SetPositionAndRotation(pose.position, pose.rotation);

            // 頭（カメラ）の向きもステーションの正面に合わせる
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
