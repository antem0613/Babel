using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR プレイヤーの立ち位置（区間ごと）。この Transform の位置・Y 回転に XR Origin を合わせる。
    /// 道はどこにでも置ける（<see cref="placementVolume"/> は置き場所の目安で、制限はしない）。
    /// </summary>
    public class VRStation : MonoBehaviour
    {
        [Tooltip("この区間で道を置く場所の目安（トリガーの BoxCollider）。置ける場所は制限しない。テストの置き場所にも使う")]
        public BoxCollider placementVolume;

        public Pose StandPose => new Pose(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));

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
