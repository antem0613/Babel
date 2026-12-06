using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC の設定画面。ゲーム中に Esc（ゲームパッドは Start）で開き、もう一度押すと閉じる。
    /// 開いている間はキャラクターを操作できず、マウスカーソルが出る。
    /// タブ: 共通 / ボイスチャット / 操作 / 画面 / キー割り当て。視野角は開いていなくても起動時から反映する。
    /// </summary>
    [RequireComponent(typeof(PCPlayerController))]
    public class PCSettingsMenu : MonoBehaviour
    {
        /// <summary>設定画面を開いているか。開いている間は PC の操作を止める。</summary>
        public static bool IsOpen { get; private set; }

        [Tooltip("画面の基準の大きさ（この解像度のときに等倍）")]
        [SerializeField] Vector2 m_ReferenceResolution = new(1920f, 1080f);
        [SerializeField] int m_SortingOrder = 100;

        PCPlayerController m_Controller;
        Canvas m_Canvas;
        SettingsPanel m_Panel;

        /// <summary>組み立て済みの画面（まだ一度も開いていなければ null）。</summary>
        public SettingsPanel Panel => m_Panel;
        InputActionRebindingExtensions.RebindingOperation m_Rebinding;
        PCControls.Rebindable? m_RebindTarget;
        int m_IgnoreToggleUntilFrame;

        static readonly FullScreenMode[] k_Modes = { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
        static readonly string[] k_HoldModes = { "押している間", "切り替え" };
        static readonly string[] k_ModeNames = { "フルスクリーン", "ボーダーレス", "ウィンドウ" };
        List<Vector2Int> m_Resolutions;
        string[] m_ResolutionNames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => IsOpen = false;

        void Awake()
        {
            m_Controller = GetComponent<PCPlayerController>();
            var cam = m_Controller.TargetCamera;
            // 視野角の既定値はリグのカメラの値
            if (cam != null) GameSettings.FieldOfView.Default = cam.fieldOfView;
            GameSettings.Changed += Apply;
            Apply();
        }

        void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            CancelRebind();
            if (m_Canvas != null) Destroy(m_Canvas.gameObject);
            if (IsOpen) IsOpen = false;
        }

        void OnDisable()
        {
            if (IsOpen) SetOpen(false);
        }

        void Apply()
        {
            var cam = m_Controller != null ? m_Controller.TargetCamera : null;
            if (cam != null) cam.fieldOfView = GameSettings.FieldOfView.Value;
        }

        void Update()
        {
            bool toggle = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                          || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
            // キーの割り当て待ちの Esc（取りやめ）では閉じない
            if (toggle && m_Rebinding == null && Time.frameCount > m_IgnoreToggleUntilFrame) SetOpen(!IsOpen);
            if (IsOpen) m_Panel.Tick();
        }

        public void SetOpen(bool open)
        {
            if (open && m_Canvas == null) Build();
            if (!open) CancelRebind();
            IsOpen = open;
            m_Canvas.gameObject.SetActive(open);
            // 視点のコンポーネントを止めるとカーソルが出る。再開でまた固定される
            m_Controller.SetPOVActive(!open);
            if (open)
            {
                EnsureEventSystem();
                m_Panel.Tick();
            }
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.transform.SetParent(null);
        }

        void Build()
        {
            var go = new GameObject("PC Settings Menu", typeof(RectTransform));
            m_Canvas = go.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.sortingOrder = m_SortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = m_ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();

            // 後ろを少し暗くする（クリックが後ろに抜けないようにする役も）
            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            var dimRect = (RectTransform)dim.transform;
            dimRect.SetParent(go.transform, false);
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);

            m_Panel = new SettingsPanel(go.transform, "Esc で閉じる");
            m_Panel.CloseRequested += () => SetOpen(false);

            SettingsPages.BuildHowTo(m_Panel, HowToText);
            SettingsPages.BuildCommon(m_Panel);
            SettingsPages.BuildVoice(m_Panel, "（キー割り当てで変えられます）");
            BuildControls(m_Panel.AddPage("操作"));
            BuildScreen(m_Panel.AddPage("画面"));
            BuildKeys(m_Panel.AddPage("キー割り当て", columns: 2));
        }

        /// <summary>PC の操作の説明。キーは今の割り当てを出す。</summary>
        static string HowToText()
        {
            string K(UnityEngine.InputSystem.InputAction a) => $"<b>{PCControls.KeyLabel(a)}</b>";
            var r = PCControls.Rebindables;
            string move = $"<b>{r[0].DisplayName} {r[2].DisplayName} {r[1].DisplayName} {r[3].DisplayName}</b>";
            string hold(bool toggle) => toggle ? "（押すたびに切り替え）" : "（押している間）";
            return "<b>PC の操作</b>\n" +
                   $"移動 {move}（矢印キーでも可）　ジャンプ {K(PCControls.Jump)}\n" +
                   $"走る {K(PCControls.Run)}{hold(GameSettings.RunToggle.Value)}　しゃがむ {K(PCControls.Crouch)}{hold(GameSettings.CrouchToggle.Value)}\n" +
                   $"使う {K(PCControls.Interact)}　ロープ・大砲・ジップライン・ボタン・箱など（近づくと案内が出ます）\n" +
                   "梯子は、梯子に向かって前へ進むと登ります\n" +
                   $"エモート {K(PCControls.EmoteWheel)}（押している間メニューが開き、マウスを向けて離すと決定）\n" +
                   $"ピン {K(PCControls.Ping)}（画面の中央の先に印を立てる。相手にも見え、しばらくすると消える）　話す {K(PCControls.PushToTalk)}（「押している間だけ話す」のとき）\n" +
                   "色の床や扉は、VR が同じ色のボタンを押している間だけ動きます\n" +
                   "パッド: 左スティック 移動、A ジャンプ、X 使う、B しゃがむ、スティック押し込み 走る、十字キー上 エモート（右スティックで選ぶ）、RB ピン\n" +
                   "設定を開く・閉じる <b>Esc</b>（パッドは Start）";
        }

        static void BuildControls(SettingsPanel.Page page)
        {
            page.Slider("マウス感度", 0.1f, 3f, () => GameSettings.MouseSensitivity.Value, v => GameSettings.MouseSensitivity.Value = v, v => $"x{v:0.00}");
            page.Slider("パッドの視点感度", 0.1f, 3f, () => GameSettings.PadSensitivity.Value, v => GameSettings.PadSensitivity.Value = v, v => $"x{v:0.00}");
            page.Toggle("上下の視点を反転", () => GameSettings.InvertY.Value, v => GameSettings.InvertY.Value = v);
            page.Choice("走る", () => k_HoldModes, () => GameSettings.RunToggle.Value ? 1 : 0, i => GameSettings.RunToggle.Value = i == 1);
            page.Choice("しゃがむ", () => k_HoldModes, () => GameSettings.CrouchToggle.Value ? 1 : 0, i => GameSettings.CrouchToggle.Value = i == 1);
            page.Info(() => GameSettings.RunToggle.Value ? "切り替えの「走る」は、止まると歩きに戻ります" : "");
            page.Reset = () =>
            {
                GameSettings.MouseSensitivity.Reset();
                GameSettings.PadSensitivity.Reset();
                GameSettings.InvertY.Reset();
                GameSettings.RunToggle.Reset();
                GameSettings.CrouchToggle.Reset();
            };
        }

        void BuildScreen(SettingsPanel.Page page)
        {
            page.Slider("視野角", 60f, 100f, () => GameSettings.FieldOfView.Value, v => GameSettings.FieldOfView.Value = v, v => $"{v:0}°", wholeNumbers: true);
            page.Choice("画面モード", () => k_ModeNames,
                () => System.Array.IndexOf(k_Modes, Screen.fullScreenMode),
                i => Screen.SetResolution(Screen.width, Screen.height, k_Modes[i]));
            page.Choice("解像度", ResolutionNames, CurrentResolutionIndex, i =>
            {
                var r = m_Resolutions[i];
                Screen.SetResolution(r.x, r.y, Screen.fullScreenMode);
            });
            page.Reset = () =>
            {
                GameSettings.FieldOfView.Reset();
                var native = Screen.currentResolution;
                Screen.SetResolution(native.width, native.height, FullScreenMode.FullScreenWindow);
            };
        }

        string[] ResolutionNames()
        {
            if (m_Resolutions == null)
            {
                // 同じ大きさでリフレッシュレート違いが並ぶので、大きさでまとめる
                m_Resolutions = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Distinct()
                    .OrderByDescending(r => r.x).ThenByDescending(r => r.y).ToList();
                var current = new Vector2Int(Screen.width, Screen.height);
                if (!m_Resolutions.Contains(current)) m_Resolutions.Insert(0, current);
                m_ResolutionNames = m_Resolutions.Select(r => $"{r.x} x {r.y}").ToArray();
            }
            return m_ResolutionNames;
        }

        int CurrentResolutionIndex()
        {
            ResolutionNames();
            return m_Resolutions.IndexOf(new Vector2Int(Screen.width, Screen.height));
        }

        void BuildKeys(SettingsPanel.Page page)
        {
            var list = PCControls.Rebindables;
            int perColumn = (list.Count + 1) / 2;
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                page.KeyBinding(item.Label, i < perColumn ? 0 : 1,
                    () => item.DisplayName,
                    () => m_RebindTarget.HasValue && m_RebindTarget.Value.Action == item.Action && m_RebindTarget.Value.BindingIndex == item.BindingIndex,
                    () => BeginRebind(item));
            }
            page.AlignColumns();
            page.Info(() => m_Rebinding != null ? "割り当てるキーを押してください（Esc でやめる）" : "変えたい操作を押してから、キーを押してください");
            page.Reset = () =>
            {
                CancelRebind();
                PCControls.ResetAll();
            };
        }

        void BeginRebind(PCControls.Rebindable item)
        {
            CancelRebind();
            if (item.BindingIndex < 0) return;
            m_RebindTarget = item;
            m_Rebinding = PCControls.StartRebind(item, _ =>
            {
                m_Rebinding = null;
                m_RebindTarget = null;
                m_IgnoreToggleUntilFrame = Time.frameCount + 1;
            });
        }

        void CancelRebind()
        {
            m_Rebinding?.Cancel();
            m_Rebinding = null;
            m_RebindTarget = null;
        }
    }
}
