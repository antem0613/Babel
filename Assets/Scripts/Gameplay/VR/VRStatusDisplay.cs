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
        [Tooltip("床がせり上がり始めたときの警告を出しておく秒数")]
        [SerializeField] float m_RiseWarningSeconds = 3.5f;

        Transform m_Head;
        Transform m_Panel;
        TextMeshPro m_Status;
        TextMeshPro m_Message;
        TextMeshPro m_Warning;
        Transform m_Gauge, m_GaugeFill;
        const float k_GaugeWidth = 0.32f, k_GaugeHeight = 0.022f;
        float m_MessageUntil;
        float m_RiseWarningUntil = -1f;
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
            m_Warning = CreateText("Warning", 0.6f, new Vector3(0f, 0.2f, 0f));
            m_Warning.color = new Color(1f, 0.3f, 0.2f);
            m_Warning.fontStyle = FontStyles.Bold;
            RisingFloor.RiseStarted += OnRiseStarted;

            // アイテム切れのとき、詰みまでの残り時間のゲージ
            m_Gauge = CreateQuad("Stuck Gauge", m_Panel, new Vector3(0f, 0.05f, 0f), new Vector3(k_GaugeWidth + 0.008f, k_GaugeHeight + 0.008f, 1f), new Color(0f, 0f, 0f, 0.6f));
            m_GaugeFill = CreateQuad("Fill", m_Gauge, new Vector3(0f, 0f, -0.01f), Vector3.one, new Color(1f, 0.8f, 0.3f, 1f));
            m_Gauge.gameObject.SetActive(false);
        }

        static Transform CreateQuad(string name, Transform parent, Vector3 localPos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = VisualSettings.Current.TransparentFront;
            SetQuadColor(r, color);
            return go.transform;
        }

        static void SetQuadColor(Renderer r, Color color)
        {
            var block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            r.SetPropertyBlock(block);
        }

        /// <summary>詰みまでのゲージを表示中か（テスト用）。</summary>
        public bool IsStuckGaugeShowing => m_Gauge != null && m_Gauge.gameObject.activeSelf;

        void OnRiseStarted() => m_RiseWarningUntil = Time.time + m_RiseWarningSeconds;

        /// <summary>床のせり上がり開始の警告を表示中か（テスト用）。</summary>
        public bool IsRiseWarningShowing => Time.time < m_RiseWarningUntil;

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
            RisingFloor.RiseStarted -= OnRiseStarted;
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
            UpdateGauge();
            if (Time.time > m_MessageUntil) m_Message.text = "";
            var game = GameManager.Instance;
            bool warn = IsRiseWarningShowing && game != null && game.State == GameState.Playing;
            m_Warning.text = warn && Mathf.Repeat(Time.time * 3f, 1f) < 0.65f ? "WARNING!" : "";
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
            if (game.IsPartnerAway)
                return $"相手を待っています（{FormatTime(game.PartnerAwaySeconds)}）\n<size=80%>{(game.AwayRole == PlayerRole.VR ? "VR" : "PC")} の接続が切れました。戻るまでゲームを止めています</size>"
                       + (game.IsAskingToLeave ? "\n<size=80%>B: 待機画面へ戻る   A: 待ち続ける</size>" : "");

            switch (game.State)
            {
                case GameState.Waiting: return "待機中";
                case GameState.GameOver: return "ゲームオーバー";
                case GameState.Cleared: return $"クリア！ {FormatTime(game.ElapsedSeconds)}\n{PersonalRecords.ResultLine(game.Mode)}\n<size=80%>A: もう一度   B: 待機画面へ</size>";
                case GameState.Ended: return $"結果: CP {game.CurrentCheckpoint + 1} / 高さ {game.MaxHeight:0}m / {FormatTime(game.ElapsedSeconds)}\n{PersonalRecords.ResultLine(game.Mode)}\n<size=80%>A: もう一度   B: 待機画面へ</size>";
            }

            // プレイ中は文字を出さない（アイテム切れはゲージで知らせる）
            return "";
        }

        void UpdateGauge()
        {
            var game = GameManager.Instance;
            var inv = VRInventory.Instance;
            bool show = game != null && game.IsSpawned && game.State == GameState.Playing && inv != null && inv.Count == 0;
            if (m_Gauge.gameObject.activeSelf != show) m_Gauge.gameObject.SetActive(show);
            if (!show) return;
            float ratio = Mathf.Clamp01((float)(game.StuckRemaining / Mathf.Max(1f, game.Rules.stuckTimeout)));
            // 左端をそろえて、残りに合わせて短くする（色は黄色から赤へ）
            m_GaugeFill.localScale = new Vector3(k_GaugeWidth * ratio / (k_GaugeWidth + 0.008f), k_GaugeHeight / (k_GaugeHeight + 0.008f), 1f);
            m_GaugeFill.localPosition = new Vector3(-0.5f * k_GaugeWidth / (k_GaugeWidth + 0.008f) + m_GaugeFill.localScale.x * 0.5f, 0f, -0.01f);
            SetQuadColor(m_GaugeFill.GetComponent<Renderer>(), Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(1f, 0.8f, 0.3f), ratio));
        }

        public static string FormatTime(double seconds)
        {
            int s = Mathf.Max(0, (int)seconds);
            return $"{s / 60:00}:{s % 60:00}";
        }
    }
}
