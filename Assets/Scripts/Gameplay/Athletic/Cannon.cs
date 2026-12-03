using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 大砲。PC が「使う」と砲身に入り、少し待つと砲口から放物線を描いて飛び出す。
    /// 角度と速さはインスペクターで変えられ、砲身の見た目もその角度に向く。
    /// 飛ぶのは PC のクライアントだけで、ほかのクライアントにはネットワーク上の PC アバターとして見える。
    /// </summary>
    public class Cannon : MonoBehaviour, IInteractable
    {
        [Tooltip("撃ち出す角度（水平からの度）")]
        [Range(10f, 80f)] public float angle = 45f;
        [Tooltip("撃ち出す速さ（m/s）。45° で 13.4 なら約 12m 先・3m 上まで飛ぶ")]
        [Min(1f)] public float launchSpeed = 13.4f;
        [Tooltip("入ってから撃ち出すまでの秒数")]
        [Min(0f)] public float delay = 0.8f;
        [Tooltip("砲身（ここを角度に合わせて回す）。原点が砲尾、+Z が砲口の向き")]
        public Transform barrel;
        [Tooltip("砲身の長さ（m）")]
        [Min(0.5f)] public float barrelLength = 2.5f;

        public string Prompt => "大砲に入る";
        public bool CanInteract => PCPlayerController.Local != null && !PCPlayerController.Local.IsInCannon;

        public void Interact()
        {
            var pc = PCPlayerController.Local;
            if (pc != null) pc.EnterCannon(this);
        }

        /// <summary>撃ち出す向き（ワールド）。</summary>
        public Vector3 Direction => transform.rotation * Quaternion.Euler(-angle, 0f, 0f) * Vector3.forward;

        Vector3 Breech => barrel != null ? barrel.position : transform.position;

        /// <summary>入って待つ位置（体の中心、ワールド）。</summary>
        public Vector3 LoadPoint => Breech + Direction * (barrelLength * 0.4f);

        /// <summary>撃ち出す位置（体の中心、ワールド）。</summary>
        public Vector3 MuzzlePoint => Breech + Direction * (barrelLength + 0.6f);

        public Vector3 LaunchVelocity => Direction * launchSpeed;

        void Awake() => ApplyAngle();
        void OnValidate() => ApplyAngle();

        void ApplyAngle()
        {
            if (barrel != null) barrel.localRotation = Quaternion.Euler(-angle, 0f, 0f);
        }
    }
}
