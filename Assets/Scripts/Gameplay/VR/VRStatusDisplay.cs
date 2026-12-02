using TMPro;
using Unity.XR.CoreUtils;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>VR の視界の下の方に、進行状況とお知らせを浮かべて表示する。</summary>
    public class VRStatusDisplay : MonoBehaviour
    {
        [SerializeField] float m_Distance = 1.1f;
        [SerializeField] float m_Down = 0.45f;
        [SerializeField] float m_FollowSpeed = 3f;
        [SerializeField] float m_MessageSeconds = 4f;

        Transform m_Head;
        Transform m_Panel;
        TextMeshPro m_Status;
        TextMeshPro m_Message;
        float m_MessageUntil;
        GameManager m_BoundGame;
        VRInventory m_BoundInventory;
        VRPathPlacer m_Placer;

        void Start()
        {
            var origin = GetComponentInParent<XROrigin>();
            if (origin == null) origin = FindFirstObjectByType<XROrigin>();
            m_Head = origin != null && origin.Camera != null ? origin.Camera.transform : Camera.main != null ? Camera.main.transform : transform;
            TryGetComponent(out m_Placer);
            if (m_Placer != null) m_Placer.Feedback += ShowMessage;

            m_Panel = new GameObject("VR Status").transform;
            m_Panel.gameObject.AddComponent<PlacementIgnore>();
            m_Status = CreateText("Status", 0.32f, new Vector3(0f, 0.05f, 0f));
            m_Message = CreateText("Message", 0.4f, new Vector3(0f, -0.07f, 0f));
            m_Message.color = new Color(1f, 0.9f, 0.4f);
        }

        TextMeshPro CreateText(string name, float size, Vector3 offset)
        {
            var go = new GameObject(name);
            go.transform.SetParent(m_Panel, false);
            go.transform.localPosition = offset;
            var text = go.AddComponent<TextMeshPro>();
            var visuals = VisualSettings.Current;
            if (visuals.font != null) text.font = visuals.font;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(1.0f, 0.2f);
            text.textWrappingMode = TextWrappingModes.Normal;
            text.outlineWidth = 0.15f;
            text.outlineColor = Color.black;
            return text;
        }

        void OnDestroy()
        {
            if (m_Panel != null) Destroy(m_Panel.gameObject);
            if (m_BoundGame != null) m_BoundGame.Announced -= ShowMessage;
            if (m_BoundInventory != null) m_BoundInventory.RequestAnswered -= OnAnswered;
            if (m_Placer != null) m_Placer.Feedback -= ShowMessage;
        }

        void ShowMessage(string message)
        {
            if (m_Message == null) return;
            m_Message.text = message;
            m_MessageUntil = Time.time + m_MessageSeconds;
        }

        void OnAnswered(PlacementResult result)
        {
            if (result != PlacementResult.Ok) ShowMessage(result.ToJapanese());
        }

        void LateUpdate()
        {
            if (m_Head == null || m_Panel == null) return;
            Bind();

            var flatForward = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = m_Head.up;
            flatForward.Normalize();
            // プレイヤーが大きくなっても見え方が変わらないよう、距離と大きさを倍率に合わせる
            float scale = VRPlayerScale.Of(m_Head);
            m_Panel.localScale = Vector3.one * scale;
            var target = m_Head.position + (flatForward * m_Distance + Vector3.down * m_Down) * scale;
            float k = 1f - Mathf.Exp(-m_FollowSpeed * Time.deltaTime);
            m_Panel.position = Vector3.Lerp(m_Panel.position, target, k);
            m_Panel.rotation = Quaternion.LookRotation(m_Panel.position - m_Head.position, Vector3.up);

            m_Status.text = BuildStatus();
            if (Time.time > m_MessageUntil) m_Message.text = "";
        }

        void Bind()
        {
            var game = GameManager.Instance;
            if (game != m_BoundGame)
            {
                if (m_BoundGame != null) m_BoundGame.Announced -= ShowMessage;
                m_BoundGame = game;
                if (game != null) game.Announced += ShowMessage;
            }
            var inventory = VRInventory.Instance;
            if (inventory != m_BoundInventory)
            {
                if (m_BoundInventory != null) m_BoundInventory.RequestAnswered -= OnAnswered;
                m_BoundInventory = inventory;
                if (inventory != null) inventory.RequestAnswered += OnAnswered;
            }
        }

        string BuildStatus()
        {
            var game = GameManager.Instance;
            if (game == null || !game.IsSpawned) return "接続待ち…";

            var inv = VRInventory.Instance;
            int count = inv != null ? inv.Count : 0;
            int cap = inv != null ? inv.Capacity : 0;
            string progress = game.Mode == GameMode.Story
                ? $"CP {game.CurrentCheckpoint + 1}/{game.StoryCheckpointCount}"
                : $"CP {game.CurrentCheckpoint + 1}  高さ {game.MaxHeight:0}m";

            switch (game.State)
            {
                case GameState.Waiting: return "PC プレイヤーを待っています";
                case GameState.GameOver: return "ゲームオーバー";
                case GameState.Cleared: return $"クリア！ {FormatTime(game.ElapsedSeconds)}\n<size=80%>A: もう一度   B: 待機画面へ</size>";
                case GameState.Ended: return $"結果: CP {game.CurrentCheckpoint + 1} / 高さ {game.MaxHeight:0}m / {FormatTime(game.ElapsedSeconds)}\n<size=80%>A: もう一度   B: 待機画面へ</size>";
            }

            string line = $"{progress}   アイテム {count}/{cap}   {FormatTime(game.ElapsedSeconds)}";
            var rising = RisingFloor.Instance;
            if (rising != null && rising.IsActive)
            {
                float pcY = float.NaN;
                foreach (var p in FindObjectsByType<PCNetworkPlayer>(FindObjectsSortMode.None))
                    if (p.IsSpawned) { pcY = p.transform.position.y; break; }
                if (!float.IsNaN(pcY))
                    line += $"\n<color=#ff9040>床が PC の足元まで {Mathf.Max(0f, pcY - rising.Height):0} m</color>";
            }
            if (count == 0) line += $"\n<color=#ff8080>アイテム切れ: あと {Mathf.Max(0, (float)game.StuckRemaining):0} 秒で詰み</color>";
            else if (m_Placer != null && m_Placer.IsActive)
                line += m_Placer.IsReturning
                    ? $"\n<size=70%>{m_Placer.CurrentItemName}: 離すとカプセルに戻す</size>"
                    : $"\n<size=70%>{m_Placer.CurrentItemName}: 離して確定 / カプセルに戻すと取り消し / スティックで回転・距離</size>";
            return line;
        }

        public static string FormatTime(double seconds)
        {
            int s = Mathf.Max(0, (int)seconds);
            return $"{s / 60:00}:{s % 60:00}";
        }
    }
}
