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
    public PlayerRole role { get; private set; }
    [SerializeField]
    GameObject VRLocalPlayer,PCLocalPlayer, VRNetworkPlayer, PCNetworkPlayer;

    public string playerName { get; private set; } = "Player";

    [HideInInspector]
    public bool isSpawned = false;

    private void Start()
    {
        SetRole(XRGeneralSettings.Instance.AssignedSettings.activeLoader != null ? PlayerRole.VR : PlayerRole.PC);
    }

    public void SetRole(PlayerRole newRole)
    {
        role = newRole;
    }

    public void SetPlayerName(string name)
    {
        playerName = name;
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
