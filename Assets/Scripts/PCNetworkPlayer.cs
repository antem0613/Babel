using System;
using System.Collections;
using System.Globalization;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Vivox;
using Unity.XR.CoreUtils;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;

public class PCNetworkPlayer : NetworkBehaviour
{
    /// <summary>
    /// Speed at which voice amplitude changes.
    /// </summary>
    const float k_VoiceAmplitudeSpeed = 15.0f;

    /// <summary>
    /// Singleton Reference for the Local Player.
    /// </summary>
    public static PCNetworkPlayer LocalPlayer;

    [Header("Avatar Transform References"), Tooltip("Assign to local avatar transform.")]
    /// <summary>
    /// Non-Local player transforms.
    /// </summary>
    public Transform body;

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
    public Action<PCNetworkPlayer> onDisconnected;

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

    public NetworkVariable<int> platformType => m_PlatformType;
    readonly NetworkVariable<int> m_PlatformType = new NetworkVariable<int>(0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    [HideInInspector] public readonly NetworkVariable<bool> selfMuted = new(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

    /// <summary>
    /// Internal references to the Local Player Transforms.
    /// </summary>
    protected Transform m_BodyOrigin;

    /// <summary>
    /// Reference to the local player XR Origin
    /// </summary>
    protected PCPlayerController m_PlayerController;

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

    /// <summary>
    /// Previous position of the head.
    /// </summary>
    protected Vector3 m_PrevHeadPos;

    protected void Awake()
    {
        m_VoiceChat = FindFirstObjectByType<VCManager>();
        m_VoicePositionCheckTimer = m_VoicePositionUpdateTime;
    }

    ///<inheritdoc/>
    protected virtual void Update()
    {
        m_VoiceAmplitudeCurrent = Mathf.Lerp(m_VoiceAmplitudeCurrent, m_VoiceAmplitudeDestination, Time.deltaTime * k_VoiceAmplitudeSpeed);
    }

    ///<inheritdoc/>
    protected virtual void LateUpdate()
    {
        if (!IsOwner) return;

        if (m_BodyOrigin != null)
            body.SetPositionAndRotation(m_BodyOrigin.position, m_BodyOrigin.rotation);
    }

    ///<inheritdoc/>
    public override void OnDestroy()
    {
        base.OnDestroy();

        if (IsOwner)
        {
            m_VoiceChat.selfMuted.Unsubscribe(SelfMutedChanged);
        }
        else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient)
        {
            // Inform Network Manager that player left current session.
            NetworkGameManager.Instance.PlayerLeft(NetworkObject.OwnerClientId);
        }
    }

    ///<inheritdoc/>
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsLocalPlayer)
        {
            // Set Local Player.
            LocalPlayer = this;
            NetworkGameManager.Instance.OnLocalClientStarted(NetworkObject.OwnerClientId);

            // Get Origin and set head.
            StartCoroutine(WaitUntilSpawn());

            SetupLocalPlayer();
        }
        CompleteSetup();
    }

    IEnumerator WaitUntilSpawn()
    {
        while (m_PlayerController == null)
        {
            m_PlayerController = FindFirstObjectByType<PCPlayerController>();
            yield return null;
        }
        
        m_BodyOrigin = m_PlayerController.transform;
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
        m_VoiceChat.selfMuted.Subscribe(SelfMutedChanged);
        m_VoiceChat.ToggleSelfMute(true, true);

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
    void CompleteSetup()
    {
        // Add player to XRINetworkManager.
        NetworkGameManager.Instance.PlayerJoined(NetworkObject.OwnerClientId);

        onSpawnedAll?.Invoke();
    }

    void UpdatePlayerVoiceEnergy(float current)
    {
        m_VoiceAmplitudeDestination = Mathf.Clamp01(current);
    }

    /// <summary>
    /// Called when new players connect to the game and set their initial <see cref="m_PlayerVoiceId"/>
    /// and when <see cref="VoiceChatManager.OnParticipantAdded(VivoxParticipant)"/> is called for existing players.
    /// </summary>
    public void SetupVoicePlayer()
    {
        m_VivoxParticipant = m_VoiceChat.GetVivoxParticipantById(playerVoiceId);
        if (m_VivoxParticipant != null)
        {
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
