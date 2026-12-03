using UnityEngine;

/// <summary>
/// PC プレイヤーのネットワーク表現。
/// NetworkTransform はこのオブジェクトのルートにあるので、ローカル所有者は
/// ルート自体をローカルの <see cref="PCPlayerController"/> に追従させる。
/// </summary>
public class PCNetworkPlayer : NetworkPlayer
{
    /// <summary>
    /// Singleton Reference for the Local Player.
    /// </summary>
    public static PCNetworkPlayer LocalPlayer;

    [Header("Avatar Transform References"), Tooltip("見た目のモデル。ルートの子として置き、ローカル位置は固定。")]
    public Transform body;

    /// <summary>しゃがんでいるか。PC 本人が書く。見た目はアニメーションで表す（アバターは縮めない）。</summary>
    readonly Unity.Netcode.NetworkVariable<bool> m_Crouching = new(false,
        Unity.Netcode.NetworkVariableReadPermission.Everyone, Unity.Netcode.NetworkVariableWritePermission.Owner);

    public bool IsCrouching => m_Crouching.Value;

    /// <summary>
    /// ローカルで操作しているキャラクター。シーン遷移で入れ替わるので null になったら探し直す。
    /// </summary>
    protected PCPlayerController m_PlayerController;

    public PCPlayerController playerController => m_PlayerController;

    ///<inheritdoc/>
    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (!IsOwner) return;

        if (m_PlayerController == null)
            m_PlayerController = FindFirstObjectByType<PCPlayerController>();

        if (m_PlayerController != null)
        {
            var t = m_PlayerController.transform;
            transform.SetPositionAndRotation(t.position, t.rotation);
            if (m_Crouching.Value != m_PlayerController.IsCrouching) m_Crouching.Value = m_PlayerController.IsCrouching;
        }
    }

    ///<inheritdoc/>
    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();
        if (IsLocalPlayer)
        {
            LocalPlayer = this;
            if (NetworkGameManager.Instance != null)
                NetworkGameManager.Instance.OnLocalClientStarted(NetworkObject.OwnerClientId);

            m_PlayerController = FindFirstObjectByType<PCPlayerController>();
            if (m_PlayerController == null)
                UtilTools.Log("PCNetworkPlayer: PCPlayerController not found in scene.", 1);

            SetupLocalPlayer();
        }
        CompleteSetup();
    }

    public override void OnNetworkDespawn()
    {
        if (LocalPlayer == this) LocalPlayer = null;
        base.OnNetworkDespawn();
    }
}
