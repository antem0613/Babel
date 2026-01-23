using System;
using System.Globalization;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Vivox;
using Unity.XR.CoreUtils;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;

public class VRNetworkPlayer : NetworkBehaviour
{
    /// <summary>
    /// Speed at which voice amplitude changes.
    /// </summary>
    const float k_VoiceAmplitudeSpeed = 15.0f;

    /// <summary>
    /// Singleton Reference for the Local Player.
    /// </summary>
    public static VRNetworkPlayer LocalPlayer;

    [Header("Avatar Transform References"), Tooltip("Assign to local avatar transform.")]
    /// <summary>
    /// Non-Local player transforms.
    /// </summary>
    public Transform head;

    /// <summary>
    /// Non-Local player transforms.
    /// </summary>
    public Transform leftHand;

    /// <summary>
    /// Non-Local player transforms.
    /// </summary>
    public Transform rightHand;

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
    public Action<VRNetworkPlayer> onDisconnected;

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
    /// Player Name Tag.
    /// </summary>
    [Header("Player Name Tag"), SerializeField, Tooltip("Player Name Tag.")] protected bool m_UpdateObjectName = true;


    // /// <summary>
    // /// Head Renderers to change rendering mode for local players.
    // /// </summary>
    // [SerializeField, Tooltip("Head Renderers to change rendering mode for local players.")] protected Renderer[] m_HeadRends;

    /// <summary>
    /// Hand Objects to be disabled for the local player.
    /// </summary>
    [Header("Networked Hands"), SerializeField, Tooltip("Hand Objects to be disabled for the local player.")] protected GameObject[] m_handsObjects;

    /// <summary>
    /// Internal references to the Local Player Transforms.
    /// </summary>
    protected Transform m_LeftHandOrigin, m_RightHandOrigin, m_HeadOrigin;

    /// <summary>
    /// Reference to the local player XR Origin
    /// </summary>
    protected XROrigin m_XROrigin;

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

        if (m_HeadOrigin != null)
            head.SetPositionAndRotation(m_HeadOrigin.position, m_HeadOrigin.rotation);

        if (m_LeftHandOrigin != null)
            leftHand.SetPositionAndRotation(m_LeftHandOrigin.position, m_LeftHandOrigin.rotation);

        if (m_RightHandOrigin != null)
            rightHand.SetPositionAndRotation(m_RightHandOrigin.position, m_RightHandOrigin.rotation);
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

            // Setup Platform Type
            m_PlatformType.Value = (int)VRDeviceUnderstanding.CurrentPlatform;
            Debug.Log($"XRINetworkPlayer: Platform type set to {m_PlatformType.Value}");

            // Get Origin and set head.
            m_XROrigin = FindFirstObjectByType<XROrigin>();
            if (m_XROrigin != null)
            {
                m_HeadOrigin = m_XROrigin.Camera.transform;
            }
            else
            {
                UtilTools.Log("No XR Rig Available", 1);
            }

            SetupLocalPlayer();
        }
        CompleteSetup();
    }

    public override void OnNetworkDespawn()
    {
        base.OnNetworkDespawn();
        onDisconnected?.Invoke(this);
    }

    /// <summary>
    /// Called from <see cref="XRHandPoseReplicator"/> when swapping between hand tracking and controllers.
    /// </summary>
    /// <param name="left">Transform for Left Hand.</param>
    /// <param name="right">Transform for Right Hand.</param>
    public void SetHandOrigins(Transform left, Transform right)
    {
        m_LeftHandOrigin = left;
        m_RightHandOrigin = right;
    }

    /// <summary>
    /// Hides and disables Renderers and GameObjects on the Local Player.
    /// Also sets the initial values for <see cref="m_PlayerColor"/> and <see cref="m_PlayerName"/>.
    /// Finally we subscribe to any updates for Color and Name.
    /// </summary>
    /// <remarks>Only called on the Local Player.</remarks>
    protected virtual void SetupLocalPlayer()
    {
        foreach (var hand in m_handsObjects)
        {
            hand.SetActive(false);
        }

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
