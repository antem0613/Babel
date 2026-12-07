using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Services.Vivox;
using Unity.Services.Multiplayer;

/// <summary>
/// ロビー画面（名前・一覧・作成・接続中・待機・失敗のパネル）の表示。PC 用と VR 用の UI にそれぞれ 1 つずつある。
/// 一覧にはオンラインの部屋と LAN の部屋を区別せずに出す。作成は「オンラインで作る」「LAN で作る」の 2 つ。
/// 状態と操作は <see cref="LobbyController"/> が持ち、ここは表示とボタンの受け口だけ。
/// 公開メソッドの名前はプレハブ・シーンのボタンから呼ばれているので変えない。
/// </summary>
public class LobbyList : MonoBehaviour
{
    enum ConnectionSubPanel
    {
        LobbyPanel = 0,
        CreationPanel = 1,
        ConnectionPanel = 2,
        ConnectionSuccessPanel = 3,
        ConnectionFailurePanel = 4
    }

    [Header("Lobby List")]
    [SerializeField]
    Transform m_LobbyListParent;

    [SerializeField]
    GameObject m_LobbyListPrefab;

    [SerializeField]
    Button m_RefreshButton;

    [SerializeField]
    Image m_CooldownImage;

    [Header("Join By Code")]
    [SerializeField]
    TMP_InputField m_JoinCodeInput;
    [SerializeField]
    TMP_InputField m_JoinPasswordInput;

    [Header("Connection Texts")]
    [SerializeField]
    TMP_Text m_ConnectionUpdatedText;

    [SerializeField]
    TMP_Text m_ConnectionSuccessText;

    [SerializeField]
    TMP_Text m_ConnectionFailedText;
    [SerializeField]
    TMP_Text m_ConnectionRoomNameText;

    [Header("Player")]
    [Tooltip("自分の名前の入力欄（編集を終えたら保存）")]
    [SerializeField]
    TMP_InputField m_PlayerNameInput;

    [Header("Room Creation")]
    [SerializeField]
    TMP_InputField m_RoomNameText;
    [SerializeField]
    TMP_InputField m_RoomPasswordInput;

    [SerializeField]
    GameObject[] m_ConnectionSubPanels;

    VCManager m_VoiceChatManager;

    /// <summary>一覧から「部屋を作る」パネルを開いている（この画面だけの状態）</summary>
    bool m_ShowCreation;
    string m_AppliedRoomName;

    /// <summary>購読した相手（外すときに同じものから外すため保持する）</summary>
    LobbyController m_Subscribed;

    // 「戻りますか？」は失敗のパネルを使い回す。OK ボタンを「戻る」にし、その複製を「やめる」にする
    Button m_FailureOk;
    TMP_Text m_FailureOkLabel;
    string m_FailureOkText;
    Vector2 m_FailureOkPosition;
    Vector2 m_FailureOkSize;
    Button m_RejoinNo;
    TMP_Text m_FailureTitle;
    string m_FailureTitleText;

    static LobbyController Controller => LobbyController.Instance;

    void Awake()
    {
        m_VoiceChatManager = FindFirstObjectByType<VCManager>();
        if (m_CooldownImage != null) m_CooldownImage.enabled = false;
        foreach (Transform t in m_LobbyListParent) Destroy(t.gameObject);
        SetupRejoinButtons();
    }

    /// <summary>失敗のパネルに「戻る / やめる」の 2 つのボタンを用意する（ふだんは OK だけ）。</summary>
    void SetupRejoinButtons()
    {
        int index = (int)ConnectionSubPanel.ConnectionFailurePanel;
        if (m_ConnectionSubPanels == null || m_ConnectionSubPanels.Length <= index || m_ConnectionSubPanels[index] == null) return;
        m_FailureOk = m_ConnectionSubPanels[index].GetComponentInChildren<Button>(true);
        if (m_FailureOk == null) return;
        m_FailureOkLabel = m_FailureOk.GetComponentInChildren<TMP_Text>(true);
        m_FailureOkText = m_FailureOkLabel != null ? m_FailureOkLabel.text : "";
        var okRect = (RectTransform)m_FailureOk.transform;
        m_FailureOkPosition = okRect.anchoredPosition;
        m_FailureOkSize = okRect.sizeDelta;
        // 見出し（「Connection Failed」）も、聞いているときは書き換える
        foreach (var t in m_ConnectionSubPanels[index].GetComponentsInChildren<TMP_Text>(true))
            if (t != m_ConnectionFailedText && !t.transform.IsChildOf(m_FailureOk.transform) && t.text.Contains("Failed")) { m_FailureTitle = t; break; }
        m_FailureTitleText = m_FailureTitle != null ? m_FailureTitle.text : "";
        m_FailureOk.onClick.AddListener(() => { if (Controller.Phase == LobbyPhase.RejoinPrompt) Controller.AcceptRejoin(); });

        m_RejoinNo = Instantiate(m_FailureOk, m_FailureOk.transform.parent);
        m_RejoinNo.name = "Rejoin No";
        // 複製にはプレハブで付けた「一覧へ戻る」も付いてくるが、聞いている間は何もしないので害は無い
        m_RejoinNo.onClick.AddListener(() => Controller.DeclineRejoin());
        var label = m_RejoinNo.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = "やめる";
        m_RejoinNo.gameObject.SetActive(false);
    }

