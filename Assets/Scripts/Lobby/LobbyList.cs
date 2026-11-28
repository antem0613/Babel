using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Unity.Services.Vivox;
using Unity.Services.Multiplayer;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;


public class LobbyList : MonoBehaviour
{
    /// <summary>
    ///  The timeout for direct join in seconds. This is the time we wait for a direct join to complete before giving up.
    ///  This is used to prevent the client from waiting indefinitely if the server is not responding.
    /// </summary>
    const float k_DirectJoinTimeout = 4.5f;

    enum ConnectionSubPanel
    {
        LobbyPanel = 0,
        CreationPanel = 1,
        ConnectionPanel = 2,
        ConnectionSuccessPanel = 3,
        ConnectionFailurePanel = 4
    }

    [SerializeField]
    string lobbySceneName = "2. Lobby";

    [Header("Lobby List")]
    [SerializeField]
    Transform m_LobbyListParent;

    [SerializeField]
    GameObject m_LobbyListPrefab;

    [SerializeField]
    Button m_RefreshButton;

    [SerializeField]
    Image m_CooldownImage;

    [SerializeField]
    float m_AutoRefreshTime = 5.0f;

    [SerializeField]
    float m_RefreshCooldownTime = .5f;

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

    [Header("Room Creation")]
    [SerializeField]
    TMP_InputField m_RoomNameText;
    [SerializeField]
    TMP_InputField m_RoomPasswordInput;

    [SerializeField]
    GameObject[] m_ConnectionSubPanels;

    VCManager m_VoiceChatManager;

    Coroutine m_UpdateLobbiesRoutine;
    Coroutine m_CooldownFillRoutine;

    private void Awake()
    {
        m_VoiceChatManager = FindFirstObjectByType<VCManager>();
        GameSession.status.Subscribe(ConnectedUpdated);
        m_CooldownImage.enabled = false;
    }

    private void Start()
    {
        NetworkGameManager.Instance.OnConnectionFailedAction += FailedToConnect;
        NetworkGameManager.Instance.OnConnectionUpdated += ConnectedUpdated;

        m_RoomNameText.text = $"{LocalPlayerData.Instance.playerName}'s Room";

        foreach (Transform t in m_LobbyListParent)
        {
            Destroy(t.gameObject);
        }
    }

    void OnEnable()
    {
        // 表示するパネルは接続状態で決める。ゲームから待機画面へ戻ってきたとき（接続したまま）や、
        // 起動画面の LAN ボタンなど一覧を通さずに接続したときも、正しい画面になる
        ToggleConnectionSubPanel(NetworkGameManager.Connected.Value ? ConnectionSubPanel.ConnectionSuccessPanel : ConnectionSubPanel.LobbyPanel);
        NetworkGameManager.Connected.Subscribe(OnConnectionStateChanged);
    }

    void OnConnectionStateChanged(bool connected)
    {
        ToggleConnectionSubPanel(connected ? ConnectionSubPanel.ConnectionSuccessPanel : ConnectionSubPanel.LobbyPanel);
    }

    private void OnDisable()
    {
        NetworkGameManager.Connected.Unsubscribe(OnConnectionStateChanged);
        HideLobbies();
    }

    private void OnDestroy()
    {
        NetworkGameManager.Connected.Unsubscribe(OnConnected);
        if (NetworkGameManager.Instance != null)
        {
            NetworkGameManager.Instance.OnConnectionFailedAction -= FailedToConnect;
            NetworkGameManager.Instance.OnConnectionUpdated -= ConnectedUpdated;
        }

        GameSession.status.Unsubscribe(ConnectedUpdated);
    }

    void WatchConnection()
    {
        // 失敗を繰り返しても購読が重ならないよう、一度外してから付ける
        NetworkGameManager.Connected.Unsubscribe(OnConnected);
        NetworkGameManager.Connected.Subscribe(OnConnected);
    }

    public void CreateLobby()
    {
        WatchConnection();
        if (string.IsNullOrEmpty(m_RoomNameText.text) || m_RoomNameText.text == "<Room Name>")
        {
            m_RoomNameText.text = $"{LocalPlayerData.Instance.playerName}'s Room";
        }
        NetworkGameManager.Instance.CreateNewLobby(m_RoomNameText.text, !string.IsNullOrEmpty(m_RoomPasswordInput.text), m_RoomPasswordInput.text);
        m_ConnectionSuccessText.text = $"Joining {m_RoomNameText.text}";
        m_ConnectionRoomNameText.text = m_RoomNameText.text;
    }

