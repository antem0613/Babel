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

        PCInteractor m_Interactor;
        string m_Message;
        float m_MessageUntil;
        GameManager m_Bound;
        GUIStyle m_Box, m_Center, m_Big, m_Small;

        void Start() => TryGetComponent(out m_Interactor);

        void OnDestroy()
        {
            if (m_Bound != null) m_Bound.Announced -= OnAnnounced;
        }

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
                        break;
                    case GameState.Ended:
                        Shadowed(new Rect(0, h / 2 - 120, w, 60), "RESULT", m_Big);
                        Shadowed(new Rect(0, h / 2 - 60, w, 30), $"チェックポイント {game.CurrentCheckpoint + 1} / 最高 {game.MaxHeight:0} m / {VRStatusDisplay.FormatTime(game.ElapsedSeconds)}   [R] もう一度  [L] 待機画面へ", m_Center);
                        break;
                }
            }

            // 下部: 操作とエモート
            var emoteSet = PCEmoteController.Local != null ? PCEmoteController.Local.Set : null;
            string emotes = "";
            if (emoteSet != null)
                for (int i = 0; i < emoteSet.entries.Count && i < 4; i++) emotes += $"[{i + 1}] {emoteSet.entries[i].displayName}   ";
            Shadowed(new Rect(0, h - 56, w, 22), "WASD 移動 / Space ジャンプ(2段) / E 使う / Esc カーソル", m_Small);
            if (emotes.Length > 0) Shadowed(new Rect(0, h - 32, w, 22), "エモート: " + emotes, m_Small);
        }

        string StatusText(GameManager game)
        {
            if (game == null) return "ゲーム未配置";
            if (!game.IsSpawned) return "接続待ち…";

            string mode = game.Mode == GameMode.Story ? "ストーリー" : "エンドレス";
            string state = game.State switch
            {
                GameState.Waiting => "VR プレイヤーを待っています",
                GameState.Playing => "プレイ中",
                GameState.GameOver => "ゲームオーバー",
                GameState.Cleared => "クリア",
                GameState.Ended => "終了",
                _ => "",
            };
            string cp = game.Mode == GameMode.Story
                ? $"チェックポイント {game.CurrentCheckpoint + 1}/{game.StoryCheckpointCount}{(game.IsGoalActive ? "（ゴールへ！）" : "")}"
                : $"チェックポイント {game.CurrentCheckpoint + 1}";
            var inv = VRInventory.Instance;
            int count = inv != null ? inv.Count : 0;
            string items = $"VR のアイテム {count}/{(inv != null ? inv.Capacity : 0)}";
            if (game.State == GameState.Playing && count == 0)
                items += $"  <color=#ff8080>詰みまで {Mathf.Max(0, (float)game.StuckRemaining):0} 秒</color>";
            string floor = "";
            var rising = RisingFloor.Instance;
            if (rising != null && rising.IsActive && game.State == GameState.Playing)
            {
                float d = rising.DistanceBelowLocalPC;
                string color = d < 5f ? "#ff5050" : d < 10f ? "#ffb040" : "#ffe680";
                floor = $"\n<color={color}>床がせり上がっている: 足元まで {Mathf.Max(0f, d):0.0} m</color>";
            }
            return $"<b>{mode}</b>  {state}  {VRStatusDisplay.FormatTime(game.ElapsedSeconds)}\n{cp}  高さ {game.MaxHeight:0.0} m\n{items}{floor}";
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
