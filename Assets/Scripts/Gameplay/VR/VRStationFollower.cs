using Unity.XR.CoreUtils;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 区間が変わったら、VR プレイヤー（XR Origin）を区間の立ち位置へ瞬間移動させる。
    /// 酔い対策で連続移動はしない。
    /// </summary>
    public class VRStationFollower : MonoBehaviour
    {
        XROrigin m_Origin;
        VRStation m_Current;

        void Start()
        {
            m_Origin = GetComponentInParent<XROrigin>();
            if (m_Origin == null) m_Origin = FindFirstObjectByType<XROrigin>();
        }

        void LateUpdate()
        {
            var game = BabelGameManager.Instance;
            if (m_Origin == null || game == null) return;

            // 接続前（Waiting）でも区間 0 の立ち位置に立たせる
            var station = game.IsSpawned ? game.CurrentStation : (game.Track != null ? game.Track.GetStation(0, game.Config) : null);
            if (station == null || station == m_Current) return;
            m_Current = station;
            MoveTo(station.StandPose);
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
