using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// ボイスチャットを「押している間だけ話す」にしたときのキー。
    /// PC は <see cref="PCControls.PushToTalk"/>（既定は T / ゲームパッド LB。設定画面で変えられる）、
    /// VR は左スティックの押し込み（固定）。
    /// </summary>
    public static class PushToTalkInput
    {
        public const string k_VRBinding = "<XRController>{LeftHand}/{Primary2DAxisClick}";
        public const string k_VRLabel = "左スティックの押し込み";

        static InputAction s_VR;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_VR?.Dispose();
            s_VR = null;
        }

        static InputAction VR
        {
            get
            {
                if (s_VR == null)
                {
                    s_VR = new InputAction("PushToTalk (VR)", InputActionType.Button, k_VRBinding);
                    s_VR.Enable();
                }
                return s_VR;
            }
        }

        /// <summary>今のロールの「話す」キーを押しているか。</summary>
        public static bool IsPressed => RoleResolver.IsVR ? VR.IsPressed() : PCControls.PushToTalk.IsPressed();

        /// <summary>画面の案内に出す、今のロールの「話す」キーの名前。</summary>
        public static string Label => RoleResolver.IsVR ? k_VRLabel : PCControls.KeyLabel(PCControls.PushToTalk);
    }
}
