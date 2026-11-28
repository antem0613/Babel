using System.Linq;
using System.Net;
using TMPro;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 起動画面。ロビーの前に、名前・ロール（自動 / PC / VR）・接続方法（オンライン / LAN）を決める。
/// UI は実行時に作る（PC は画面に重ねる、VR は目の前に浮かべる）。名前とロールは次回のために保存する。
/// Lobby UI のルートに付ける。
/// </summary>
public class StartScreen : MonoBehaviour
{
    enum RoleChoice { Auto = 0, PC = 1, VR = 2 }

    const string k_NameKey = "Babel.PlayerName";
    const string k_RoleKey = "Babel.RoleChoice";
    const string k_IpKey = "Babel.LanAddress";

    [Tooltip("文字入力欄の Prefab（VR のキーボード付き）。未設定ならコードで作る")]
    [SerializeField] GameObject m_InputFieldPrefab;
    [SerializeField] TMP_FontAsset m_Font;
    [SerializeField] string m_DefaultAddress = "127.0.0.1";

    [Header("VR")]
    [SerializeField] float m_VRDistance = 1.4f;
    [SerializeField] float m_VRHeightOffset = -0.15f;
    [SerializeField] float m_VRScale = 0.0016f;

    [Header("Colors")]
    [SerializeField] Color m_Background = new Color(0.08f, 0.09f, 0.12f, 0.94f);
    [SerializeField] Color m_ButtonNormal = new Color(0.22f, 0.24f, 0.3f);
    [SerializeField] Color m_ButtonSelected = new Color(0.95f, 0.72f, 0.25f);

    /// <summary>このアプリの起動中に一度決定したか（ゲームから戻ってきたときは出さない）。</summary>
    static bool s_Confirmed;

    Canvas m_Canvas;
    GameObject m_Backdrop;
    RectTransform m_Panel;
    TMP_InputField m_NameField, m_AddressField;
    TMP_Text m_Status, m_RoleHint;
    Button[] m_RoleButtons;
    Button m_OnlineButton, m_LanButton;
    GameObject m_LanRow, m_OnlineRow;
    RoleChoice m_Role;
    bool m_Lan;

    public static bool IsOpen { get; private set; }

