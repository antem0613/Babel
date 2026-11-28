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


    void SetupLocalTransport()
    {
        // If the session type is Local Only, disable voice chat and set the transport to local.
        if (TryGetComponent(out VCManager voiceChatManager))
        {
            voiceChatManager.enabled = false;
            UtilTools.LogWarning($"{k_DebugPrepend}VoiceChatManager is not supported in {sessionType} sessions. Disabling it.");
        }

        if (!NetworkManager.Singleton.gameObject.TryGetComponent(out m_DATransport))
        {
            UtilTools.LogError($"{k_DebugPrepend}No Unity Transport found.");
            return;
        }

        // Create a new UnityTransport, copy the connection data from the DA transport, set the server listen address to allow remote connections.
        m_LocalTransport = NetworkManager.Singleton.gameObject.AddComponent<UnityTransport>();
        m_LocalTransport.ConnectionData = m_DATransport.ConnectionData;
        m_LocalTransport.ConnectionData.ServerListenAddress = "0.0.0.0";
        NetworkManager.Singleton.NetworkConfig.NetworkTransport = m_LocalTransport;

        Destroy(m_DATransport); // Destroy the Distributed Authority transport as it is no longer needed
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
            JoinSessionOptions options;

            if (!string.IsNullOrEmpty(password))
            {
                options = new JoinSessionOptions()
                {
                    Password = password
                };
            }
            else
            {
                options = new JoinSessionOptions();
            }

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
                    { k_BuildIdKeyIdentifier, new SessionProperty(Application.version) },
                    { k_EditorKeyIdentifier, new SessionProperty(hideEditorFromLobby.ToString()) },
                    { k_HostRoleKeyIdentifier, new SessionProperty(LocalPlayerData.Instance.role.ToString()) }
                },
                IsPrivate = sessionType == SessionType.LocalOnly ? true : isPrivate,
                PlayerProperties = new Dictionary<string, PlayerProperty>
                {
                    { "PlayerName", new PlayerProperty(LocalPlayerData.Instance.playerName) }
                }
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
                    { k_BuildIdKeyIdentifier, new SessionProperty(Application.version) },
                    { k_EditorKeyIdentifier, new SessionProperty(hideEditorFromLobby.ToString()) },
                    { k_HostRoleKeyIdentifier, new SessionProperty(LocalPlayerData.Instance.role.ToString())   }
                },
                IsPrivate = sessionType == SessionType.LocalOnly ? true : isPrivate,
                PlayerProperties = new Dictionary<string, PlayerProperty>
                {
                    { "PlayerName", new PlayerProperty(LocalPlayerData.Instance.playerName) }
                }
            };
        }

        return options;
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

    public static bool CheckForIncompatibilityFilter(ISessionInfo sessionInfo)
    {
        return false;
    }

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

        return hostRole.Value != LocalPlayerData.Instance.role.ToString();
    }
}

