using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Network Manager（シーンをまたいで残るオブジェクト）に付ける。
/// ゲームから待機画面へ戻るときに StartMenu をもう一度読み込むと、シーン内の Network Manager が 2 つ目として出てくる。
/// 2 つ目は他のスクリプトが動く前に止めて捨てる（GameSession が本物の Transport を書き換えたり、
/// NetworkManager.OnDestroy が走ったりしないように）。
/// </summary>
[DefaultExecutionOrder(-32000)]
public class PersistentManagerGuard : MonoBehaviour
{
    public static bool IsDuplicateBeingDiscarded { get; private set; }

    void Awake()
    {
        var existing = NetworkManager.Singleton;
        if (existing == null || existing.gameObject == gameObject) return;

        // 非アクティブにすると、同じオブジェクトの残りのコンポーネントの Awake は呼ばれない
        IsDuplicateBeingDiscarded = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
        IsDuplicateBeingDiscarded = false;
        Debug.Log("[PersistentManagerGuard] 既存の Network Manager があるので、シーン内の複製を破棄しました");
    }
}