    /// <summary>失敗のパネルのボタンを、聞いているとき（戻る / やめる）とふだん（OK）で切り替える。</summary>
    void RenderRejoinButtons(bool asking)
    {
        if (m_FailureOk == null || m_RejoinNo == null) return;
        var okRect = (RectTransform)m_FailureOk.transform;
        var noRect = (RectTransform)m_RejoinNo.transform;
        // 2 つ並べるときは少し細くして、パネルからはみ出さないようにする
        var size = asking ? new Vector2(m_FailureOkSize.x * 0.8f, m_FailureOkSize.y) : m_FailureOkSize;
        okRect.sizeDelta = size;
        noRect.sizeDelta = size;
        float shift = asking ? okRect.rect.width * 0.56f : 0f;
        okRect.anchoredPosition = m_FailureOkPosition - new Vector2(shift, 0f);
        noRect.anchoredPosition = m_FailureOkPosition + new Vector2(shift, 0f);
        m_RejoinNo.gameObject.SetActive(asking);
        if (m_FailureOkLabel != null) m_FailureOkLabel.text = asking ? "戻る" : m_FailureOkText;
        if (m_FailureTitle != null) m_FailureTitle.text = asking ? "接続が切れました" : m_FailureTitleText;
    }

    void OnEnable()
    {
        if (m_PlayerNameInput != null)
        {
            m_PlayerNameInput.text = Controller.PlayerName;
            m_PlayerNameInput.onEndEdit.AddListener(SetPlayerName);
        }
        m_Subscribed = Controller;
        m_Subscribed.Changed += Render;
        m_Subscribed.SessionsChanged += RenderSessions;
        m_Subscribed.BeginBrowsing();
        m_ShowCreation = false;
        Render();
        RenderSessions();
    }

    void OnDisable()
    {
        if (m_PlayerNameInput != null) m_PlayerNameInput.onEndEdit.RemoveListener(SetPlayerName);
        // 終了時に Instance を作り直さないよう、購読した相手から外す
        if (m_Subscribed == null) return;
        m_Subscribed.Changed -= Render;
        m_Subscribed.SessionsChanged -= RenderSessions;
        m_Subscribed.EndBrowsing();
        m_Subscribed = null;
    }

    void Update()
    {
        if (m_RefreshButton == null || m_CooldownImage == null) return;
        bool ready = Controller.CanRefresh;
        m_RefreshButton.interactable = ready;
        m_CooldownImage.enabled = !ready;
        if (!ready) m_CooldownImage.fillAmount = Controller.RefreshCooldown01;
    }

    // ------------------------------------------------------------------
    // 表示
    // ------------------------------------------------------------------

    void Render()
    {
        if (this == null) return; // 破棄済み（念のため）
        var c = Controller;
        var panel = c.Phase switch
        {
            LobbyPhase.Connecting => ConnectionSubPanel.ConnectionPanel,
            LobbyPhase.Connected => ConnectionSubPanel.ConnectionSuccessPanel,
            LobbyPhase.Failed => ConnectionSubPanel.ConnectionFailurePanel,
            LobbyPhase.RejoinPrompt => ConnectionSubPanel.ConnectionFailurePanel,
            _ => m_ShowCreation ? ConnectionSubPanel.CreationPanel : ConnectionSubPanel.LobbyPanel,
        };
        for (int i = 0; i < m_ConnectionSubPanels.Length; i++)
            if (m_ConnectionSubPanels[i] != null) m_ConnectionSubPanels[i].SetActive(i == (int)panel);

        if (m_ConnectionUpdatedText != null) m_ConnectionUpdatedText.text = $"<b>Status:</b> {c.StatusText}";
        bool asking = c.Phase == LobbyPhase.RejoinPrompt;
        if (m_ConnectionFailedText != null) m_ConnectionFailedText.text = asking ? c.RejoinPromptText : $"<b>Error:</b> {c.FailureText}";
        RenderRejoinButtons(asking);
        if (m_ConnectionSuccessText != null && !string.IsNullOrEmpty(c.JoiningText)) m_ConnectionSuccessText.text = c.JoiningText;
        if (m_ConnectionRoomNameText != null && !string.IsNullOrEmpty(c.RoomLabel)) m_ConnectionRoomNameText.text = c.RoomLabel;

        // 部屋名の初期値（起動画面で名前を決めたときなど）。入力中の文字は上書きしない
        if (m_RoomNameText != null && c.RoomName != m_AppliedRoomName)
        {
            m_AppliedRoomName = c.RoomName;
            m_RoomNameText.text = c.RoomName;
        }
    }