    /// <summary>自動テストなどで起動画面を出さない。</summary>
    public static bool SkipForAutomation { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { s_Confirmed = false; IsOpen = false; }

    void Start()
    {
        if (s_Confirmed || SkipForAutomation || NetworkGameManager.Connected.Value || DebugFlags.Enabled) return;

        m_Role = (RoleChoice)PlayerPrefs.GetInt(k_RoleKey, 0);
        Build();
        ApplyRole(m_Role, initial: true);
        SetLan(NetworkGameManager.CurrentSessionType == SessionType.LocalOnly);
        RoleResolver.RoleChanged += OnRoleChanged;
        IsOpen = true;
    }

    void OnDestroy()
    {
        RoleResolver.RoleChanged -= OnRoleChanged;
        if (m_Canvas != null) Destroy(m_Canvas.gameObject);
        IsOpen = false;
    }

    // ------------------------------------------------------------------
    // 決定
    // ------------------------------------------------------------------

    void ApplyName()
    {
        var name = string.IsNullOrWhiteSpace(m_NameField.text) ? "Player" : m_NameField.text.Trim();
        PlayerPrefs.SetString(k_NameKey, name);
        if (LocalPlayerData.Instance != null) LocalPlayerData.Instance.SetPlayerName(name);
        NetworkGameManager.LocalPlayerName.Value = name;
        foreach (var list in ActiveLobbyLists()) list.SetRoomName($"{name}'s Room");
    }

    void ConfirmOnline()
    {
        ApplyName();
        Close();
    }

    void HostLan()
    {
        ApplyName();
        if (!SwitchToLan()) return;
        var list = ActiveLobbyLists().FirstOrDefault();
        Close();
        if (list != null) list.HostLocalRoom();
        else NetworkGameManager.Instance.HostLocalConnection();
    }

    void JoinLan()
    {
        ApplyName();
        if (!SwitchToLan()) return;

        var address = string.IsNullOrWhiteSpace(m_AddressField.text) ? m_DefaultAddress : m_AddressField.text.Trim();
        if (!IPAddress.TryParse(address, out _))
        {
            try
            {
                var entry = Dns.GetHostEntry(address);
                address = entry.AddressList.First(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).ToString();
            }
            catch (System.Exception)
            {
                SetStatus($"アドレス「{address}」が見つかりません");
                return;
            }
        }
        PlayerPrefs.SetString(k_IpKey, address);
        var transport = NetworkManager.Singleton.NetworkConfig.NetworkTransport as UnityTransport;
        if (transport != null) transport.SetConnectionData(address, transport.ConnectionData.Port);

        var list = ActiveLobbyLists().FirstOrDefault();
        Close();
        if (list != null) list.JoinLocalRoom();
        else NetworkGameManager.Instance.JoinLocalConnection();
    }

    bool SwitchToLan()
    {
        var session = NetworkGameManager.Instance != null ? NetworkGameManager.Instance.sessionManager : null;
        if (session == null || !session.UseLocalOnly())
        {
            SetStatus("LAN に切り替えられませんでした（接続中は切り替えられません）");
            return false;
        }
        return true;
    }

    void Close()
    {
        s_Confirmed = true;
        IsOpen = false;
        PlayerPrefs.Save();
        if (m_Canvas != null) m_Canvas.gameObject.SetActive(false);
    }

    static LobbyList[] ActiveLobbyLists() =>
        FindObjectsByType<LobbyList>(FindObjectsSortMode.None).Where(l => l.isActiveAndEnabled).ToArray();

    // ------------------------------------------------------------------
    // ロール
    // ------------------------------------------------------------------

    void ApplyRole(RoleChoice choice, bool initial = false)
    {
        m_Role = choice;
        PlayerPrefs.SetInt(k_RoleKey, (int)choice);
        var role = choice == RoleChoice.Auto ? RoleResolver.DetectedRole : choice == RoleChoice.PC ? PlayerRole.PC : PlayerRole.VR;

        string hint = choice == RoleChoice.Auto ? $"自動: {(role == PlayerRole.VR ? "VR 機器を検出" : "VR 機器なし")} → {role}" : "";
        if (role == PlayerRole.VR && !RoleResolver.IsXRDeviceActive && !RoleResolver.TryStartXR())
            hint = "VR 機器が見つかりません。HMD をつないでからもう一度選んでください";
        if (role == PlayerRole.PC) RoleResolver.StopXRIfRunning();

        if (initial && choice == RoleChoice.Auto && !RoleResolver.HasOverride)
        {
            // 起動時の自動判定のまま。UI は既に合っている
        }
        else
        {
            RoleResolver.SetOverride(role);
        }

        if (m_RoleHint != null) m_RoleHint.text = hint;
        for (int i = 0; i < m_RoleButtons.Length; i++) Highlight(m_RoleButtons[i], i == (int)choice);
    }

    void OnRoleChanged(PlayerRole role) => PlaceCanvas();

    void SetLan(bool lan)
    {
        m_Lan = lan;
        Highlight(m_OnlineButton, !lan);
        Highlight(m_LanButton, lan);
        m_LanRow.SetActive(lan);
        m_OnlineRow.SetActive(!lan);
        SetStatus(lan ? "同じネットワークにいる相手と直接つなぎます。片方がホストになります。" : "部屋の一覧から選ぶか、部屋を作ります。");
    }

    void SetStatus(string text)
    {
        if (m_Status != null) m_Status.text = text;
    }

    void Highlight(Button b, bool on)
    {
        if (b == null) return;
        var img = b.GetComponent<Image>();
        img.color = on ? m_ButtonSelected : m_ButtonNormal;
        var label = b.GetComponentInChildren<TMP_Text>();
        if (label != null) label.color = on ? Color.black : Color.white;
    }

    // ------------------------------------------------------------------
    // UI 構築
    // ------------------------------------------------------------------

    void Build()
    {
        var canvasGo = new GameObject("Start Screen", typeof(RectTransform));
        m_Canvas = canvasGo.AddComponent<Canvas>();
        canvasGo.AddComponent<CanvasScaler>();
        canvasGo.AddComponent<GraphicRaycaster>();
        // VR の手のレイで押せるように
        var tracked = System.Type.GetType("UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster, Unity.XR.Interaction.Toolkit");
        if (tracked != null) canvasGo.AddComponent(tracked);

        // 後ろのロビーを隠し、クリックも通さない
        var blocker = NewRect("Backdrop", canvasGo.transform, Vector2.zero);
        blocker.anchorMin = Vector2.zero;
        blocker.anchorMax = Vector2.one;
        blocker.offsetMin = new Vector2(-4000, -4000);
        blocker.offsetMax = new Vector2(4000, 4000);
        blocker.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.82f);
        m_Backdrop = blocker.gameObject;

        m_Panel = NewRect("Panel", canvasGo.transform, new Vector2(760, 720));
        var bg = m_Background;
        bg.a = 1f;
        m_Panel.gameObject.AddComponent<Image>().color = bg;
        var layout = m_Panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(40, 40, 32, 32);
        layout.spacing = 14;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;

        MakeText(m_Panel, "バベル", 52, FontStyles.Bold, 70);

        MakeText(m_Panel, "名前", 24, FontStyles.Normal, 30);
        m_NameField = MakeInput(m_Panel, PlayerPrefs.GetString(k_NameKey, LocalPlayerData.Instance != null ? LocalPlayerData.Instance.playerName : "Player"));

        MakeText(m_Panel, "ロール", 24, FontStyles.Normal, 30);
        var roleRow = Row(m_Panel, 56);
        m_RoleButtons = new[]
        {
            MakeButton(roleRow, "自動", () => ApplyRole(RoleChoice.Auto)),
            MakeButton(roleRow, "PC", () => ApplyRole(RoleChoice.PC)),
            MakeButton(roleRow, "VR", () => ApplyRole(RoleChoice.VR)),
        };
        m_RoleHint = MakeText(m_Panel, "", 18, FontStyles.Italic, 26);

        MakeText(m_Panel, "接続", 24, FontStyles.Normal, 30);
        var modeRow = Row(m_Panel, 56);
        m_OnlineButton = MakeButton(modeRow, "オンライン", () => SetLan(false));
        m_LanButton = MakeButton(modeRow, "LAN（直接）", () => SetLan(true));

        m_OnlineRow = Row(m_Panel, 64).gameObject;
        MakeButton(m_OnlineRow.transform, "ロビーへ", ConfirmOnline);

        var lan = NewRect("LAN", m_Panel, new Vector2(0, 130));
        lan.gameObject.AddComponent<LayoutElement>().preferredHeight = 130;
        var lanLayout = lan.gameObject.AddComponent<VerticalLayoutGroup>();
        lanLayout.spacing = 10;
        lanLayout.childControlHeight = true;
        lanLayout.childControlWidth = true;
        lanLayout.childForceExpandHeight = false;
        m_LanRow = lan.gameObject;
        m_AddressField = MakeInput(lan, PlayerPrefs.GetString(k_IpKey, m_DefaultAddress));
        var lanButtons = Row(lan, 56);
        MakeButton(lanButtons, "ホストになる", HostLan);
        MakeButton(lanButtons, "このアドレスに参加", JoinLan);

        m_Status = MakeText(m_Panel, "", 20, FontStyles.Normal, 56);
        m_Status.color = new Color(1f, 0.9f, 0.6f);

        PlaceCanvas();
    }

