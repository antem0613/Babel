using System;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Vivox;
using Unity.XR.CoreUtils;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;
using XRMultiplayer;

public class NetworkPlayer : NetworkBehaviour
{
    /// <summary>
    /// Speed at which voice amplitude changes.
    /// </summary>
    const float k_VoiceAmplitudeSpeed = 15.0f;

    /// <summary>
    /// Action called when the Local Player is finished spawning in.
    /// </summary>
    public Action onSpawnedLocal;

    /// <summary>
    /// Action called when the Local Player is finished spawning in.
    /// </summary>
    public Action onSpawnedAll;

    /// <summary>
    /// Action called when the player color is updated.
    /// </summary>
    public Action<NetworkPlayer> onDisconnected;

    /// <summary>
    /// Action called when the player name is updated.
    /// </summary>
    public Action<string> onNameUpdated;

    /// <summary>
    /// ロールが変わったとき（参加直後に所有者が書き込んだときなど）に呼ばれる。
    /// </summary>
    public Action<PlayerRole> onRoleUpdated;

    /// <summary>
    /// Bindable Variable used for other clients to mute this user locally.
    /// </summary>
    public BindableVariable<bool> squelched = new BindableVariable<bool>(false);

    /// <summary>
    /// Current Voice Amplitude driven from Vivox.
    /// </summary>
    public float playerVoiceAmp { get => m_VoiceAmplitudeCurrent; }
    float m_VoiceAmplitudeCurrent;

