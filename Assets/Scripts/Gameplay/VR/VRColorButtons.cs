using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// コントローラーの 4 つのフェイスボタンを色ボタンとして送る。
    /// 赤 = 右 A / 青 = 右 B / 黄 = 左 X / 緑 = 左 Y（Quest 配置）。
    /// </summary>
    public class VRColorButtons : MonoBehaviour
    {
        [System.Serializable]
        public struct Binding
        {
            public ColorId color;
            public string path;
        }

        [SerializeField]
        Binding[] m_Bindings =
        {
            new Binding { color = ColorId.Red, path = "<XRController>{RightHand}/{PrimaryButton}" },
            new Binding { color = ColorId.Blue, path = "<XRController>{RightHand}/{SecondaryButton}" },
            new Binding { color = ColorId.Yellow, path = "<XRController>{LeftHand}/{PrimaryButton}" },
            new Binding { color = ColorId.Green, path = "<XRController>{LeftHand}/{SecondaryButton}" },
        };

        InputAction[] m_Actions;

        public event System.Action<ColorId, bool> Pressed;

        void Awake()
        {
            m_Actions = new InputAction[m_Bindings.Length];
            for (int i = 0; i < m_Bindings.Length; i++)
            {
                var color = m_Bindings[i].color;
                var action = new InputAction($"Color{color}", InputActionType.Button, m_Bindings[i].path);
                action.started += _ => Send(color, true);
                action.canceled += _ => Send(color, false);
                m_Actions[i] = action;
            }
        }

        void OnEnable()
        {
            foreach (var a in m_Actions) a.Enable();
        }

        void OnDisable()
        {
            foreach (var a in m_Actions)
            {
                if (a.IsPressed()) Send(ColorFor(a), false);
                a.Disable();
            }
        }

        void OnDestroy()
        {
            foreach (var a in m_Actions) a.Dispose();
        }

        ColorId ColorFor(InputAction action)
        {
            for (int i = 0; i < m_Actions.Length; i++) if (m_Actions[i] == action) return m_Bindings[i].color;
            return ColorId.Red;
        }

        void Send(ColorId color, bool held)
        {
            // 結果画面では A（赤）= もう一度、B（青）= 待機画面へ
            var game = GameManager.Instance;
            if (game != null && game.IsSpawned && game.State is GameState.Cleared or GameState.Ended)
            {
                if (held && color == ColorId.Red) game.RequestRestart();
                if (held && color == ColorId.Blue) game.RequestReturnToWaitingRoom();
                return;
            }

            Pressed?.Invoke(color, held);
            var hub = ColorSignalHub.Instance;
            if (hub != null) hub.SetHeld(color, held);
        }
    }
}
