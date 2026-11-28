using System;
using System.Globalization;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Vivox;
using Unity.XR.CoreUtils;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;

public class VRNetworkPlayer : NetworkPlayer
{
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
    /// Previous position of the head.
    /// </summary>
    protected Vector3 m_PrevHeadPos;

    ///<inheritdoc/>
    protected override void LateUpdate()
    {
        base.LateUpdate();

        if (m_HeadOrigin != null)
            head.SetPositionAndRotation(m_HeadOrigin.position, m_HeadOrigin.rotation);

        if (m_LeftHandOrigin != null)
            leftHand.SetPositionAndRotation(m_LeftHandOrigin.position, m_LeftHandOrigin.rotation);

        if (m_RightHandOrigin != null)
            rightHand.SetPositionAndRotation(m_RightHandOrigin.position, m_RightHandOrigin.rotation);
    }

    ///<inheritdoc/>
    public override void OnNetworkSpawn()
    {
        if (IsLocalPlayer)
        {
            // Set Local Player.
            LocalPlayer = this;
            if (NetworkGameManager.Instance != null)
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
}
