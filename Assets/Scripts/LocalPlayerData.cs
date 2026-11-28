using UnityEngine;
using Unity.Netcode;
using UnityEngine.XR.Management;

public enum PlayerRole
{
    PC,
    VR
}

public class LocalPlayerData : Singleton<LocalPlayerData>
{
    /// <summary>ロールは <see cref="RoleResolver"/> が唯一の判定元。</summary>
    public PlayerRole role => RoleResolver.Current;
    [SerializeField]
    GameObject VRLocalPlayer,PCLocalPlayer, VRNetworkPlayer, PCNetworkPlayer;

    public string playerName { get; private set; } = "Player";

    [HideInInspector]
    public bool isSpawned = false;

    public void SetRole(PlayerRole newRole)
    {
        RoleResolver.SetOverride(newRole);
    }

    public void SetPlayerName(string name)
    {
        playerName = name;
    }

    /// <summary>
    /// クライアント・サーバー型（LocalOnly）で接続するとき用。サーバーが接続者のロールに合わせて Prefab を選ぶ。
    /// （以前は全員にホストの Prefab が使われていた）
    /// </summary>
    public void ConfigureClientServerApproval()
    {
        RolePrefabApproval.Configure(NetworkManager.Singleton, PCNetworkPlayer, VRNetworkPlayer);
    }

    public void SetPlayerPrefab()
    {
        if(role == PlayerRole.VR)
        {
            NetworkManager.Singleton.NetworkConfig.PlayerPrefab = VRNetworkPlayer;
        }
        else
        {
            NetworkManager.Singleton.NetworkConfig.PlayerPrefab = PCNetworkPlayer;
        }
    }
}
