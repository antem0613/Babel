using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Lobbies;
using Unity.Services.Multiplayer;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;
using Cysharp.Threading.Tasks;

public enum SessionType
{
    DistributedAuthority,
    LocalOnly,
}

public class GameSession : MonoBehaviour
{
    public const string k_JoinCodeKeyIdentifier = "j";
    public const string k_RegionKeyIdentifier = "r";
    public const string k_BuildIdKeyIdentifier = "b";
    public const string k_SceneKeyIdentifier = "s";
    public const string k_EditorKeyIdentifier = "e";
    public const string k_HostRoleKeyIdentifier = "HostRole";
    /// <summary>各プレイヤーのロール（プレイヤープロパティ）。同じロール同士が同じ部屋に入らないよう確認に使う。</summary>
    public const string k_RoleKeyIdentifier = "Role";
    public const string k_PlayerNameKeyIdentifier = "PlayerName";
    /// <summary>
    /// ゲーム中に接続が切れた人の戻りを待っている間、その人の ID（<see cref="PlayerIdentity"/>）を入れる部屋のプロパティ。
    /// 空でなければ、その人しか入れない（一覧では「入れません」と出す）。
    /// </summary>
    public const string k_ReservedKeyIdentifier = "Reserved";
    /// <summary>プレイヤーの ID（プレイヤープロパティ）。</summary>
    public const string k_PlayerKeyIdentifier = "Key";

    /// <summary>部屋に入れる人の制限（空なら制限なし）。部屋の主が替わったら、新しい主が書き直す。</summary>
    string m_Reserved = "";

    public SessionType sessionType => m_sessionType;

    [SerializeField, Tooltip("The type of session to create.")]
    SessionType m_sessionType = SessionType.DistributedAuthority;

    [Tooltip("This will hide editor created rooms from external builds.\nNOTE: This will not hide editor created rooms from other editors.")]
    public bool hideEditorFromLobby = false;


    // Action that gets invoked when you fail to connect to a lobby. Primarily used for noting failure messages.
    public Action<string> OnSessionFailed;

    public ISession currentSession => m_CurrentSession;
    ISession m_CurrentSession;

    /// <summary>
    /// Subscribe to this bindable string for status updates from this class
    /// </summary>
    public static IReadOnlyBindableVariable<string> status
    {
        get => m_status;
    }
    readonly static BindableVariable<string> m_status = new("");

    const string k_DebugPrepend = "<color=#EC0CFA>[Lobby Manager]</color> ";

    UnityTransport m_DATransport;
    UnityTransport m_LocalTransport;

    void Awake()
    {
        if (!Application.isEditor)
        {
            hideEditorFromLobby = false;
        }

        // If no internet connection, force session type to be local only
        if (sessionType == SessionType.DistributedAuthority && Application.internetReachability == NetworkReachability.NotReachable)
        {
            UtilTools.Log($"{k_DebugPrepend}Distributed Authority request, but no internet connection detected. Falling back to Local Only connection. Please check your network settings.", 1);
            m_sessionType = SessionType.LocalOnly;
        }
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        if (sessionType == SessionType.LocalOnly)
            SetupLocalTransport();
    }