    /// <summary>
    /// Player Voice Id string that reads from the internal NetworkVariable for the Player Voice Id.
    /// </summary>
    public string playerVoiceId { get => m_PlayerVoiceId.Value.ToString(); }
    readonly NetworkVariable<FixedString128Bytes> m_PlayerVoiceId = new("", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>
    /// Player Name string that reads from the internal NetworkVariable for the Player Name.
    /// </summary>
    public string playerName { get => m_PlayerName.Value.ToString(); }
    readonly NetworkVariable<FixedString128Bytes> m_PlayerName = new("", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    public PlayerRole playerRole
    {
        get => (PlayerRole)m_PlayerRole.Value;
        set
        {
            if (IsOwner)
            {
                m_PlayerRole.Value = (int)value;
            }
        }
    }
    protected readonly NetworkVariable<int> m_PlayerRole = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>プレイヤーを見分ける ID（<see cref="PlayerIdentity"/>）。接続が切れた人だけが入り直せるようにするのに使う。</summary>
    public string playerKey => m_PlayerKey.Value.ToString();
    readonly NetworkVariable<FixedString64Bytes> m_PlayerKey = new("", NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    public NetworkVariable<int> platformType => m_PlatformType;
    protected readonly NetworkVariable<int> m_PlatformType = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    [HideInInspector] public readonly NetworkVariable<bool> selfMuted = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>
    /// If the player has been connected to the the game.
    /// </summary>
    protected bool m_InitialConnected = false;

    /// <summary>
    /// Reference to the VoiceChatManager.
    /// </summary>
    protected VCManager m_VoiceChat;

    /// <summary>
    /// Reference to the VivoxParticipant.
    /// </summary>
    protected VivoxParticipant m_VivoxParticipant;

    /// <summary>
    /// Time to update the voice position.
    /// </summary>
    protected float m_VoicePositionUpdateTime = .1f, m_VoiceUpdatePosotionDelta = .05f;

    /// <summary>
    /// Destination for the voice amplitude.
    /// </summary>
    protected float m_VoiceAmplitudeDestination;

    /// <summary>
    /// Timer to check the voice position.
    /// </summary>
    protected float m_VoicePositionCheckTimer;

    protected void Awake()
    {
        m_VoiceChat = FindFirstObjectByType<VCManager>();
        m_VoicePositionCheckTimer = m_VoicePositionUpdateTime;
    }

    protected virtual void OnEnable()
    {
        m_PlayerName.OnValueChanged += UpdatePlayerName;
        m_PlayerRole.OnValueChanged += UpdatePlayerRole;
    }

    protected virtual void OnDisable()
    {
        m_PlayerName.OnValueChanged -= UpdatePlayerName;
        m_PlayerRole.OnValueChanged -= UpdatePlayerRole;
    }

    void UpdatePlayerRole(int oldRole, int currentRole) => onRoleUpdated?.Invoke((PlayerRole)currentRole);



    protected virtual void Update()
    {
        m_VoiceAmplitudeCurrent = Mathf.Lerp(m_VoiceAmplitudeCurrent, m_VoiceAmplitudeDestination, Time.deltaTime * k_VoiceAmplitudeSpeed);
    }

    ///<inheritdoc/>
    protected virtual void LateUpdate()
    {
        if (!IsOwner) return;
    }

    public override void OnDestroy()
    {
        base.OnDestroy();

        if (IsOwner)
        {
            NetworkGameManager.LocalPlayerName.Unsubscribe(UpdateLocalPlayerName);
            if (m_VoiceChat != null) m_VoiceChat.selfMuted.Unsubscribe(SelfMutedChanged);
        }
        else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient && NetworkGameManager.Instance != null)
        {
            // Inform Network Manager that player left current session.
            NetworkGameManager.Instance.PlayerLeft(NetworkObject.OwnerClientId);
        }
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        onDisconnected?.Invoke(this);
    }

    /// <summary>
    /// Hides and disables Renderers and GameObjects on the Local Player.
    /// Also sets the initial values for <see cref="m_PlayerColor"/> and <see cref="m_PlayerName"/>.
    /// Finally we subscribe to any updates for Color and Name.
    /// </summary>
    /// <remarks>Only called on the Local Player.</remarks>
    protected virtual void SetupLocalPlayer()
    {
        // テスト用シーンなどボイスチャットが無い環境でも動くようにする
        if (m_VoiceChat != null)
        {
            m_VoiceChat.selfMuted.Subscribe(SelfMutedChanged);
            m_VoiceChat.ToggleSelfMute(true, true);
        }
        m_PlayerName.Value = new FixedString128Bytes(NetworkGameManager.LocalPlayerName.Value);
        m_PlayerRole.Value = (int)RoleResolver.Current;
        m_PlayerKey.Value = new FixedString64Bytes(PlayerIdentity.Current);
        NetworkGameManager.LocalPlayerName.Subscribe(UpdateLocalPlayerName);
        onSpawnedLocal?.Invoke();
    }


    /// <summary>
    /// Called from the local player only
    /// </summary>
    /// <param name="muted"></param>
    void SelfMutedChanged(bool muted)
    {
        selfMuted.Value = muted;
    }

    /// <summary>
    /// Called when the player object is finished being setup.
    /// </summary>
    protected void CompleteSetup()
    {
        // Add player to XRINetworkManager.
        if (NetworkGameManager.Instance != null)
            NetworkGameManager.Instance.PlayerJoined(NetworkObject.OwnerClientId);
        UpdatePlayerName(new FixedString128Bytes(""), m_PlayerName.Value);
        onSpawnedAll?.Invoke();
    }

    /// <summary>
    /// Callback anytime the local player sets <see cref="m_PlayerName"/>.
    /// </summary><remarks>Invokes the callback <see cref="onNameUpdated"/>.</remarks>
    void UpdatePlayerName(FixedString128Bytes oldName, FixedString128Bytes currentName)
    {
        onNameUpdated?.Invoke(currentName.ToString());

        if (!m_InitialConnected & !string.IsNullOrEmpty(currentName.ToString()))
        {
            m_InitialConnected = true;
        }
    }

    /// <summary>
    /// Callback for the bindable variable <see cref="NetworkGameManager.LocalPlayerName"/>.
    /// </summary>
    /// <param name="name">New Name for player.</param>
    /// <remarks>Only called on Local Player.</remarks>
    protected virtual void UpdateLocalPlayerName(string name)
    {
        m_PlayerName.Value = new FixedString128Bytes(NetworkGameManager.LocalPlayerName.Value);
    }

    void UpdatePlayerVoiceEnergy(float current)
    {
        Debug.Log($"NetworkPlayer: Updating Voice Energy for {playerName} to {current}");
        m_VoiceAmplitudeDestination = Mathf.Clamp01(current);
    }

    /// <summary>
    /// Called when new players connect to the game and set their initial <see cref="m_PlayerVoiceId"/>
    /// and when <see cref="VoiceChatManager.OnParticipantAdded(VivoxParticipant)"/> is called for existing players.
    /// </summary>
    public void SetupVoicePlayer()
    {
        if (m_VoiceChat == null) return;
        m_VivoxParticipant = m_VoiceChat.GetVivoxParticipantById(playerVoiceId);
        if (m_VivoxParticipant != null)
        {
            Debug.Log($"NetworkPlayer: Found Participant with id: {playerVoiceId}");
            m_VivoxParticipant.ParticipantAudioEnergyChanged += ParticipantAudioEnergyChanged;
        }
        else
        {
            UtilTools.Log($"No Participant with id: {playerVoiceId}", 1);
        }

        if (!VCManager.m_PlayersList.Contains(playerVoiceId))
        {
            VCManager.AddNewVivoxPlayer(playerVoiceId);
        }
    }
    private void ParticipantAudioEnergyChanged()
    {
        UpdatePlayerVoiceEnergy((float)m_VivoxParticipant.AudioEnergy);
    }

    public void SetVoiceId(string voiceId)
    {
        if (!IsOwner) return;
        m_PlayerVoiceId.Value = new FixedString128Bytes(voiceId);
        SetupVoicePlayer();
    }

    /// <summary>
    /// Called from clients to mute this player locally for that client.
    /// </summary>
    public void ToggleSquelch()
    {
        if (m_VivoxParticipant != null)
        {
            squelched.Value = !squelched.Value;
            if (squelched.Value)
                m_VivoxParticipant.MutePlayerLocally();
            else
                m_VivoxParticipant.UnmutePlayerLocally();
        }
    }
}
