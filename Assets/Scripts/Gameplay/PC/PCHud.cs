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

            // クリア後・エンドレス終了後は R でもう一度
            if (game != null && game.IsSpawned && game.State is GameState.Cleared or GameState.Ended && Keyboard.current != null)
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

            // 左上: 進行状況
            GUI.Box(new Rect(12, 12, 520, 124), StatusText(game), m_Box);

            // 中央: 照準と「使う」の案内
            GUI.Label(new Rect(w / 2 - 10, h / 2 - 12, 20, 24), "+", m_Center);
            var current = m_Interactor != null ? m_Interactor.Current : null;
            if (current != null)
                Shadowed(new Rect(0, h / 2 + 20, w, 30), $"[E] {current.Prompt}", m_Center);

            // 上部: お知らせ
            if (!string.IsNullOrEmpty(m_Message) && Time.time < m_MessageUntil)
                Shadowed(new Rect(0, 60, w, 40), $"<color=#ffe680>{m_Message}</color>", m_Center);

            // 床がせり上がり始めたときだけ、大きく点滅させて知らせる
            if (IsRiseWarningShowing && game != null && game.State == GameState.Playing)
            {
                if (Mathf.Repeat(Time.time * 3f, 1f) < 0.65f)
                    Shadowed(new Rect(0, h / 2 - 140, w, 60), "<color=#ff4030>床がせり上がり始めた！</color>", m_Big);
                Shadowed(new Rect(0, h / 2 - 80, w, 30), "<color=#ffb080>追いつかれる前に登れ！</color>", m_Center);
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

            // 下部: 操作とエモート
            var emoteSet = PCEmoteController.Local != null ? PCEmoteController.Local.Set : null;
            string emotes = "";
            if (emoteSet != null)
                for (int i = 0; i < emoteSet.entries.Count && i < 4; i++) emotes += $"[{i + 1}] {emoteSet.entries[i].displayName}   ";
            Shadowed(new Rect(0, h - 56, w, 22), "WASD 移動 / Shift 走る / Ctrl しゃがむ / Space ジャンプ / E 使う / Esc カーソル", m_Small);
            if (emotes.Length > 0) Shadowed(new Rect(0, h - 32, w, 22), "エモート: " + emotes, m_Small);
        }

        string StatusText(GameManager game)
        {
            if (game == null) return "ゲーム未配置";
            if (!game.IsSpawned) return "接続待ち…";

            string mode = game.Mode == GameMode.Normal ? "通常" : "エンドレス";
            string state = game.State switch
            {
                GameState.Waiting => "VR プレイヤーを待っています",
                GameState.Playing => "プレイ中",
                GameState.GameOver => "ゲームオーバー",
                GameState.Cleared => "クリア",
                GameState.Ended => "終了",
                _ => "",
            };
            string cp = game.Mode == GameMode.Normal
                ? $"チェックポイント {game.CurrentCheckpoint + 1}/{game.CheckpointsToClear}{(game.IsGoalActive ? "（ゴールへ！）" : "")}"
                : $"チェックポイント {game.CurrentCheckpoint + 1}";
            var inv = VRInventory.Instance;
            int count = inv != null ? inv.Count : 0;
            string items = $"VR のアイテム {count}/{(inv != null ? inv.Capacity : 0)}";
            if (game.State == GameState.Playing && count == 0)
                items += $"  <color=#ff8080>詰みまで {Mathf.Max(0, (float)game.StuckRemaining):0} 秒</color>";
            return $"<b>{mode}</b>  {state}  {VRStatusDisplay.FormatTime(game.ElapsedSeconds)}\n{cp}  高さ {game.MaxHeight:0.0} m\n{items}";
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
