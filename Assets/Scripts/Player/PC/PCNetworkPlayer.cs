using System;
using System.Collections;
using System.Globalization;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Vivox;
using Unity.XR.CoreUtils;
using Unity.XR.CoreUtils.Bindings.Variables;
using UnityEngine;

public class PCNetworkPlayer : NetworkPlayer
{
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
    /// Internal references to the Local Player Transforms.
    /// </summary>
    protected Transform m_BodyOrigin;

    /// <summary>
    /// Reference to the local player XR Origin
    /// </summary>
    protected PCPlayerController m_PlayerController;

    /// <summary>
    /// Previous position of the head.
    /// </summary>
    protected Vector3 m_PrevHeadPos;

    ///<inheritdoc/>
    protected override void LateUpdate()
    {
        base.LateUpdate();

        if (m_BodyOrigin != null)
            body.SetPositionAndRotation(m_BodyOrigin.position, m_BodyOrigin.rotation);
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

            SetupLocalPlayer();
        }
        CompleteSetup();
    }
}
