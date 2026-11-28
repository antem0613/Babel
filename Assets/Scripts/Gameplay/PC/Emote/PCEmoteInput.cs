using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// エモートの入力（1〜4 キー / 十字キー）と、再生中の三人称カメラ。PC のローカルリグに付ける。
    /// 一人称だと自分のエモートが見えないので、再生中だけカメラを後ろへ引く。
    /// </summary>
    [RequireComponent(typeof(PCPlayerController))]
    public class PCEmoteInput : MonoBehaviour
    {
        [SerializeField] Vector3 m_ThirdPersonOffset = new Vector3(0f, 0.6f, -2.6f);
        [SerializeField] float m_CameraLerp = 8f;
        [Tooltip("再生中に移動キーを押したらエモートを止める")]
        [SerializeField] bool m_CancelOnMove = true;

        static readonly string[][] k_Bindings =
        {
            new[] { "<Keyboard>/1", "<Gamepad>/dpad/up" },
            new[] { "<Keyboard>/2", "<Gamepad>/dpad/right" },
            new[] { "<Keyboard>/3", "<Gamepad>/dpad/down" },
            new[] { "<Keyboard>/4", "<Gamepad>/dpad/left" },
        };

        PCPlayerController m_Controller;
        InputAction[] m_Actions;
        InputAction m_MoveProbe;
        Transform m_Camera;
        Vector3 m_CameraHomeLocal;
        Quaternion m_CameraHomeRot;
        bool m_HomeCaptured;
        bool m_ThirdPerson;
        PCEmoteController m_Bound;

        public bool IsEmoting => m_ThirdPerson;

        void Awake()
        {
            m_Controller = GetComponent<PCPlayerController>();
            m_Actions = new InputAction[k_Bindings.Length];
            for (int i = 0; i < k_Bindings.Length; i++)
            {
                int index = i;
                var a = new InputAction($"Emote{i + 1}", InputActionType.Button);
                foreach (var b in k_Bindings[i]) a.AddBinding(b);
                a.performed += _ => Trigger(index);
                m_Actions[i] = a;
            }
            m_MoveProbe = new InputAction("EmoteMoveProbe", InputActionType.Button);
            foreach (var key in new[] { "w", "a", "s", "d", "space" }) m_MoveProbe.AddBinding($"<Keyboard>/{key}");
            m_MoveProbe.AddBinding("<Gamepad>/leftStick");
            m_MoveProbe.AddBinding("<Gamepad>/buttonSouth");
        }

        void OnEnable()
        {
            foreach (var a in m_Actions) a.Enable();
            m_MoveProbe.Enable();
        }

        void OnDisable()
        {
            foreach (var a in m_Actions) a.Disable();
            m_MoveProbe.Disable();
            SetThirdPerson(false);
        }

        void OnDestroy()
        {
            foreach (var a in m_Actions) a.Dispose();
            m_MoveProbe.Dispose();
            Bind(null);
        }

        void Trigger(int index)
        {
            var emote = PCEmoteController.Local;
            if (emote != null) emote.Request(index);
        }

        void Bind(PCEmoteController controller)
        {
            if (m_Bound == controller) return;
            if (m_Bound != null)
            {
                m_Bound.EmoteStarted -= OnStarted;
                m_Bound.EmoteEnded -= OnEnded;
            }
            m_Bound = controller;
            if (m_Bound != null)
            {
                m_Bound.EmoteStarted += OnStarted;
                m_Bound.EmoteEnded += OnEnded;
            }
        }

        void OnStarted(int index, float duration)
        {
            SetThirdPerson(true);
        }

        void OnEnded() => SetThirdPerson(false);

        void SetThirdPerson(bool on)
        {
            if (m_Camera == null && m_Controller != null && m_Controller.TargetCamera != null)
                m_Camera = m_Controller.TargetCamera.transform;
            if (m_Camera == null) return;
            if (!m_HomeCaptured)
            {
                m_CameraHomeLocal = m_Camera.localPosition;
                m_CameraHomeRot = m_Camera.localRotation;
                m_HomeCaptured = true;
            }
            m_ThirdPerson = on;
            if (m_Controller != null) m_Controller.canMove = !on || m_CancelOnMove;
        }

        void Update()
        {
            Bind(PCEmoteController.Local);

            // 動き始めたらエモートを止める
            if (m_ThirdPerson && m_CancelOnMove && m_MoveProbe.IsPressed() && m_Bound != null)
                m_Bound.RequestStop();
        }

        void LateUpdate()
        {
            if (m_Camera == null || !m_HomeCaptured) return;
            float k = 1f - Mathf.Exp(-m_CameraLerp * Time.deltaTime);
            if (m_ThirdPerson)
            {
                // 体の後ろ上から体を見る
                var parent = m_Camera.parent;
                var pivotWorld = transform.position + Vector3.up * 1.4f;
                var desiredWorld = transform.TransformPoint(m_ThirdPersonOffset + Vector3.up * 1.4f);
                var desiredLocal = parent != null ? parent.InverseTransformPoint(desiredWorld) : desiredWorld;
                m_Camera.localPosition = Vector3.Lerp(m_Camera.localPosition, desiredLocal, k);
                var look = Quaternion.LookRotation(pivotWorld - m_Camera.position, Vector3.up);
                m_Camera.rotation = Quaternion.Slerp(m_Camera.rotation, look, k);
            }
            else
            {
                m_Camera.localPosition = Vector3.Lerp(m_Camera.localPosition, m_CameraHomeLocal, k);
                m_Camera.localRotation = Quaternion.Slerp(m_Camera.localRotation, m_CameraHomeRot, k);
            }
        }
    }
}
