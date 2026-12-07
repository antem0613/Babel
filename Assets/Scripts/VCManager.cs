using System.Collections.Generic;
using System.Text;
using Unity.Netcode;
using Unity.Services.Vivox;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine.XR.Management;
using UnityEngine;
using UnityEngine.Android;
using System.Collections;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using System;




#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Manages the Vivox Voice Chat functionality in the VR Multiplayer template.
/// </summary>
public class VCManager : MonoBehaviour
{
    /// <summary>
    /// String used to notify the player that they need to enable microphone permissions.
    /// </summary>
    const string k_MicrophonePersmissionDialogue = "Microphone Permissions Required.";

    /// <summary>
    public static BindableVariable<bool> s_HasMicrophonePermission = new(false);
    /// <summary>
    /// Dictionary of all the <see cref="XRINetworkPlayer"/>'s in the voice chat.
    /// </summary>
    public static List<string> m_PlayersList = new();

    /// <summary>
    /// This is the bindable variable for subscribing to the local player muting themselves.
    /// </summary>
    public IReadOnlyBindableVariable<bool> selfMuted
    {
        get => m_SelfMuted;
    }
    readonly BindableVariable<bool> m_SelfMuted = new(false);

    /// <summary>
    /// This is the bindable variable for subscribing to the connection status of the voice chat service.
    /// </summary>
    public IReadOnlyBindableVariable<string> connectionStatus
    {
        get => m_ConnectionStatus;
    }
    readonly BindableVariable<string> m_ConnectionStatus = new();

    /// <summary>
    /// The chat capability of the channel, by default it should Audio Only.
    /// </summary>
    [SerializeField, Tooltip("The chat capability of the channel, by default it should Audio Only")] ChatCapability m_ChatCapability = ChatCapability.AudioOnly;

    /// <summary>
    /// Update frequency for audio callbacks.
    /// </summary>
    [SerializeField, Tooltip("Update frequency for audio callbacks")] ParticipantPropertyUpdateFrequency m_UpdateFrequency = ParticipantPropertyUpdateFrequency.TenPerSecond;

    /// <summary>
    /// The maximum distance from the listener that a speaker can be heard.
    /// </summary>
    public int AudibleDistance
    {
        get => m_AudibleDistance;
        set => m_AudibleDistance = value;
    }
    [Header("Voice Chat Properties")]
    [SerializeField, Tooltip("The maximum distance from the listener that a speaker can be heard.")]
    int m_AudibleDistance = 32;

    /// <summary>
    /// The distance from the listener within which a speaker’s voice is heard at its original volume, and beyond which the speaker's voice begins to fade.
    /// </summary>
    public int ConversationalDistance
    {
        get => m_ConversationalDistance;
        set => m_ConversationalDistance = value;
    }
    [SerializeField, Tooltip("The distance from the listener within which a speaker’s voice is heard at its original volume, and beyond which the speaker's voice begins to fade.")]
    int m_ConversationalDistance = 7;

    /// <summary>
    /// The strength of the audio fade effect as the speaker moves away from the listener past the conversational distance.
    /// </summary>
    public float AudioFadeIntensity
    {
        get => m_AudioFadeIntensity;
        set => m_AudioFadeIntensity = value;
    }
    [SerializeField, Tooltip("The strength of the audio fade effect as the speaker moves away from the listener past the conversational distance.")]
    float m_AudioFadeIntensity = 1.0f;

    /// <summary>
    /// The model that determines the distance falloff of the voice chat.
    /// </summary>
    /// The strength of the audio fade effect as the speaker moves away from the listener past the conversational distance.
    /// </summary>
    public AudioFadeModel AudioFadeModel
    {
        get => m_AudioFadeModel;
        set => m_AudioFadeModel = value;
    }
    [SerializeField, Tooltip("The model that determines the distance falloff of the voice chat.")]
    AudioFadeModel m_AudioFadeModel = AudioFadeModel.LinearByDistance;

