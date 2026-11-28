using Unity.Netcode;
using UnityEngine;

/// <summary>
/// クライアント・サーバー型（LocalOnly やテスト）で、接続してきたクライアントのロールに合った
/// プレイヤー Prefab を選ぶ。DA では各クライアントが自分の Prefab を出すので不要。
///
/// クライアントは接続データの先頭 1 バイトに自分のロールを入れて送る。
/// </summary>
public static class RolePrefabApproval
{
    static GameObject s_PCPrefab, s_VRPrefab;

    /// <summary>接続前に呼ぶ。ホストでもクライアントでも呼んでよい。</summary>
    public static void Configure(NetworkManager nm, GameObject pcPlayerPrefab, GameObject vrPlayerPrefab)
    {
        s_PCPrefab = pcPlayerPrefab;
        s_VRPrefab = vrPlayerPrefab;

        nm.NetworkConfig.ConnectionApproval = true;
        nm.NetworkConfig.ConnectionData = new[] { (byte)RoleResolver.Current };
        // PlayerPrefab を空にして、承認時に Prefab を指定する
        nm.NetworkConfig.PlayerPrefab = null;
        nm.ConnectionApprovalCallback = Approve;
    }

    static void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        var role = request.Payload != null && request.Payload.Length > 0 ? (PlayerRole)request.Payload[0] : PlayerRole.PC;
        var prefab = role == PlayerRole.VR ? s_VRPrefab : s_PCPrefab;

        response.Approved = true;
        response.CreatePlayerObject = prefab != null;
        if (prefab != null && prefab.TryGetComponent<NetworkObject>(out var no))
            response.PlayerPrefabHash = no.PrefabIdHash;
        response.Pending = false;
    }
}
