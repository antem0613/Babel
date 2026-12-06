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
        // 先頭 1 バイトがロール、続きが「プレイヤーの ID 改行 ビルド ID」（UTF-8）
        var key = System.Text.Encoding.UTF8.GetBytes(PlayerIdentity.Current + "\n" + BuildIdentity.Current);
        var data = new byte[1 + key.Length];
        data[0] = (byte)RoleResolver.Current;
        System.Array.Copy(key, 0, data, 1, key.Length);
        nm.NetworkConfig.ConnectionData = data;
        // PlayerPrefab を空にして、承認時に Prefab を指定する
        nm.NetworkConfig.PlayerPrefab = null;
        nm.ConnectionApprovalCallback = Approve;
    }

    static void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        var role = request.Payload != null && request.Payload.Length > 0 ? (PlayerRole)request.Payload[0] : PlayerRole.PC;
        var prefab = role == PlayerRole.VR ? s_VRPrefab : s_PCPrefab;

        // PC と VR は 1 人ずつ。空いているロールなら、ゲームの途中でも入れる（接続が切れた人の入り直し）
        var nm = NetworkManager.Singleton;
        if (nm != null && request.ClientNetworkId != nm.LocalClientId)
        {
            string reason = null;
            string rest = request.Payload != null && request.Payload.Length > 1
                ? System.Text.Encoding.UTF8.GetString(request.Payload, 1, request.Payload.Length - 1) : "";
            int newline = rest.IndexOf('\n');
            string key = newline >= 0 ? rest.Substring(0, newline) : rest;
            string build = newline >= 0 ? rest.Substring(newline + 1) : "";
            var game = Babel.Gameplay.GameManager.Instance;
            if (!BuildIdentity.IsCompatible(build)) reason = BuildIdentity.MismatchReason(BuildIdentity.Current, build);
            else if (nm.ConnectedClientsIds.Count >= 2) reason = "部屋が満員です";
            // ゲーム中に接続が切れた人の戻りを待っている間は、その人しか入れない
            else if (game != null && game.IsSpawned && !game.IsReservedFor(key, role)) reason = Babel.Gameplay.GameManager.ReservedReason;
            else
                foreach (var id in nm.ConnectedClientsIds)
                    if (GameAuthority.TryGetRole(id, out var other) && other == role) reason = $"この部屋には既に {role} のプレイヤーがいます";
            if (reason != null)
            {
                response.Approved = false;
                response.Reason = reason;
                response.Pending = false;
                return;
            }
        }

        response.Approved = true;
        response.CreatePlayerObject = prefab != null;
        if (prefab != null && prefab.TryGetComponent<NetworkObject>(out var no))
            response.PlayerPrefabHash = no.PrefabIdHash;
        response.Pending = false;
    }
}
