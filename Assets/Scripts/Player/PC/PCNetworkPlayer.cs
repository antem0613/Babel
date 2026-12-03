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