    void RenderSessions()
    {
        if (this == null || m_LobbyListParent == null) return;
        foreach (Transform t in m_LobbyListParent) Destroy(t.gameObject);
        foreach (var entry in Controller.Sessions)
        {
            var slot = Instantiate(m_LobbyListPrefab, m_LobbyListParent).GetComponent<LobbySlot>();
            slot.Setup(entry, this);
        }
    }

    // ------------------------------------------------------------------
    // ボタンから
    // ------------------------------------------------------------------

    /// <summary>オンラインで部屋を作る。</summary>
    public void CreateLobby()
    {
        Controller.CreateRoom(m_RoomNameText.text, m_RoomPasswordInput.text);
    }

    /// <summary>LAN（同じネットワーク）で部屋を作る。パスワードは使わない。</summary>
    public void CreateLanLobby()
    {
        Controller.CreateLanRoom(m_RoomNameText != null ? m_RoomNameText.text : null);
    }

    /// <summary>名前欄から。</summary>
    public void SetPlayerName(string playerName)
    {
        Controller.SetPlayerName(playerName);
        if (m_PlayerNameInput != null && m_PlayerNameInput.text != Controller.PlayerName) m_PlayerNameInput.SetTextWithoutNotify(Controller.PlayerName);
    }

    public void CancelConnection()
    {
        Controller.Cancel();
    }

    /// <remarks>XRIKeyboardDisplay からも呼ばれる</remarks>
    public void SetRoomName(string roomName)
    {
        Controller.SetRoomName(roomName);
    }

    /// <remarks>XRIKeyboardDisplay からも呼ばれる</remarks>
    public void EnterRoomCode()
    {
        Controller.JoinByCode(m_JoinCodeInput.text, m_JoinPasswordInput.text);
    }

    public void JoinLobby(ISessionInfo session)
    {
        Controller.JoinSession(session);
    }

    /// <summary>一覧の部屋に入る（オンラインか LAN かは部屋に合わせる）。</summary>
    public void JoinEntry(LobbyEntry entry)
    {
        Controller.JoinEntry(entry);
    }

    /// <summary>
    /// ボタンからのパネル切り替え。一覧（0）と作成（1）だけはこの画面で決め、
    /// 接続中・待機・失敗は接続状態から決まるのでここでは変えない。
    /// </summary>
    public void ToggleConnectionSubPanel(int panelId)
    {
        if (panelId == (int)ConnectionSubPanel.LobbyPanel)
        {
            m_ShowCreation = false;
            Controller.DismissFailure();
        }
        else if (panelId == (int)ConnectionSubPanel.CreationPanel)
        {
            m_ShowCreation = true;
        }
        Render();
    }

    public void ShowLobbies()
    {
        Controller.RefreshSessions();
    }

    public void HideLobbies()
    {
    }

    /// <summary>以前の「LAN でホスト」ボタン用。<see cref="CreateLanLobby"/> と同じ。</summary>
    public void HostLocalRoom()
    {
        CreateLanLobby();
    }

    // ------------------------------------------------------------------
    // ボイスチャットの設定（UI から）
    // ------------------------------------------------------------------

    public void SetVoiceChatAudidibleDistance(int audibleDistance)
    {
        if (audibleDistance <= m_VoiceChatManager.ConversationalDistance)
        {
            audibleDistance = m_VoiceChatManager.ConversationalDistance + 1;
        }
        m_VoiceChatManager.AudibleDistance = audibleDistance;
    }

    public void SetVoiceChatConversationalDistance(int conversationalDistance)
    {
        m_VoiceChatManager.ConversationalDistance = conversationalDistance;
    }

    public void SetVoiceChatAudioFadeIntensity(float fadeIntensity)
    {
        m_VoiceChatManager.AudioFadeIntensity = fadeIntensity;
    }

    public void SetVoiceChatAudioFadeModel(int fadeModel)
    {
        m_VoiceChatManager.AudioFadeModel = (AudioFadeModel)fadeModel;
    }
}
