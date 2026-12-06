using UnityEngine;
using UnityEngine.InputSystem;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC プレイヤーの画面表示（IMGUI）。進行状況、VR の残りアイテム、使えるものの案内、お知らせ、結果。
    /// 見た目の仮実装なので、UI を作り込むときは同じ情報を uGUI に置き換える。
    /// </summary>
    public class PCHud : MonoBehaviour
    {
        [SerializeField] float m_MessageSeconds = 4f;
        [Tooltip("床がせり上がり始めたときの警告を出しておく秒数")]
        [SerializeField] float m_RiseWarningSeconds = 3.5f;

        PCInteractor m_Interactor;
        string m_Message;
        float m_MessageUntil;
        float m_RiseWarningUntil = -1f;
        GameManager m_Bound;
        GUIStyle m_Box, m_Center, m_Big, m_Small;

        /// <summary>今の画面の暗さ（くらやみのみちの中で、照らされていないとき）。</summary>
        public float CurrentDarkness { get; private set; }

        /// <summary>床のせり上がり開始の警告を表示中か（テスト用）。</summary>
        public bool IsRiseWarningShowing => Time.time < m_RiseWarningUntil;

        void Start()
        {
            TryGetComponent(out m_Interactor);
            RisingFloor.RiseStarted += OnRiseStarted;
        }

        void OnDestroy()
        {
            if (m_Bound != null) m_Bound.Announced -= OnAnnounced;
            RisingFloor.RiseStarted -= OnRiseStarted;
        }

        void OnRiseStarted() => m_RiseWarningUntil = Time.time + m_RiseWarningSeconds;

        void OnAnnounced(string message)
        {
            m_Message = message;
            m_MessageUntil = Time.time + m_MessageSeconds;
        }

        void Update()
        {
            var game = GameManager.Instance;
            if (game != m_Bound)
            {
                if (m_Bound != null) m_Bound.Announced -= OnAnnounced;
                m_Bound = game;
                if (game != null) game.Announced += OnAnnounced;
            }

            // 相手を待っていて「待機画面へ戻るか」を聞いているとき: L で戻る / Enter で待ち続ける
            if (game != null && game.IsSpawned && game.IsAskingToLeave && !PCSettingsMenu.IsOpen && Keyboard.current != null)
            {
                if (Keyboard.current.lKey.wasPressedThisFrame) game.RequestReturnToWaitingRoom();
                if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame) game.KeepWaiting();
                return;
            }

            // クリア後・エンドレス終了後は R でもう一度
            if (game != null && game.IsSpawned && !game.IsPartnerAway && game.State is GameState.Cleared or GameState.Ended && Keyboard.current != null)
            {
                if (Keyboard.current.rKey.wasPressedThisFrame) game.RequestRestart();
                if (Keyboard.current.lKey.wasPressedThisFrame) game.RequestReturnToWaitingRoom();
            }
        }

        void EnsureStyles()
        {
            if (m_Box != null) return;
            m_Box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 18, richText = true, padding = new RectOffset(12, 12, 8, 8) };
            m_Center = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, richText = true };
            m_Center.normal.textColor = Color.white;
            m_Big = new GUIStyle(m_Center) { fontSize = 44, fontStyle = FontStyle.Bold };
            m_Small = new GUIStyle(m_Center) { fontSize = 16 };
        }

        void OnGUI()
        {
            // 設定画面の上に重ならないように
            if (PCSettingsMenu.IsOpen) return;
            EnsureStyles();
            var game = GameManager.Instance;
            float w = Screen.width, h = Screen.height;

            // くらやみのみち: 目の位置が暗い区間の中なら画面を暗くする（HUD の文字はその上に出す）
            var cam = PCPlayerController.Local != null ? PCPlayerController.Local.TargetCamera : null;
            CurrentDarkness = cam != null ? DarkZone.DarknessAt(cam.transform.position) : 0f;
            if (CurrentDarkness > 0f)
            {
                var prev = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, CurrentDarkness);
                GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
                GUI.color = prev;
            }

            // 上部: VR のアイテムが尽きたとき、詰みまでの残り時間のゲージ
            if (game != null && game.IsSpawned && game.State == GameState.Playing && VRInventory.Instance != null && VRInventory.Instance.Count == 0)
                StuckGauge(new Rect(w / 2 - 160, 24, 320, 14), Mathf.Clamp01((float)(game.StuckRemaining / Mathf.Max(1f, game.Rules.stuckTimeout))));

            // 中央: 照準と「使う」の案内
            GUI.Label(new Rect(w / 2 - 10, h / 2 - 12, 20, 24), "+", m_Center);
            var current = m_Interactor != null ? m_Interactor.Current : null;
            if (current != null)
                Shadowed(new Rect(0, h / 2 + 20, w, 30), $"[{PCControls.KeyLabel(PCControls.Interact)}] {current.Prompt}", m_Center);

            // 上部: お知らせ
            if (!string.IsNullOrEmpty(m_Message) && Time.time < m_MessageUntil)
                Shadowed(new Rect(0, 60, w, 40), $"<color=#ffe680>{m_Message}</color>", m_Center);

            // 床がせり上がり始めたときだけ、大きく点滅させて知らせる
            if (IsRiseWarningShowing && game != null && game.State == GameState.Playing)
            {
                if (Mathf.Repeat(Time.time * 3f, 1f) < 0.65f)
                    Shadowed(new Rect(0, h / 2 - 140, w, 60), "<color=#ff4030>WARNING!</color>", m_Big);
            }

            // 相手の接続が切れて待っている
            if (game != null && game.IsSpawned && game.IsPartnerAway)
            {
                Shadowed(new Rect(0, h / 2 - 120, w, 60), "<color=#ffd060>相手を待っています</color>", m_Big);
                Shadowed(new Rect(0, h / 2 - 60, w, 30),
                    $"{(game.AwayRole == PlayerRole.VR ? "VR" : "PC")} の接続が切れました。戻ってくるまでゲームを止めています（{VRStatusDisplay.FormatTime(game.PartnerAwaySeconds)}）", m_Center);
                if (game.IsAskingToLeave)
                    Shadowed(new Rect(0, h / 2 - 25, w, 30), "[L] 待機画面へ戻る　　[Enter] 待ち続ける", m_Center);
                return;
            }

            // 大きな結果表示
            if (game != null && game.IsSpawned)
            {
                switch (game.State)
                {
                    case GameState.GameOver:
                        Shadowed(new Rect(0, h / 2 - 120, w, 60), "<color=#ff6060>GAME OVER</color>", m_Big);
                        break;
                    case GameState.Cleared:
                        Shadowed(new Rect(0, h / 2 - 120, w, 60), "<color=#80ff90>CLEAR!</color>", m_Big);
                        Shadowed(new Rect(0, h / 2 - 60, w, 30), $"タイム {VRStatusDisplay.FormatTime(game.ElapsedSeconds)} / 配置 {game.PlacedTotal} 個   [R] もう一度  [L] 待機画面へ", m_Center);
                        Shadowed(new Rect(0, h / 2 - 25, w, 30), PersonalRecords.ResultLine(game.Mode), m_Center);
                        break;
                    case GameState.Ended:
                        Shadowed(new Rect(0, h / 2 - 120, w, 60), "RESULT", m_Big);
                        Shadowed(new Rect(0, h / 2 - 60, w, 30), $"チェックポイント {game.CurrentCheckpoint + 1} / 最高 {game.MaxHeight:0} m / {VRStatusDisplay.FormatTime(game.ElapsedSeconds)}   [R] もう一度  [L] 待機画面へ", m_Center);
                        Shadowed(new Rect(0, h / 2 - 25, w, 30), PersonalRecords.ResultLine(game.Mode), m_Center);
                        break;
                }
            }

            // 下部: エモートメニューとピンの案内（メニューを開いている間はメニューが案内を出す）
            if (!PCEmoteWheel.IsOpen)
            {
                var emoteSet = PCEmoteController.Local != null ? PCEmoteController.Local.Set : null;
                string hint = "";
                if (emoteSet != null && emoteSet.Count > 0) hint += $"[{PCControls.KeyLabel(PCControls.EmoteWheel)}] エモート　";
                if (PCPingController.Local != null) hint += $"[{PCControls.KeyLabel(PCControls.Ping)}] ピン";
                if (hint.Length > 0) Shadowed(new Rect(0, h - 32, w, 22), hint.TrimEnd('　'), m_Small);
            }
        }

        /// <summary>残りの割合（1 = 満タン）を横長のゲージで出す。</summary>
        static void StuckGauge(Rect r, float ratio)
        {
            var prev = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(1f, 0.8f, 0.3f), ratio);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width * ratio, r.height), Texture2D.whiteTexture);
            GUI.color = prev;
        }

        static void Shadowed(Rect r, string text, GUIStyle style)
        {
            var prev = style.normal.textColor;
            style.normal.textColor = new Color(0, 0, 0, 0.8f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), StripColor(text), style);
            style.normal.textColor = prev;
            GUI.Label(r, text, style);
        }

        static string StripColor(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<color=[^>]+>|</color>", "");
    }
}