    /// <summary>PC は画面に重ね、VR は目の前に浮かべる。</summary>
    void PlaceCanvas()
    {
        if (m_Canvas == null) return;
        var rt = (RectTransform)m_Canvas.transform;
        if (RoleResolver.IsVR)
        {
            m_Canvas.renderMode = RenderMode.WorldSpace;
            if (m_Backdrop != null) m_Backdrop.SetActive(false); // VR では視界を覆わない
            var cam = Camera.main;
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null && origin.Camera != null) cam = origin.Camera;
            m_Canvas.worldCamera = cam;
            rt.sizeDelta = m_Panel.sizeDelta + new Vector2(80, 80);
            rt.localScale = Vector3.one * m_VRScale;
            if (cam != null)
            {
                var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
                if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
                rt.position = cam.transform.position + forward * m_VRDistance + Vector3.up * m_VRHeightOffset;
                rt.rotation = Quaternion.LookRotation(forward, Vector3.up);
            }
        }
        else
        {
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            if (m_Backdrop != null) m_Backdrop.SetActive(true);
            m_Canvas.sortingOrder = 500;
            rt.localScale = Vector3.one;
            var scaler = m_Canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 1000);
        }
    }

    RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size;
        return rt;
    }

    Transform Row(Transform parent, float height)
    {
        var rt = NewRect("Row", parent, new Vector2(0, height));
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        return rt;
    }

    TMP_Text MakeText(Transform parent, string text, float size, FontStyles style, float height)
    {
        var rt = NewRect("Text", parent, new Vector2(0, height));
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (m_Font != null) t.font = m_Font;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = Color.white;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    Button MakeButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
    {
        var rt = NewRect(label, parent, new Vector2(160, 56));
        var img = rt.gameObject.AddComponent<Image>();
        img.color = m_ButtonNormal;
        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.onClick.AddListener(onClick);
        var t = MakeText(rt, label, 24, FontStyles.Bold, 56);
        t.alignment = TextAlignmentOptions.Center;
        var trt = t.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        return b;
    }

    TMP_InputField MakeInput(Transform parent, string initial)
    {
        TMP_InputField field;
        if (m_InputFieldPrefab != null)
        {
            var go = Instantiate(m_InputFieldPrefab, parent);
            field = go.GetComponentInChildren<TMP_InputField>(true);
            go.AddComponent<LayoutElement>().preferredHeight = 60;
        }
        else
        {
            var rt = NewRect("Input", parent, new Vector2(0, 60));
            rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
            rt.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.92f);
            var area = NewRect("Text Area", rt, Vector2.zero);
            area.anchorMin = Vector2.zero;
            area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(14, 6);
            area.offsetMax = new Vector2(-14, -6);
            area.gameObject.AddComponent<RectMask2D>();
            var text = NewRect("Text", area, Vector2.zero).gameObject.AddComponent<TextMeshProUGUI>();
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            if (m_Font != null) text.font = m_Font;
            text.fontSize = 26;
            text.color = Color.black;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            field = rt.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.textComponent = text;
        }
        if (m_Font != null) field.fontAsset = m_Font;
        field.text = initial;
        return field;
    }
}