    /// <summary>
    /// LAN（直接接続）に切り替える。接続前にだけ使える。オンライン用の Transport は残しておき、<see cref="UseOnline"/> で戻せる。
    /// </summary>
    public bool UseLocalOnly()
    {
        if (m_sessionType == SessionType.LocalOnly && m_LocalTransport != null) return true;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) return false;
        m_sessionType = SessionType.LocalOnly;
        SetupLocalTransport();
        return true;
    }

    /// <summary>
    /// オンライン（Distributed Authority）に戻す。接続前にだけ使える。インターネットにつながっていなければ失敗。
    /// </summary>
    public bool UseOnline()
    {
        if (m_sessionType == SessionType.DistributedAuthority) return true;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) return false;
        if (Application.internetReachability == NetworkReachability.NotReachable) return false;
        if (m_DATransport == null && !NetworkManager.Singleton.gameObject.TryGetComponent(out m_DATransport)) return false;
        m_sessionType = SessionType.DistributedAuthority;
        NetworkManager.Singleton.NetworkConfig.NetworkTransport = m_DATransport;
        if (TryGetComponent(out VCManager voiceChatManager)) voiceChatManager.enabled = true;
        return true;
    }

    void SetupLocalTransport()
    {
        // ボイスチャットは LAN では使えないので止める（オンラインに戻すと再開）
        if (TryGetComponent(out VCManager voiceChatManager))
        {
            voiceChatManager.enabled = false;
            UtilTools.LogWarning($"{k_DebugPrepend}VoiceChatManager is not supported in {sessionType} sessions. Disabling it.");
        }

        // オンライン用の Transport（最初からある方）は残す。オンラインのセッションは最初の UnityTransport を使うので、
        // LAN 用は後ろに足し、NetworkManager が使う方だけ切り替える
        if (m_DATransport == null && !NetworkManager.Singleton.gameObject.TryGetComponent(out m_DATransport))
        {
            UtilTools.LogError($"{k_DebugPrepend}No Unity Transport found.");
            return;
        }
        if (m_LocalTransport == null)
        {
            m_LocalTransport = NetworkManager.Singleton.gameObject.AddComponent<UnityTransport>();
            m_LocalTransport.ConnectionData = m_DATransport.ConnectionData;
            m_LocalTransport.ConnectionData.ServerListenAddress = "0.0.0.0";
        }
        NetworkManager.Singleton.NetworkConfig.NetworkTransport = m_LocalTransport;
    }

    /// <summary>
    /// Joins a lobby.
    /// </summary>
    /// <param name="sessionInfo">Lobby to join.</param>
    /// <param name="roomCode">Lobby Code to join with.</param>
    /// <returns>Returns the Lobby.</returns>
    public async UniTask<ISession> JoinLobby(ISessionInfo sessionInfo = null, string roomCode = null, string password=null)
    {
        try
        {
            var options = new JoinSessionOptions { PlayerProperties = CreatePlayerProperties() };
            if (!string.IsNullOrEmpty(password)) options.Password = password;

            if (sessionInfo != null)     // Check for session info
            {
                m_status.Value = "Connecting To Room: " + sessionInfo.Name;
                StopAllCoroutines();
                StartCoroutine(PlayConnectionMessage());
                m_CurrentSession = await MultiplayerService.Instance.JoinSessionByIdAsync(sessionInfo.Id, options);
            }
            else if (!string.IsNullOrEmpty(roomCode)) // Check for room code
            {
                m_status.Value = "Connecting To Room Code: " + roomCode;
                StopAllCoroutines();
                StartCoroutine(PlayConnectionMessage());
                m_CurrentSession = await MultiplayerService.Instance.JoinSessionByCodeAsync(roomCode, options);
            }
            else return null;

            // 違うビルドの部屋には入れない（コード参加では一覧の絞り込みを通らないので、入ったあとで確かめる）
            if (!IsSameBuild(m_CurrentSession.Properties))
            {
                string build = BuildOf(m_CurrentSession);
                await LeaveSession();
                OnSessionFailed?.Invoke(BuildIdentity.MismatchReason(build, BuildIdentity.Current));
                return null;
            }

            // 接続が切れた人の戻りを待っている部屋には、その人しか入れない
            if (IsReservedForOther(m_CurrentSession.Properties))
            {
                await LeaveSession();
                OnSessionFailed?.Invoke("この部屋は、接続が切れたプレイヤーが戻るのを待っています。");
                return null;
            }

            // コード参加では一覧の絞り込みを通らないので、入ったあとで同じロールのプレイヤーがいないか確かめる
            if (HasSameRolePlayer(m_CurrentSession))
            {
                var role = RoleResolver.Current;
                await LeaveSession();
                OnSessionFailed?.Invoke($"この部屋には既に {role} のプレイヤーがいます。{(role == PlayerRole.PC ? "VR" : "PC")} のプレイヤーが作った部屋に入ってください。");
                return null;
            }

            ConnectedToSession();

            return m_CurrentSession;

        }
        catch (Exception e)
        {
            string failureMessage = "Failed to Join Lobby.";
            UtilTools.Log($"{k_DebugPrepend}{e.Message}", 1);

            if (e is LobbyServiceException)
            {
                string message = e.Message.ToLower();

                if (message.Contains("Rate limit".ToLower()))
                    failureMessage = "Rate limit exceeded. Please try again later.";
                else if (message.Contains("Lobby not found".ToLower()))
                    failureMessage = "Lobby not found. Please try a new Lobby.";
                else
                    failureMessage = e.Message;
            }
            UtilTools.Log($"{k_DebugPrepend}{failureMessage}\n\n{e}", 1);
            OnSessionFailed?.Invoke($"{failureMessage}");
            return null;
        }
    }

    /// <summary>
    /// 接続が切れた部屋に、部屋の ID で入り直す。前の参加が残っていれば先に抜けてから入る。
    /// 入れなければ null（失敗の通知は出さない。呼んだ側がくり返すか決める）。
    /// </summary>
    public async UniTask<ISession> RejoinById(string sessionId)
    {
        if (m_CurrentSession != null)
        {
            try { await LeaveSession(); }
            catch (Exception e) { UtilTools.Log($"{k_DebugPrepend}Leave before rejoin failed: {e.Message}", 1); }
            m_CurrentSession = null;
        }
        try
        {
            m_status.Value = "Rejoining room";
            var options = new JoinSessionOptions { PlayerProperties = CreatePlayerProperties() };
            m_CurrentSession = await MultiplayerService.Instance.JoinSessionByIdAsync(sessionId, options);
            // ビルドを入れ替えたあとは、前の部屋には戻れない
            if (!IsSameBuild(m_CurrentSession.Properties))
            {
                UtilTools.Log($"{k_DebugPrepend}Rejoin refused: build {BuildOf(m_CurrentSession)} / mine {BuildIdentity.Current}", 1);
                await LeaveSession();
                return null;
            }
            if (HasSameRolePlayer(m_CurrentSession))
            {
                await LeaveSession();
                return null;
            }
            ConnectedToSession();
            return m_CurrentSession;
        }
        catch (Exception e)
        {
            UtilTools.Log($"{k_DebugPrepend}Rejoin failed: {e.Message}", 1);
            m_CurrentSession = null;
            return null;
        }
    }

    /// <summary>
    /// This function will try to create a lobby and host a networked session.
    /// </summary>
    /// <returns></returns>
    public async UniTask<ISession> CreateSession(string roomName = null, bool isPrivate = false, string password = null)
    {
        string sessionName = roomName;
        string sessionPassword = password;

        if (string.IsNullOrEmpty(sessionName))
            sessionName = $"{LocalPlayerData.Instance.playerName}'s Room";

        try
        {
            m_status.Value = "Connecting To Room: " + sessionName;
            try
            {
                Debug.Log($"{k_DebugPrepend}Creating or Joining Session: {sessionName}, Private: {isPrivate}, Password: {sessionPassword != null}");
                var options = GetSessionOptions(sessionName, isPrivate, sessionPassword).WithDistributedAuthorityNetwork();
                Guid sessionId = Guid.NewGuid();

                Debug.Log($"{k_DebugPrepend}Session Options Created. Creating or Joining Session...");
                StopAllCoroutines();
                StartCoroutine(PlayConnectionMessage());

                Debug.Log($"{k_DebugPrepend}Session ID: {sessionId}");
                m_CurrentSession = await MultiplayerService.Instance.CreateOrJoinSessionAsync(sessionId.ToString(), options);

                Debug.Log($"{k_DebugPrepend}Created or Joined Session: {sessionName}");
                ConnectedToSession();
            }
            catch (Exception e)
            {
                string failureMessage = $"Failed to connect to {sessionName}. Please try again.";
                UtilTools.Log($"{k_DebugPrepend}{failureMessage}\n\n{e}", 1);
                // Debug.LogWarning($"[XRMPT] {failureMessage}\n\n{e}");
                OnSessionFailed?.Invoke(failureMessage);
                return null;
            }

            return m_CurrentSession;
        }
        catch (Exception e)
        {
            string failureMessage = "Failed to Create Lobby. Please try again.";
            UtilTools.Log($"{k_DebugPrepend}{failureMessage}\n\n{e}", 1);
            // Debug.LogWarning($"[XRMPT] {failureMessage}\n\n{e}");
            OnSessionFailed?.Invoke(failureMessage);
            return null;
        }
    }

    SessionOptions GetSessionOptions(string lobbyName, bool isPrivate = false, string password = null)
    {
        SessionOptions options;

        if (!string.IsNullOrEmpty(password))
        {
            Debug.Log($"{k_DebugPrepend}Creating Session Options with Password.");
            options = new SessionOptions()
            {
                Name = lobbyName,
                Password = password,
                MaxPlayers = 2,
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { k_BuildIdKeyIdentifier, new SessionProperty(BuildIdentity.Current) },
                    { k_EditorKeyIdentifier, new SessionProperty(hideEditorFromLobby.ToString()) },
                    { k_HostRoleKeyIdentifier, new SessionProperty(RoleResolver.Current.ToString()) }
                },
                IsPrivate = sessionType == SessionType.LocalOnly ? true : isPrivate,
                PlayerProperties = CreatePlayerProperties()
            };
        }
        else
        {
            Debug.Log($"{k_DebugPrepend}Creating Session Options without Password.");
            options = new SessionOptions()
            {
                Name = lobbyName,
                MaxPlayers = 2,
                SessionProperties = new Dictionary<string, SessionProperty>
                {
                    { k_BuildIdKeyIdentifier, new SessionProperty(BuildIdentity.Current) },
                    { k_EditorKeyIdentifier, new SessionProperty(hideEditorFromLobby.ToString()) },
                    { k_HostRoleKeyIdentifier, new SessionProperty(RoleResolver.Current.ToString()) }
                },
                IsPrivate = sessionType == SessionType.LocalOnly ? true : isPrivate,
                PlayerProperties = CreatePlayerProperties()
            };
        }

        return options;
    }

    static Dictionary<string, PlayerProperty> CreatePlayerProperties() => new()
    {
        { k_PlayerNameKeyIdentifier, new PlayerProperty(LocalPlayerData.Instance != null ? LocalPlayerData.Instance.playerName : "Player") },
        { k_RoleKeyIdentifier, new PlayerProperty(RoleResolver.Current.ToString()) },
        { k_PlayerKeyIdentifier, new PlayerProperty(PlayerIdentity.Current) },
    };

    /// <summary>
    /// 部屋に入れる人を、ID が <paramref name="key"/> の人だけにする（空で制限を外す）。部屋の主のときだけ書き込める。
    /// 主でなければ覚えておき、主になったときに書き込む。
    /// </summary>
    public async void SetReservedFor(string key)
    {
        m_Reserved = key ?? "";
        if (m_CurrentSession == null || !m_CurrentSession.IsHost) return;
        try
        {
            var host = m_CurrentSession.AsHost();
            host.SetProperty(k_ReservedKeyIdentifier, new SessionProperty(m_Reserved));
            await host.SavePropertiesAsync();
        }
        catch (Exception e)
        {
            UtilTools.Log($"{k_DebugPrepend}Failed to update Reserved: {e.Message}", 1);
        }
    }

    /// <summary>この部屋が、ほかの人の戻りを待っていて自分は入れないか。</summary>
    public static bool IsReservedForOther(IReadOnlyDictionary<string, SessionProperty> properties)
    {
        if (properties == null || !properties.TryGetValue(k_ReservedKeyIdentifier, out var reserved)) return false;
        return !string.IsNullOrEmpty(reserved.Value) && reserved.Value != PlayerIdentity.Current;
    }

    /// <summary>自分以外に同じロールのプレイヤーがいるか。</summary>
    static bool HasSameRolePlayer(ISession session)
    {
        if (session == null) return false;
        var me = AuthenticationService.Instance.PlayerId;
        var myRole = RoleResolver.Current.ToString();
        foreach (var player in session.Players)
        {
            if (player.Id == me || player.Properties == null) continue;
            if (player.Properties.TryGetValue(k_RoleKeyIdentifier, out var role) && role.Value == myRole) return true;
        }
        return false;
    }

    /// <summary>部屋のオーナーが替わったら、一覧の絞り込みに使う HostRole を新しいオーナーのロールにする。</summary>
    async void OnSessionHostChanged(string newHostId)
    {
        if (m_CurrentSession == null || !m_CurrentSession.IsHost) return;
        try
        {
            var host = m_CurrentSession.AsHost();
            host.SetProperty(k_HostRoleKeyIdentifier, new SessionProperty(RoleResolver.Current.ToString()));
            host.SetProperty(k_ReservedKeyIdentifier, new SessionProperty(m_Reserved));
            await host.SavePropertiesAsync();
        }
        catch (Exception e)
        {
            UtilTools.Log($"{k_DebugPrepend}Failed to update HostRole: {e.Message}", 1);
        }
    }

    IEnumerator PlayConnectionMessage()
    {
        yield return new WaitForSeconds(2f);
        m_status.Value = "Systems functional.";
        yield return new WaitForSeconds(1f);
        m_status.Value = "Checklist protocol initiated.";
        yield return new WaitForSeconds(1f);
        m_status.Value = "Receiving transmission.";
        yield return new WaitForSeconds(1f);
        m_status.Value = "Hailing frequencies open.";
        yield return new WaitForSeconds(1f);
        m_status.Value = "Systems online.";
        yield return new WaitForSeconds(2f);
        m_status.Value = "Systems validating.";
        yield return new WaitForSeconds(3f);
        m_status.Value = "Signal unstable.";
    }

    /// <summary>
    /// This function will be called when the player connects to a session.
    /// </summary>
    void ConnectedToSession()
    {
        if (m_CurrentSession == null) return;
        NetworkGameManager.ConnectedRoomCode = m_CurrentSession.Code;
        m_CurrentSession.SessionPropertiesChanged += OnSessionPropertiesChanged;
        m_CurrentSession.SessionHostChanged += OnSessionHostChanged;
    }

    private void OnSessionPropertiesChanged()
    {
        NetworkGameManager.ConnectedRoomCode = m_CurrentSession.Code;
        NetworkGameManager.ConnectedRoomName.Value = m_CurrentSession.Name;
    }

    public async UniTask LeaveSession()
    {
        if (m_CurrentSession != null)
        {
            m_CurrentSession.SessionPropertiesChanged -= OnSessionPropertiesChanged;
            m_CurrentSession.SessionHostChanged -= OnSessionHostChanged;
            await m_CurrentSession.LeaveAsync();
            m_CurrentSession = null;
        }
        else
        {
            UtilTools.Log($"{k_DebugPrepend}Connected Lobby is null");
        }
    }

    public static QuerySessionsOptions GetQuickJoinFilterOptions()
    {
        QuerySessionsOptions options = new QuerySessionsOptions();
        return options;
    }

    /// <summary>
    /// Changes the existing lobbies name.
    /// </summary>
    /// <param name="lobbyName">Name to change the lobby to.</param>
    public async void UpdateLobbyName(string lobbyName)
    {
        if (m_CurrentSession != null && m_CurrentSession.IsHost)
        {
            try
            {
                IHostSession hostSession = m_CurrentSession as IHostSession;

                hostSession.Name = lobbyName;
                await hostSession.SavePropertiesAsync();

                NetworkGameManager.ConnectedRoomName.Value = lobbyName;
            }
            catch (LobbyServiceException e)
            {
                UtilTools.Log($"{k_DebugPrepend}{e}");
            }
        }
        else
        {
            UtilTools.Log($"{k_DebugPrepend}Connected Lobby is null");
        }
    }

    /// <summary>
    /// Updates the privacy setting for the current room.
    /// </summary>
    /// <param name="privateRoom">Whether or not to make the room private.</param>
    public async void UpdateRoomPrivacy(bool privateRoom)
    {
        if (m_CurrentSession != null)
        {
            try
            {
                IHostSession hostSession = m_CurrentSession as IHostSession;
                hostSession.IsPrivate = privateRoom;
                await hostSession.SavePropertiesAsync();
            }
            catch (LobbyServiceException e)
            {
                UtilTools.Log($"{k_DebugPrepend}{e}");
            }
        }
        else
        {
            UtilTools.Log($"{k_DebugPrepend}Connected Lobby is null");
        }
    }

    public static bool CheckForSessionFilter(ISessionInfo sessionInfo)
    {
        return false;
    }

    /// <summary>違うビルドで作られた部屋か（一緒に遊べない）。</summary>
    public static bool CheckForIncompatibilityFilter(ISessionInfo sessionInfo) => !IsSameBuild(sessionInfo?.Properties);

    static bool IsSameBuild(IReadOnlyDictionary<string, SessionProperty> properties)
    {
        string build = properties != null && properties.TryGetValue(k_BuildIdKeyIdentifier, out var b) ? b.Value : "";
        return BuildIdentity.IsCompatible(build);
    }

    static string BuildOf(ISession session) =>
        session?.Properties != null && session.Properties.TryGetValue(k_BuildIdKeyIdentifier, out var b) ? b.Value : "";

    public static bool CanJoinLobby(ISessionInfo session)
    {
        if (session == null || session.IsLocked)
            return false;

        // 既に入っている部屋は一覧に出さない
        var current = NetworkGameManager.Instance.sessionManager.currentSession;
        if (current != null && session.Id == current.Id)
            return false;

        // PC と VR は1人ずつ。ホストと同じロールの部屋には入れない
        if (session.Properties == null || !session.Properties.TryGetValue(k_HostRoleKeyIdentifier, out var hostRole))
            return false;

        return hostRole.Value != RoleResolver.Current.ToString();
    }
}

