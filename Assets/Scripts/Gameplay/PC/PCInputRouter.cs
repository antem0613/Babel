using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// PlayerInput を使わずに、PC キャラクターの入力をコードで定義して渡す。
    /// 生成したゲーム用 PC リグで使う（既存の PC Local Player は PlayerInput の Unity Events を使う）。
    /// </summary>
    [RequireComponent(typeof(PCPlayerController))]
    public class PCInputRouter : MonoBehaviour
    {
        [SerializeField] float m_MouseSensitivity = 1f;
        [SerializeField] float m_StickLookSpeed = 6f;

        PCPlayerController m_Controller;
        PCPlayerPOV m_POV;
        InputAction m_Move, m_LookMouse, m_LookStick, m_Jump, m_Run, m_Crouch, m_ToggleCursor;

        void Awake()
        {
            m_Controller = GetComponent<PCPlayerController>();
            m_POV = GetComponent<PCPlayerPOV>();

            m_Move = new InputAction("Move", InputActionType.Value);
            m_Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            m_Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            m_Move.AddBinding("<Gamepad>/leftStick");

            m_LookMouse = new InputAction("LookMouse", InputActionType.Value, "<Mouse>/delta");
            m_LookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick");

            m_Jump = new InputAction("Jump", InputActionType.Button);
            m_Jump.AddBinding("<Keyboard>/space");
            m_Jump.AddBinding("<Gamepad>/buttonSouth");

            m_Run = new InputAction("Run", InputActionType.Button);
            m_Run.AddBinding("<Keyboard>/leftShift");
            m_Run.AddBinding("<Keyboard>/rightShift");
            m_Run.AddBinding("<Gamepad>/leftStickPress");

            m_Crouch = new InputAction("Crouch", InputActionType.Button);
            m_Crouch.AddBinding("<Keyboard>/leftCtrl");
            m_Crouch.AddBinding("<Keyboard>/rightCtrl");
            m_Crouch.AddBinding("<Gamepad>/buttonEast");

            m_ToggleCursor = new InputAction("ToggleCursor", InputActionType.Button, "<Keyboard>/escape");
        }

        void OnEnable()
        {
            m_Move.performed += OnMove;
            m_Move.canceled += OnMove;
            m_Jump.performed += OnJump;
            m_ToggleCursor.performed += OnToggleCursor;
            m_Move.Enable(); m_LookMouse.Enable(); m_LookStick.Enable(); m_Jump.Enable(); m_Run.Enable(); m_Crouch.Enable(); m_ToggleCursor.Enable();
        }

        void OnDisable()
        {
            m_Move.performed -= OnMove;
            m_Move.canceled -= OnMove;
            m_Jump.performed -= OnJump;
            m_ToggleCursor.performed -= OnToggleCursor;
            m_Move.Disable(); m_LookMouse.Disable(); m_LookStick.Disable(); m_Jump.Disable(); m_Run.Disable(); m_Crouch.Disable(); m_ToggleCursor.Disable();
        }

        void OnDestroy()
        {
            m_Move.Dispose(); m_LookMouse.Dispose(); m_LookStick.Dispose(); m_Jump.Dispose(); m_Run.Dispose(); m_Crouch.Dispose(); m_ToggleCursor.Dispose();
        }

        void OnMove(InputAction.CallbackContext ctx) => m_Controller.OnMove(ctx);
        void OnJump(InputAction.CallbackContext ctx) => m_Controller.OnJump(ctx);

        void OnToggleCursor(InputAction.CallbackContext ctx)
        {
            // エディタでマウスを取り戻すため。もう一度押すかクリックで戻る
            if (m_POV != null) m_POV.enabled = !m_POV.enabled;
        }

        void Update()
        {
            // 押している間だけ走る
            m_Controller.SetRun(m_Run.IsPressed());
            m_Controller.SetCrouch(m_Crouch.IsPressed());
            if (m_POV == null) return;
            if (!m_POV.enabled && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                m_POV.enabled = true;

            var look = m_LookMouse.ReadValue<Vector2>() * m_MouseSensitivity
                       + m_LookStick.ReadValue<Vector2>() * (m_StickLookSpeed * 60f * Time.deltaTime);
            m_POV.SetLookInput(m_POV.enabled ? look : Vector2.zero);
        }
    }
}
