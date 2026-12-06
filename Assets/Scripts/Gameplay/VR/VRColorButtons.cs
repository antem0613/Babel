using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// コントローラーの 4 つのフェイスボタンを色ボタンとして送る。
    /// 緑 = 右 A / 赤 = 右 B / 青 = 左 X / 黄 = 左 Y（Quest 配置）。
    /// 結果画面では色ではなくボタンで判定し、A = もう一度、B = 待機画面へ。
    /// </summary>
    public class VRColorButtons : MonoBehaviour
    {
        const string k_ButtonA = "<XRController>{RightHand}/{PrimaryButton}";
        const string k_ButtonB = "<XRController>{RightHand}/{SecondaryButton}";

        [System.Serializable]
        public struct Binding
        {
            public ColorId color;
            public string path;
        }

        [SerializeField]
        Binding[] m_Bindings =
        {
            new Binding { color = ColorId.Green, path = k_ButtonA },
            new Binding { color = ColorId.Red, path = k_ButtonB },
            new Binding { color = ColorId.Blue, path = "<XRController>{LeftHand}/{PrimaryButton}" },
            new Binding { color = ColorId.Yellow, path = "<XRController>{LeftHand}/{SecondaryButton}" },
        };

        InputAction[] m_Actions;
        InputAction m_Restart, m_Leave;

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

            // 結果画面の操作（色の割り当てを変えても A / B のまま）
            m_Restart = new InputAction("ResultRestart", InputActionType.Button, k_ButtonA);
            m_Leave = new InputAction("ResultLeave", InputActionType.Button, k_ButtonB);
            m_Restart.started += _ =>
            {
                if (Asking(out var game)) game.KeepWaiting();
                else if (InResult(out game)) game.RequestRestart();
            };
            m_Leave.started += _ =>
            {
                if (Asking(out var game) || InResult(out game)) game.RequestReturnToWaitingRoom();
            };
        }

        static bool InResult(out GameManager game)
        {
            game = GameManager.Instance;
            return game != null && game.IsSpawned && !game.IsPartnerAway && game.State is GameState.Cleared or GameState.Ended;
        }

        /// <summary>相手を待っていて「待機画面へ戻るか」を聞いている（A: 待ち続ける / B: 戻る）。</summary>
        static bool Asking(out GameManager game)
        {
            game = GameManager.Instance;
            return game != null && game.IsSpawned && game.IsAskingToLeave;
        }

        /// <summary>相手を待っている間は、色ボタンを送らない（ゲームを止めているので）。</summary>
        static bool Paused()
        {
            var game = GameManager.Instance;
            return game != null && game.IsSpawned && game.IsPartnerAway;
        }

        void OnEnable()
        {
            foreach (var a in m_Actions) a.Enable();
            m_Restart.Enable();
            m_Leave.Enable();
        }

        void OnDisable()
        {
            foreach (var a in m_Actions)
            {
                if (a.IsPressed()) Send(ColorFor(a), false);
                a.Disable();
            }
            m_Restart.Disable();
            m_Leave.Disable();
        }

        void OnDestroy()
        {
            foreach (var a in m_Actions) a.Dispose();
            m_Restart.Dispose();
            m_Leave.Dispose();
        }

        ColorId ColorFor(InputAction action)
        {
            for (int i = 0; i < m_Actions.Length; i++) if (m_Actions[i] == action) return m_Bindings[i].color;
            return ColorId.Red;
        }

        void Send(ColorId color, bool held)
        {
            // 結果画面ではボタンは「もう一度 / 待機画面へ」に使うので、色は送らない
            if (held && (InResult(out _) || Paused())) return;

            Pressed?.Invoke(color, held);
            var hub = ColorSignalHub.Instance;
            if (hub != null) hub.SetHeld(color, held);
        }
    }
}