    /// <summary>
    /// The minimum and maximum volume for the voice output.
    /// </summary>
    [SerializeField, Tooltip("The minimum and maximum volume for the voice output.")] Vector2 m_MinMaxVoiceOutputVolume = new Vector2(-10.0f, 10.0f);

    /// <summary>
    /// The minimum and maximum volume for the voice input.
    /// </summary>
    [SerializeField, Tooltip("The minimum and maximum volume for the voice input.")] Vector2 m_MinMaxVoiceInputVolume = new Vector2(-10.0f, 10.0f);

    /// <summary>
    /// The local participant in the voice chat.
    /// </summary>
    VivoxParticipant m_LocalParticpant;

    /// <summary>
    /// The current lobby id the player is connected to.
    /// </summary>
    string m_CurrentLobbyId;

    /// <summary>
    /// If the player is connected to a room.
    /// </summary>
    bool m_ConnectedToRoom;

    /// <summary>
    /// If the voice chat service is initialized.
    /// </summary>
    bool m_IsInitialized;
    const string k_DebugPrepend = "<color=#0CFAFA>[Voice Chat Manager]</color> ";
    ///<inheritdoc/>
    private void Awake()
    {
        m_ConnectedToRoom = false;
        Babel.Gameplay.GameSettings.Changed += ApplySavedVolumes;
    }

    /// <summary>
    /// 設定画面で決めた声の大きさ（<see cref="Babel.Gameplay.GameSettings"/>、0〜1）を入れる。
    /// <see cref="SetInputVolume"/> と違い、ミュートの状態は変えない。ボイスチャットに入っていなければ何もしない。
    /// </summary>
    public void ApplySavedVolumes()
    {
        if (!m_ConnectedToRoom || VivoxService.Instance == null) return;
        try
        {
            float input = Mathf.Lerp(m_MinMaxVoiceInputVolume.x, m_MinMaxVoiceInputVolume.y, Babel.Gameplay.GameSettings.VoiceInputVolume.Value);
            float output = Mathf.Lerp(m_MinMaxVoiceOutputVolume.x, m_MinMaxVoiceOutputVolume.y, Babel.Gameplay.GameSettings.VoiceOutputVolume.Value);
            VivoxService.Instance.SetInputDeviceVolume(Mathf.RoundToInt(input));
            VivoxService.Instance.SetOutputDeviceVolume(Mathf.RoundToInt(output));
        }
        catch (Exception e)
        {
            UtilTools.Log($"{k_DebugPrepend}Failed to apply saved volumes: {e.Message}", 1);
        }
    }

    /// <summary>ボイスチャットのチャンネルに入っているか。</summary>
    public bool IsConnectedToRoom => m_ConnectedToRoom;

    /// <summary>今マイクの声を送っているか（ミュート中や「押している間だけ話す」で離している間は false）。</summary>
    public bool IsTransmitting => m_AppliedInputMute == false;

    /// <summary>Vivox のマイクに最後に入れた状態（true = ミュート）。null なら次のフレームで入れ直す。</summary>
    bool? m_AppliedInputMute;

    void Update()
    {
        if (!m_ConnectedToRoom || VivoxService.Instance == null || !VivoxService.Instance.IsLoggedIn)
        {
            m_AppliedInputMute = null;
            return;
        }
        // 自分でミュートしているか、「押している間だけ話す」でキーを離していればマイクを止める
        bool mute = m_SelfMuted.Value || (Babel.Gameplay.GameSettings.PushToTalk.Value && !Babel.Gameplay.PushToTalkInput.IsPressed);
        if (m_AppliedInputMute == mute) return;
        try
        {
            if (mute) VivoxService.Instance.MuteInputDevice();
            else VivoxService.Instance.UnmuteInputDevice();
            m_AppliedInputMute = mute;
        }
        catch (Exception e)
        {
            UtilTools.Log($"{k_DebugPrepend}Failed to set microphone state: {e.Message}", 1);
            m_AppliedInputMute = mute;
        }
    }

