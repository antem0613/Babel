using System;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.Samples.Hands;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR の設定画面。左コントローラーのメニューボタンか、手首のボタン（手のひらを上に向けると出る）で開き、もう一度押すと閉じる。
    /// 開いたときの頭の前に浮かべ、コントローラーのレイで操作する。タブ: 共通 / ボイスチャット / VR。
    /// 回り方（スナップ / なめらか、角度、速さ）と視点の高さの補正は、開いていなくても起動時から反映する。
    /// XR Origin（VR リグの根元）に付ける。
    /// </summary>
    public class VRSettingsMenu : MonoBehaviour
    {
        [Tooltip("開いたとき、頭からどれだけ前に出すか（m。VR プレイヤーの倍率を掛ける）")]
        [SerializeField] float m_Distance = 0.8f;
        [Tooltip("開いたとき、目の高さからどれだけ下げるか（m。VR プレイヤーの倍率を掛ける）")]
        [SerializeField] float m_Down = 0.1f;
        [Tooltip("パネルの 1 ピクセルの大きさ（m）。パネルは 960 x 760 ピクセル")]
        [SerializeField] float m_MetersPerPixel = 0.0007f;
        [SerializeField] string m_ToggleBinding = "<XRController>{LeftHand}/{MenuButton}";
        [Tooltip("視点の高さの補正の範囲（m）")]
        [SerializeField] Vector2 m_HeightOffsetRange = new(-0.6f, 0.4f);

        XROrigin m_Origin;
        GameObject m_Root;
        SettingsPanel m_Panel;

        /// <summary>組み立て済みの画面（まだ一度も開いていなければ null）。</summary>
        public SettingsPanel Panel => m_Panel;
        InputAction m_Toggle;
        readonly List<ToggleGameObject> m_WristToggles = new();

        // 視点の高さの補正: XR Origin が決めた Camera Offset の高さ（基準）に足す
        float m_BaseOffsetY;
        float m_AppliedOffset;
        bool m_HasBase;

        public bool IsOpen => m_Root != null && m_Root.activeSelf;

        static readonly string[] k_TurnModes = { "スナップターン", "なめらか" };
        static readonly float[] k_TurnAngles = { 15f, 30f, 45f, 60f, 90f, 120f, 180f };
        static readonly string[] k_TurnNames = Array.ConvertAll(k_TurnAngles, a => $"{a:0}°");

        void Awake()
        {
            m_Origin = GetComponentInParent<XROrigin>();
            // 回り方の既定値はリグの値
            var turn = GetComponentInChildren<SnapTurnProvider>(true);
            if (turn != null) GameSettings.SnapTurnAngle.Default = turn.turnAmount;
            var smooth = GetComponentInChildren<ContinuousTurnProvider>(true);
            if (smooth != null) GameSettings.SmoothTurnSpeed.Default = smooth.turnSpeed;
            var controller = GetComponentInChildren<ControllerInputActionManager>(true);
            if (controller != null) GameSettings.SmoothTurn.Default = controller.isSmoothTurnEnabled;
            GameSettings.Changed += Apply;
            Apply();

            m_Toggle = new InputAction("Settings Menu", InputActionType.Button, m_ToggleBinding);
            m_Toggle.performed += _ => SetOpen(!IsOpen);
        }

        void Start()
        {
            ReplaceTemplateMenu();
        }

        void OnEnable() => m_Toggle.Enable();
        void OnDisable() => m_Toggle.Disable();

        void OnDestroy()
        {
            GameSettings.Changed -= Apply;
            m_Toggle.Dispose();
        }

        /// <summary>
        /// テンプレートの設定パネル（OptionsSetting）は使わない（ゲーム中に開く手段も無い）。
        /// 手首のボタン（ToggleGameObject）はサンプルの仮のリスト（Item 1〜9）を開くようになっているので、
        /// 代わりにこの設定画面を開くようにつなぎ替える。
        /// </summary>
        void ReplaceTemplateMenu()
        {
            var scope = m_Origin != null ? m_Origin.transform : transform;
            foreach (var legacy in scope.GetComponentsInChildren<OptionsSetting>(true))
                legacy.gameObject.SetActive(false);

            Build();
            foreach (var toggle in scope.GetComponentsInChildren<ToggleGameObject>(true))
            {
                var previous = toggle.activationGameObject;
                if (previous == m_Root) continue;
                if (previous != null) previous.SetActive(false);
                toggle.activationGameObject = m_Root;
                m_WristToggles.Add(toggle);
            }
        }

        readonly Dictionary<XRInputValueReader, XRInputValueReader.InputSourceMode> m_TurnInputModes = new();

        /// <summary>左手の入力は使わず、右手の入力は use のときだけリグの元の設定で読む。</summary>
        void SetTurnInputs(XRInputValueReader left, XRInputValueReader right, bool use)
        {
            SetInput(left, false);
            SetInput(right, use);
        }

        void SetInput(XRInputValueReader reader, bool use)
        {
            if (reader == null) return;
            if (!m_TurnInputModes.TryGetValue(reader, out var original))
                m_TurnInputModes[reader] = original = reader.inputSourceMode;
            reader.inputSourceMode = use ? original : XRInputValueReader.InputSourceMode.Unused;
        }

        void Apply()
        {
            var scope = m_Origin != null ? m_Origin.transform : transform;
            foreach (var turn in scope.GetComponentsInChildren<SnapTurnProvider>(true))
                turn.turnAmount = GameSettings.SnapTurnAngle.Value;
            foreach (var turn in scope.GetComponentsInChildren<ContinuousTurnProvider>(true))
                turn.turnSpeed = GameSettings.SmoothTurnSpeed.Value;
            // 向きを変えるのは右スティックだけ（左スティックはインベントリの持ち替えに使う）。
            // スナップターンとなめらかな回転は、設定で選んだ方だけが右スティックを読む
            // （リグの ControllerInputActionManager は入力の参照が空で切り替えないので、ここで読む入力を決める）
            bool smooth = GameSettings.SmoothTurn.Value;
            foreach (var turn in scope.GetComponentsInChildren<SnapTurnProvider>(true))
                SetTurnInputs(turn.leftHandTurnInput, turn.rightHandTurnInput, !smooth);
            foreach (var turn in scope.GetComponentsInChildren<ContinuousTurnProvider>(true))
                SetTurnInputs(turn.leftHandTurnInput, turn.rightHandTurnInput, smooth);
            foreach (var controller in scope.GetComponentsInChildren<ControllerInputActionManager>(true))
                if (controller.isSmoothTurnEnabled != smooth)
                    controller.isSmoothTurnEnabled = smooth;
        }

        void LateUpdate()
        {
            ApplyHeightOffset();
            if (IsOpen) m_Panel.Tick();
        }

        void ApplyHeightOffset()
        {
            var offsetObject = m_Origin != null ? m_Origin.CameraFloorOffsetObject : null;
            if (offsetObject == null) return;
            var t = offsetObject.transform;
            var p = t.localPosition;
            // XR Origin がトラッキングの種類に合わせて高さを入れ直したら、それを新しい基準にする
            if (!m_HasBase || !Mathf.Approximately(p.y, m_BaseOffsetY + m_AppliedOffset))
            {
                m_BaseOffsetY = p.y;
                m_AppliedOffset = 0f;
                m_HasBase = true;
            }
            float offset = Mathf.Clamp(GameSettings.HeightOffset.Value, m_HeightOffsetRange.x, m_HeightOffsetRange.y);
            if (Mathf.Approximately(offset, m_AppliedOffset)) return;
            p.y = m_BaseOffsetY + offset;
            t.localPosition = p;
            m_AppliedOffset = offset;
        }

        public void SetOpen(bool open)
        {
            if (m_Root == null) Build();
            m_Root.SetActive(open);
        }

        void OnRootEnabled()
        {
            PlaceInFront();
            EnsureEventSystem();
            foreach (var t in m_WristToggles) if (t != null) t.currentlyActive = true;
            m_Panel.Tick();
        }

        void OnRootDisabled()
        {
            foreach (var t in m_WristToggles) if (t != null && t.currentlyActive) t.currentlyActive = false;
        }

        void PlaceInFront()
        {
            var head = m_Origin != null && m_Origin.Camera != null ? m_Origin.Camera.transform : Camera.main != null ? Camera.main.transform : null;
            if (head == null) return;
            float scale = m_Origin != null ? m_Origin.transform.lossyScale.y : 1f;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
            forward.Normalize();
            var position = head.position + forward * (m_Distance * scale) + Vector3.down * (m_Down * scale);
            // キャンバスは +Z の向きから見ると表になる
            m_Root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
        }

        void Build()
        {
            if (m_Root != null) return;
            m_Root = new GameObject("VR Settings Menu", typeof(RectTransform));
            m_Root.AddComponent<PlacementIgnore>();
            var parent = m_Origin != null ? m_Origin.transform : transform;
            m_Root.transform.SetParent(parent, false);
            // 親（XR Origin）の倍率をそのまま受けるので、大きさは等倍の VR プレイヤーで考えればよい
            m_Root.transform.localScale = Vector3.one * m_MetersPerPixel;

            var canvas = m_Root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            var rect = (RectTransform)m_Root.transform;
            rect.sizeDelta = new Vector2(SettingsPanel.k_Width, SettingsPanel.k_Height);
            m_Root.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 4f;
            m_Root.AddComponent<TrackedDeviceGraphicRaycaster>();

            m_Panel = new SettingsPanel(m_Root.transform, "メニューボタンで閉じる");
            m_Panel.CloseRequested += () => SetOpen(false);
            SettingsPages.BuildHowTo(m_Panel, () => k_HowTo);
            SettingsPages.BuildCommon(m_Panel);
            SettingsPages.BuildVoice(m_Panel);
            BuildVRPage(m_Panel.AddPage("VR"));

            var events = m_Root.AddComponent<EnableEvents>();
            events.Enabled = OnRootEnabled;
            events.Disabled = OnRootDisabled;
            m_Root.SetActive(false);
        }

        const string k_HowTo =
            "<b>VR の操作</b>（どちらの手で掴んでも同じ）\n" +
            "腰に手を伸ばすとアイテムが広がります。<b>グリップ</b>で掴み、置きたい所で離すと置けます\n" +
            "掴んでいる間: <b>右スティック</b> 左右で 90° 回す、前後で遠ざける・近づける\n" +
            "　　　　　　 <b>左スティック</b> 左右で同じ列のアイテムに持ち替え、前後で列を変える\n" +
            "やめるときは、手をカプセルに戻して離します（赤い表示の所には置けません）\n" +
            "ハンマー: 壊したい道に向けて離すと、その道を消します\n" +
            "ジップライン・ワープの穴: 道の上の丸い印（ソケット）を 2 か所、順に選びます\n" +
            "色ボタン: <b>A</b> 緑　<b>B</b> 赤　<b>X</b> 青　<b>Y</b> 黄（押している間、同じ色の床や扉が動きます）\n" +
            "向きを変える: 何も掴んでいないときの<b>右スティック</b> 左右\n" +
            "設定を開く・閉じる: 左の<b>メニューボタン</b>";

        void BuildVRPage(SettingsPanel.Page page)
        {
            page.Choice("回り方", () => k_TurnModes,
                () => GameSettings.SmoothTurn.Value ? 1 : 0,
                i => GameSettings.SmoothTurn.Value = i == 1);
            page.Choice("スナップターンの角度", () => k_TurnNames,
                () => NearestTurnIndex(GameSettings.SnapTurnAngle.Value),
                i => GameSettings.SnapTurnAngle.Value = k_TurnAngles[i]);
            page.Slider("なめらかに回る速さ", 30f, 180f,
                () => GameSettings.SmoothTurnSpeed.Value,
                v => GameSettings.SmoothTurnSpeed.Value = Mathf.Round(v / 5f) * 5f,
                v => $"{v:0}°/秒");
            page.Slider("視点の高さ", m_HeightOffsetRange.x, m_HeightOffsetRange.y,
                () => GameSettings.HeightOffset.Value,
                v => GameSettings.HeightOffset.Value = Mathf.Round(v * 20f) / 20f,
                v => $"{(v > 0f ? "+" : "")}{v:0.00} m");
            page.Info(() => "座って遊ぶときは下げると、床に手が届きやすくなります。");
            page.Reset = () =>
            {
                GameSettings.SmoothTurn.Reset();
                GameSettings.SnapTurnAngle.Reset();
                GameSettings.SmoothTurnSpeed.Reset();
                GameSettings.HeightOffset.Reset();
            };
        }

        static int NearestTurnIndex(float angle)
        {
            int best = 0;
            for (int i = 1; i < k_TurnAngles.Length; i++)
                if (Mathf.Abs(k_TurnAngles[i] - angle) < Mathf.Abs(k_TurnAngles[best] - angle)) best = i;
            return best;
        }

        /// <summary>パネルが手首のボタン（ToggleGameObject）から直接出し入れされても、開いたときの処理を通すため。</summary>
        class EnableEvents : MonoBehaviour
        {
            public Action Enabled, Disabled;
            void OnEnable() => Enabled?.Invoke();
            void OnDisable() => Disabled?.Invoke();
        }
    }
}