    public void CancelConnection()
    {
        NetworkGameManager.Instance.CancelMatchmaking();
    }

    /// <summary>
    /// Set the room name
    /// </summary>
    /// <param name="roomName">The name of the room</param>
    /// <remarks> This function is called from <see cref="XRIKeyboardDisplay"/>
    public void SetRoomName(string roomName)
    {
        if (!string.IsNullOrEmpty(roomName))
        {
            m_RoomNameText.text = roomName;
        }
    }

    /// <summary>
    /// Join a room by code
    /// </summary>
    /// <param name="roomCode">The room code to join</param>
    /// <remarks> This function is called from <see cref="XRIKeyboardDisplay"/>
    public void EnterRoomCode()
    {
        string roomCode = m_JoinCodeInput.text;
        string password = m_JoinPasswordInput.text;
        ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionPanel);
        WatchConnection();
        NetworkGameManager.Instance.JoinLobbyByCode(roomCode.ToUpper(), password);
        m_ConnectionSuccessText.text = $"Joining Room: {roomCode.ToUpper()}";
        m_ConnectionRoomNameText.text = $"Room: {roomCode.ToUpper()}";
    }

    public void JoinLobby(ISessionInfo Session)
    {
        ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionPanel);
        WatchConnection();
        NetworkGameManager.Instance.JoinLobbySpecific(Session);
        m_ConnectionSuccessText.text = $"Joining {Session.Name}";
        m_ConnectionRoomNameText.text = Session.Name;
    }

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

    void ToggleConnectionSubPanel(ConnectionSubPanel panel)
    {
        ToggleConnectionSubPanel((int)panel);
    }

    public void ToggleConnectionSubPanel(int panelId)
    {
        for (int i = 0; i < m_ConnectionSubPanels.Length; i++)
        {
            m_ConnectionSubPanels[i].SetActive(i == panelId);
        }


        if (panelId == 0)
        {
            ShowLobbies();
        }
        else
        {
            HideLobbies();
        }
    }

    void OnConnected(bool connected)
    {
        UtilTools.Log($"Connected to lobby: {connected}");
        if (connected)
        {
            ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionSuccessPanel);
            NetworkGameManager.Connected.Unsubscribe(OnConnected);
        }
    }

    void ConnectedUpdated(string update)
    {
        m_ConnectionUpdatedText.text = $"<b>Status:</b> {update}";
    }

    public void FailedToConnect(string reason)
    {
        NetworkGameManager.Connected.Unsubscribe(OnConnected);
        ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionFailurePanel);
        m_ConnectionFailedText.text = $"<b>Error:</b> {reason}";
    }

    public void HideLobbies()
    {
        EnableRefresh();
        if (m_UpdateLobbiesRoutine != null) StopCoroutine(m_UpdateLobbiesRoutine);
    }

    public void ShowLobbies()
    {
        UpdateLobbyDisplay();
        if (m_UpdateLobbiesRoutine != null) StopCoroutine(m_UpdateLobbiesRoutine);
        m_UpdateLobbiesRoutine = StartCoroutine(UpdateAvailableLobbies());
    }

    IEnumerator UpdateAvailableLobbies()
    {
        while (true)
        {
            yield return new WaitForSeconds(m_AutoRefreshTime);
            UpdateLobbyDisplay();
        }
    }

    void EnableRefresh()
    {
        m_CooldownImage.enabled = false;
        m_RefreshButton.interactable = true;
    }

    IEnumerator UpdateButtonCooldown()
    {
        m_RefreshButton.interactable = false;

        m_CooldownImage.enabled = true;
        for (float i = 0; i < m_RefreshCooldownTime; i += Time.deltaTime)
        {
            m_CooldownImage.fillAmount = Mathf.Clamp01(i / m_RefreshCooldownTime);
            yield return null;
        }
        EnableRefresh();
    }

    async void UpdateLobbyDisplay()
    {
        if (m_CooldownImage.enabled || (int)NetworkGameManager.CurrentConnectionState.Value < 2) return;
        if (m_CooldownFillRoutine != null) StopCoroutine(m_CooldownFillRoutine);
        m_CooldownFillRoutine = StartCoroutine(UpdateButtonCooldown());

        await System.Threading.Tasks.Task.Yield(); // Wait for the end of the frame
        if (NetworkGameManager.CurrentSessionType == SessionType.LocalOnly)
            return;

        QuerySessionsResults results;
        try
        {
            results = await MultiplayerService.Instance.QuerySessionsAsync(GameSession.GetQuickJoinFilterOptions());
        }
        catch (System.Exception e)
        {
            // 回数制限や通信エラー。次の自動更新でまた試す
            UtilTools.Log($"LobbyList: failed to query sessions: {e.Message}", 1);
            return;
        }
        if (this == null) return; // 待っている間に画面が破棄された

        foreach (Transform t in m_LobbyListParent)
        {
            Destroy(t.gameObject);
        }

        if (results != null && results.Sessions.Count > 0)
        {
            foreach (var session in results.Sessions)
            {
                if (GameSession.CheckForSessionFilter(session))
                    continue;

                if (GameSession.CheckForIncompatibilityFilter(session))
                {
                    LobbySlot newLobbyUI = Instantiate(m_LobbyListPrefab, m_LobbyListParent).GetComponent<LobbySlot>();
                    newLobbyUI.CreateNonJoinableLobbyUI(session, this, "Version Conflict");
                    continue;
                }

                if (GameSession.CanJoinLobby(session))
                {
                    LobbySlot newLobbyUI = Instantiate(m_LobbyListPrefab, m_LobbyListParent).GetComponent<LobbySlot>();
                    newLobbyUI.CreateSessionUI(session, this);
                }
            }
        }
    }

    public void HostLocalRoom()
    {
        if (NetworkGameManager.Instance.HostLocalConnection())
        {
            ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionSuccessPanel);
        }
        else
        {
            UtilTools.LogError($"Failed to host local room:");
            m_ConnectionFailedText.text = $"<b>Error:</b> Room already exists or could not be created";
            ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionFailurePanel);
        }
    }

    public void JoinLocalRoom()
    {
        if (NetworkGameManager.Instance.JoinLocalConnection())
        {
            StartCoroutine(CheckForFailedConnection());
            ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionPanel);
        }
        else
        {
            FailedToJoinLocal();
        }
    }

    void FailedToJoinLocal()
    {
        UtilTools.LogError($"Failed to join local room:");
        m_ConnectionFailedText.text = $"<b>Error:</b> Room does not exist or could not be joined";
        ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionFailurePanel);
    }

    IEnumerator CheckForFailedConnection()
    {
        yield return new WaitForSeconds(k_DirectJoinTimeout);
        if (!NetworkManager.Singleton.IsConnectedClient)
        {
            NetworkManager.Singleton.Shutdown();
            FailedToJoinLocal();
        }
        else
        {
            ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionSuccessPanel);
        }
    }

    /// <summary>
    /// Called from the UI to set the IP address for joining a direct connection.
    /// </summary>
    /// <param name="address">IP address or DNS</param>
    public void SetIP(string address)
    {
        SetIPAsync(address);
    }

    /// <summary>
    ///  Asynchronously sets the IP address for joining a direct connection.
    ///  This method validates the IP address format and resolves it to ensure it's valid.
    /// </summary>
    /// <param name="address">IP address or DNS</param>
    public virtual async void SetIPAsync(string address)
    {
        // Validate the IP address format
        var hostEntry = await System.Net.Dns.GetHostEntryAsync(address);
        if (hostEntry == null || hostEntry.AddressList.Length == 0)
        {
            UtilTools.LogError($"Failed to resolve IP address: {address}");
            m_ConnectionFailedText.text = $"<b>Error:</b> Invalid IP address";
            ToggleConnectionSubPanel(ConnectionSubPanel.ConnectionFailurePanel);
            return;
        }

        // If multiple addresses are found, log a warning as we only use the first one
        if (hostEntry.AddressList.Length > 1)
            UtilTools.LogWarning($"Multiple IP addresses found for {address}. Using the first one: {hostEntry.AddressList[0]}");

        var ipAddress = hostEntry.AddressList[0].ToString();
        var transport = (UnityTransport)NetworkManager.Singleton.NetworkConfig.NetworkTransport;
        transport.SetConnectionData(ipAddress, transport.ConnectionData.Port); // Assuming default port is 7777, change as needed
    }
}