    void Start()
    {
        // Voice chat is not available in local only sessions.
        if (NetworkGameManager.CurrentSessionType == SessionType.LocalOnly)
            return;

        NetworkGameManager.CurrentConnectionState.Subscribe(ConnectionStateUpdated);
        NetworkGameManager.Connected.Subscribe(ConnectedToGame);
    }

    ///<inheritdoc/>
    private void OnDestroy()
    {
        Babel.Gameplay.GameSettings.Changed -= ApplySavedVolumes;
        if (VivoxService.Instance != null)
        {
            VivoxService.Instance.LoggedIn -= LocalUserLoggedIn;
            UnbindParticipantEvents();
        }

        // Voice chat is not available in local only sessions.
        if (NetworkGameManager.CurrentSessionType == SessionType.LocalOnly)
            return;

        NetworkGameManager.CurrentConnectionState.Unsubscribe(ConnectionStateUpdated);
        NetworkGameManager.Connected.Unsubscribe(ConnectedToGame);
    }

    /// <summary>
    /// Callback for when the local player connection state is updated.
    /// </summary>
    /// <param name="connected">Wether or not a player is connected.</param>
    void ConnectedToGame(bool connected)
    {
        // LAN に切り替えたときは無効化されるが購読は残るので、ここで止める（LAN には UGS の部屋が無い）
        if (!m_IsInitialized || !enabled) return;

        if (connected)
        {
            var session = NetworkGameManager.Instance != null ? NetworkGameManager.Instance.sessionManager.currentSession : null;
            if (session == null) return;
            Login(NetworkGameManager.AuthenicationId, session.Id);
        }
        else
        {
            LogOut();
        }
    }

    async void ConnectionStateUpdated(NetworkGameManager.ConnectionState connectionState)
    {
        if (!m_IsInitialized && connectionState == NetworkGameManager.ConnectionState.Authenticated)
        {
            UtilTools.Log($"{k_DebugPrepend}Initializing Voice Chat");
            m_ConnectionStatus.Value = "Initializing Voice Service";
            m_IsInitialized = true;
            EnableVoiceChat();
            if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                await ShowPermissionsAfterDelay();
            }
            else
            {
                MicrophonePermissionGranted();
            }
        }
    }

    async UniTask ShowPermissionsAfterDelay(float delay = 1.0f)
    {
        UtilTools.Log($"{k_DebugPrepend}Requesting Microphone Permissions");
        if (XRGeneralSettings.Instance.AssignedSettings.activeLoader != null)
        {
            if (VRPlayerNotification.Instance != null) VRPlayerNotification.Instance.ShowText("Requesting Microphone Permissions", 3.0f);
        }
        await UniTask.Delay(TimeSpan.FromSeconds(delay));
        PermissionCallbacks permissionCallbacks = new();
        permissionCallbacks.PermissionDenied += PermissionDeniedCallback;
        permissionCallbacks.PermissionGranted += PermissionGrantedCallback;
        Permission.RequestUserPermission(Permission.Microphone, permissionCallbacks);
    }

    void PermissionGrantedCallback(string permissionName)
    {
        if (permissionName == Permission.Microphone)
        {
            MicrophonePermissionGranted();
        }
    }

    void PermissionDeniedCallback(string permissionName)
    {
        if (permissionName == Permission.Microphone && XRGeneralSettings.Instance.AssignedSettings.activeLoader != null)
        {
            if (VRPlayerNotification.Instance != null) VRPlayerNotification.Instance.ShowText("Microphone Permissions Denied", 3.0f);
        }
    }

    void MicrophonePermissionGranted()
    {
        UtilTools.Log($"{k_DebugPrepend}Microphone Permissions Granted");
        s_HasMicrophonePermission.Value = true;

        if (XRGeneralSettings.Instance.AssignedSettings.activeLoader != null)
        {
            if (VRPlayerNotification.Instance != null) VRPlayerNotification.Instance.ShowText("Microphone Permissions Granted", 3.0f);
        }
    }

    async void EnableVoiceChat()
    {
        try
        {
            await VivoxService.Instance.InitializeAsync();
            m_ConnectionStatus.Value = "Voice Service Initialized";
            VivoxService.Instance.LoggedIn += LocalUserLoggedIn;
            BindToParticipantEvents();
        }
        catch (System.Exception e)
        {
#if UNITY_EDITOR
            EditorGUI.hyperLinkClicked += HyperlinkClicked;
            UtilTools.Log($"{k_DebugPrepend}Vivox Initialization Failed. Please check the Vivox Service Window <a data=\"OpenVivoxSettings\"><b>Project Settings > Services > Vivox</b></a>\n\n{e}", 2);
#else
                UtilTools.Log($"{k_DebugPrepend}Vivox Initialization Failed.\n\n{e}", 2);
#endif
        }
    }

