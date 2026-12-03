using Unity.Netcode;

/// <summary>
/// 共有状態（進行・インベントリ・配置・パズル）を書き込む権限の判定。
/// Distributed Authority ではセッションオーナー、クライアント・サーバー型（LocalOnly やテスト）ではサーバー。
/// ゲームシステムの NetworkObject はこの権限者が所有するので、NetworkBehaviour 内では IsOwner と一致する。
/// </summary>
public static class GameAuthority
{
    public static bool HasAuthority
    {
        get
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || !nm.IsListening) return false;
            return nm.DistributedAuthorityMode ? nm.LocalClient != null && nm.LocalClient.IsSessionOwner : nm.IsServer;
        }
    }

    public static bool IsOnline
    {
        get
        {
            var nm = NetworkManager.Singleton;
            return nm != null && nm.IsListening;
        }
    }

    /// <summary>指定クライアントのロールを、そのプレイヤーオブジェクトから引く。見つからなければ false。</summary>
    public static bool TryGetRole(ulong clientId, out PlayerRole role)
    {
        foreach (var p in UnityEngine.Object.FindObjectsByType<NetworkPlayer>(UnityEngine.FindObjectsSortMode.None))
        {
            if (p.IsSpawned && p.OwnerClientId == clientId)
            {
                role = p.playerRole;
                return true;
            }
        }
        role = default;
        return false;
    }

    /// <summary>
    /// 送信元が期待したロールか。プレイヤーオブジェクトがまだ無い（テストのソロプレイなど）場合は許可する。
    /// </summary>
    public static bool SenderIs(ulong clientId, PlayerRole expected)
    {
        return !TryGetRole(clientId, out var role) || role == expected;
    }
}
