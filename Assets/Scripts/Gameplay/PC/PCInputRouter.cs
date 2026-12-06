using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// PlayerInput を使わずに、PC キャラクターの入力を <see cref="PCControls"/> から読んで渡す。
    /// 生成したゲーム用 PC リグで使う（既存の PC Local Player は PlayerInput の Unity Events を使う）。
    /// 設定画面を開いている間は操作を止める。感度・上下反転・走る/しゃがむの押し方は <see cref="GameSettings"/> に従う。
    /// </summary>
    [RequireComponent(typeof(PCPlayerController))]
    public class PCInputRouter : MonoBehaviour
    {
        [Tooltip("マウスの感度の基準。設定画面の感度（既定 1）を掛ける")]
        [SerializeField] float m_MouseSensitivity = 1f;
        [Tooltip("右スティックの視点の速さの基準。設定画面の感度（既定 1）を掛ける")]
        [SerializeField] float m_StickLookSpeed = 6f;

        PCPlayerController m_Controller;
        PCPlayerPOV m_POV;
        InputAction m_LookMouse, m_LookStick;
        bool m_WasBlocked;
        // 「切り替え」のときの、走る・しゃがむの今の状態
        bool m_RunLatched, m_CrouchLatched, m_WasMoving;

        void Awake()
        {
            m_Controller = GetComponent<PCPlayerController>();
            m_POV = GetComponent<PCPlayerPOV>();
            m_LookMouse = new InputAction("LookMouse", InputActionType.Value, "<Mouse>/delta");
            m_LookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick");
        }

        void OnEnable()
        {
            PCControls.Move.performed += OnMove;
            PCControls.Move.canceled += OnMove;
            PCControls.Jump.performed += OnJump;
            m_LookMouse.Enable(); m_LookStick.Enable();
        }

        void OnDisable()
        {
            PCControls.Move.performed -= OnMove;
            PCControls.Move.canceled -= OnMove;
            PCControls.Jump.performed -= OnJump;
            m_LookMouse.Disable(); m_LookStick.Disable();
        }

        void OnDestroy()
        {
            m_LookMouse.Dispose(); m_LookStick.Dispose();
        }

        /// <summary>相手の接続が切れて、ゲームを止めて待っている間は動けない（見回すことはできる）。</summary>
        public static bool PausedForPartner
        {
            get
            {
                var game = GameManager.Instance;
                return game != null && game.IsSpawned && game.IsPartnerAway;
            }
        }

        /// <summary>移動・ジャンプ・使うなどの操作を受け付けないか（設定画面を開いている・相手を待っている）。</summary>
        public static bool ActionsBlocked => PCSettingsMenu.IsOpen || PausedForPartner;

        void OnMove(InputAction.CallbackContext ctx)
        {
            if (!ActionsBlocked) m_Controller.OnMove(ctx);
        }

        void OnJump(InputAction.CallbackContext ctx)
        {
            if (!ActionsBlocked) m_Controller.OnJump(ctx);
        }

        void Update()
        {
            bool blocked = ActionsBlocked;
            if (blocked != m_WasBlocked)
            {
                m_WasBlocked = blocked;
                // 開いたら止まる。閉じたら、押したままのキーの分から動き直す
                m_Controller.SetMoveInput(blocked ? Vector2.zero : PCControls.Move.ReadValue<Vector2>());
            }
            if (blocked && PCSettingsMenu.IsOpen)
            {
                m_Controller.SetRun(false);
                if (m_POV != null) m_POV.SetLookInput(Vector2.zero);
                return;
            }

            m_Controller.SetRun(!blocked && ReadRun());
            m_Controller.SetCrouch(!blocked && ReadCrouch());
            if (m_POV == null) return;
            // エディタなどでカーソルが外れたら、クリックで戻す
            if (!m_POV.enabled && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                m_POV.enabled = true;

            // エモートのメニューを開いている間は、マウスと右スティックをメニューの選択に使う
            if (PCEmoteWheel.IsOpen)
            {
                m_POV.SetLookInput(Vector2.zero);
                return;
            }

            var look = m_LookMouse.ReadValue<Vector2>() * (m_MouseSensitivity * GameSettings.MouseSensitivity.Value)
                       + m_LookStick.ReadValue<Vector2>() * (m_StickLookSpeed * GameSettings.PadSensitivity.Value * 60f * Time.deltaTime);
            if (GameSettings.InvertY.Value) look.y = -look.y;
            m_POV.SetLookInput(m_POV.enabled ? look : Vector2.zero);
        }

        /// <summary>走るか。設定で「押している間」か「切り替え」（押すたびに切り替え、止まると歩きに戻る）。</summary>
        bool ReadRun()
        {
            if (!GameSettings.RunToggle.Value)
            {
                m_RunLatched = false;
                return PCControls.Run.IsPressed();
            }
            if (PCControls.Run.WasPressedThisFrame()) m_RunLatched = !m_RunLatched;
            // 止まる前に押しておいてから歩き出せるよう、動いていたのが止まったときだけ戻す
            bool moving = PCControls.Move.ReadValue<Vector2>().sqrMagnitude > 0.01f;
            if (m_WasMoving && !moving) m_RunLatched = false;
            m_WasMoving = moving;
            return m_RunLatched;
        }

        /// <summary>しゃがむか。設定で「押している間」か「切り替え」（押すたびに切り替え）。</summary>
        bool ReadCrouch()
        {
            if (!GameSettings.CrouchToggle.Value)
            {
                m_CrouchLatched = false;
                return PCControls.Crouch.IsPressed();
            }
            if (PCControls.Crouch.WasPressedThisFrame()) m_CrouchLatched = !m_CrouchLatched;
            return m_CrouchLatched;
        }
    }
}