#if UNITY_EDITOR
    void HyperlinkClicked(EditorWindow window, HyperLinkClickedEventArgs args)
    {
        if (args.hyperLinkData.ContainsValue("OpenVivoxSettings"))
        {
            SettingsService.OpenProjectSettings("Project/Services/Vivox");
        }
    }
#endif

    async void Login(string displayName, string roomCode)
    {
        m_CurrentLobbyId = roomCode;

        LoginOptions loginOptions = new()
        {
            DisplayName = displayName,
            ParticipantUpdateFrequency = m_UpdateFrequency
        };

        if (VivoxService.Instance.IsLoggedIn)
        {
            UtilTools.Log($"{k_DebugPrepend}Logging out of Voice Chat");
            m_ConnectionStatus.Value = "Logging out of Voice Chat";
            await VivoxService.Instance.LogoutAsync();
        }

        if (!VivoxService.Instance.IsLoggedIn)
        {
            UtilTools.Log($"{k_DebugPrepend}Logging In to room {roomCode} as {displayName}");
            m_ConnectionStatus.Value = "Logging In To Voice Service";
            await VivoxService.Instance.LoginAsync(loginOptions);
        }
        else
        {
            UtilTools.Log($"{k_DebugPrepend}Attempting to login to voice chat while already logged in.", 1);
        }
    }

    void LocalUserLoggedIn()
    {
        if (VivoxService.Instance.IsLoggedIn)
        {
            UtilTools.Log($"{k_DebugPrepend}Local User Logged In to Voice Chat.");
            m_ConnectionStatus.Value = "Joining Voice Channel";
            ConnectToVoiceChannel();
        }
    }

    async void ConnectToVoiceChannel()
    {
        if (NetworkManager.Singleton.IsConnectedClient & !m_ConnectedToRoom)
        {
            Channel3DProperties properties = new(AudibleDistance, ConversationalDistance, AudioFadeIntensity, AudioFadeModel);
            UtilTools.Log($"{k_DebugPrepend}Joining Voice Channel: {m_CurrentLobbyId}, properties: {properties}");
            await VivoxService.Instance.JoinPositionalChannelAsync(m_CurrentLobbyId, m_ChatCapability, properties);

            // Once connecting, make sure we are still in the game session, if not, disconnect from the voice chat.
            if (!NetworkManager.Singleton.IsConnectedClient)
            {
                Disconnect();
            }
        }
        else
        {
            UtilTools.Log($"{k_DebugPrepend}Failed to join Voice Chat, Player is not connected to a game", 1);
        }
    }

    void BindToParticipantEvents()
    {
        VivoxService.Instance.ParticipantAddedToChannel += OnParticipantAdded;
        VivoxService.Instance.ParticipantRemovedFromChannel += OnParticipantRemoved;
    }

    void UnbindParticipantEvents()
    {
        VivoxService.Instance.ParticipantAddedToChannel -= OnParticipantAdded;
        VivoxService.Instance.ParticipantRemovedFromChannel -= OnParticipantRemoved;
    }

    async void DisconnectAsync()
    {
        m_ConnectionStatus.Value = "Leaving current channel";
        await VivoxService.Instance.LeaveAllChannelsAsync();
    }

    [ContextMenu("Reconnect")]
    public void Reconnect()
    {
        if (NetworkGameManager.CurrentSessionType == SessionType.LocalOnly)
        {
            UtilTools.Log($"{k_DebugPrepend}Cannot reconnect in Local Only session.", 1);
            return;
        }
        ReconnectAsync();
    }

    async void ReconnectAsync()
    {
        m_ConnectionStatus.Value = "Leaving current channel";
        await VivoxService.Instance.LeaveAllChannelsAsync();

        if (VivoxService.Instance.IsLoggedIn)
        {
            ConnectToVoiceChannel();
        }
        else
        {
            m_ConnectionStatus.Value = "Reconnecting to Voice Chat";
            Login(NetworkGameManager.AuthenicationId, NetworkGameManager.Instance.sessionManager.currentSession.Id);
        }
    }

    void LogOut()
    {
        UtilTools.Log($"{k_DebugPrepend}Logging out of Voice Chat.");
        if (VivoxService.Instance.IsLoggedIn && m_ConnectedToRoom)
        {
            m_ConnectedToRoom = false;
            VivoxService.Instance.LeaveAllChannelsAsync();
            VivoxService.Instance.LogoutAsync();
        }

        m_PlayersList.Clear();
    }

    public void Set3DAudio(Transform localPlayerHeadTransform)
    {
        if (VivoxService.Instance.IsLoggedIn && VivoxService.Instance.ActiveChannels.Count > 0 && VivoxService.Instance.TransmittingChannels[0] == m_CurrentLobbyId)
        {
            VivoxService.Instance.Set3DPosition(localPlayerHeadTransform.position,
                localPlayerHeadTransform.position,
                localPlayerHeadTransform.forward,
                localPlayerHeadTransform.up,
                m_CurrentLobbyId);
        }
    }


    public void ToggleSelfMute(bool setManual = false, bool mutedOverrideValue = false)
    {
        // マイクの実際の状態は Update で入れ直す（「押している間だけ話す」と合わせるため）
        m_AppliedInputMute = null;
        if (Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            m_SelfMuted.Value = setManual ? mutedOverrideValue : !m_SelfMuted.Value;
        }
        else
        {
            m_SelfMuted.Value = false;
        }

        if (NetworkGameManager.CurrentSessionType == SessionType.DistributedAuthority && VivoxService.Instance.IsLoggedIn)
        {
            if (m_SelfMuted.Value)
            {
                VivoxService.Instance.MuteInputDevice();
            }
            else
            {
                VivoxService.Instance.UnmuteInputDevice();
            }
        }
        else if(XRGeneralSettings.Instance.AssignedSettings.activeLoader != null)
        {
            VROfflineAvatar.muted = m_SelfMuted.Value;
        }

        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone) && XRGeneralSettings.Instance.AssignedSettings.activeLoader != null)
        {
            if (VRPlayerNotification.Instance != null) VRPlayerNotification.Instance.ShowText(k_MicrophonePersmissionDialogue, 3.0f);
        }
    }

    public void SetInputVolume(float volume)
    {
        volume = Mathf.Clamp(volume, m_MinMaxVoiceInputVolume.x, m_MinMaxVoiceInputVolume.y);

        VivoxService.Instance.SetInputDeviceVolume((int)volume);

        // Since the slider goes to .001 percent, add a buffer to mute the mic
        if (volume <= (m_MinMaxVoiceInputVolume.x + .05f))
        {
            ToggleSelfMute(true, true);
        }
        else
        {
            ToggleSelfMute(true, false);
        }
    }

    public void SetOutputVolume(float volume)
    {
        volume = Mathf.Clamp(volume, m_MinMaxVoiceOutputVolume.x, m_MinMaxVoiceOutputVolume.y);
        VivoxService.Instance.SetOutputDeviceVolume((int)volume);
    }

    void OnParticipantAdded(VivoxParticipant participant)
    {
        if (participant.IsSelf)
        {
            m_ConnectedToRoom = true;
            ApplySavedVolumes();
            m_LocalParticpant = participant;
            m_SelfMuted.Value = false;
            // XR が動いているかではなく、実際にいるローカルプレイヤーで決める（VR でも XR が無い場合がある）
            NetworkPlayer local = VRNetworkPlayer.LocalPlayer != null ? VRNetworkPlayer.LocalPlayer : PCNetworkPlayer.LocalPlayer;
            if (local != null) local.SetVoiceId(m_LocalParticpant.PlayerId);
            
            UtilTools.Log($"{k_DebugPrepend}Joined Voice Channel: {m_CurrentLobbyId}");
            m_ConnectionStatus.Value = "Joined Voice Channel";
        }
        else
        {
            UtilTools.Log($"{k_DebugPrepend}Non-Local Player Joined Voice Channel: {participant.PlayerId}");
            foreach (VRNetworkPlayer player in FindObjectsByType<VRNetworkPlayer>(FindObjectsSortMode.None))
            {
                if (player.playerVoiceId == participant.PlayerId)
                {
                    player.SetupVoicePlayer();
                }
            }
        }
    }

    void OnParticipantRemoved(VivoxParticipant participant)
    {
        RemoveVivoxPlayer(participant.PlayerId);
        if (participant.IsSelf)
        {
            UtilTools.Log($"{k_DebugPrepend}Left Voice Channel: {m_CurrentLobbyId}");
            m_ConnectionStatus.Value = "Left Voice Channel";
            m_ConnectedToRoom = false;
            m_LocalParticpant = null;
            if (VRPlayerNotification.Instance != null) VRPlayerNotification.Instance.ShowText("Voice Chat Disconnected", 3.0f);
        }
    }

    public VivoxParticipant GetVivoxParticipantById(string participantPlayerId)
    {
        foreach (var participant in VivoxService.Instance.ActiveChannels[m_CurrentLobbyId])
        {
            if (participantPlayerId == participant.PlayerId)
                return participant;
        }
        return null;
    }

    // Gets called as soon as participant ID is synced
    public static void AddNewVivoxPlayer(string participantID)
    {
        if (!m_PlayersList.Contains(participantID))
        {
            m_PlayersList.Add(participantID);
        }
        else
        {
            UtilTools.Log($"{k_DebugPrepend}Attempting to load multiple players with same id {participantID}", 1);
        }
    }

    public static void RemoveVivoxPlayer(string participantID)
    {
        // PC 側では VRNetworkPlayer.LocalPlayer が null なので、ロールに合うローカルプレイヤーで比べる
        NetworkPlayer local = VRNetworkPlayer.LocalPlayer != null ? VRNetworkPlayer.LocalPlayer : PCNetworkPlayer.LocalPlayer;
        if (local != null && participantID == local.playerVoiceId)
        {
            UtilTools.Log($"{k_DebugPrepend}Local Player Left Voice Chat.");
            return;
        }
        if (m_PlayersList.Contains(participantID))
        {
            m_PlayersList.Remove(participantID);
        }
    }

    [ContextMenu("Disconnect")]
    public void Disconnect()
    {
        DisconnectAsync();
    }

    [ContextMenu("Debug Particpants")]
    void DebugParticipants()
    {
        StringBuilder output = new StringBuilder();
        output.Append($"[Room Type: Positional\n[Room Code: {m_CurrentLobbyId}]");
        foreach (var participant in VivoxService.Instance.ActiveChannels[m_CurrentLobbyId])
        {
            output.Append($"\n[ParticipantID: {participant.PlayerId}]\n[AudioEnergy: {participant.AudioEnergy}]");
        }
        UtilTools.Log($"{k_DebugPrepend}{output}");
    }
}
