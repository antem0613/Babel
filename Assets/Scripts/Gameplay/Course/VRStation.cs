using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤーの立ち位置（区間ごと）。この Transform の位置・Y 回転に XR Origin を合わせる。
    /// <see cref="placementVolume"/> の中にだけ道を置ける。
    /// </summary>
    public class VRStation : MonoBehaviour
    {
        [Tooltip("この区間で道を置ける範囲。トリガーの BoxCollider。")]
        public BoxCollider placementVolume;

        public Pose StandPose => new Pose(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));

        /// <summary>ワールド座標の点が配置範囲内か。範囲が未設定なら常に true。</summary>
        public bool Contains(Vector3 worldPoint)
        {
            if (placementVolume == null) return true;
            var t = placementVolume.transform;
            var local = t.InverseTransformPoint(worldPoint) - placementVolume.center;
            var half = placementVolume.size * 0.5f + Vector3.one * 0.001f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.9f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 1.6f, 0.25f);
            Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 1.6f);
            Gizmos.DrawRay(transform.position + Vector3.up * 1.6f, transform.forward * 0.8f);
            if (placementVolume != null)
            {
                Gizmos.matrix = placementVolume.transform.localToWorldMatrix;
                Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.25f);
                Gizmos.DrawWireCube(placementVolume.center, placementVolume.size);
            }
        }
    }
}
