/// <summary>
/// テスト用の機能（チート、ロール検証の省略）を有効にするフラグ。
/// テスト用シーンの <c>TestSessionBootstrap</c> が全クライアントで同じ値に設定する。
/// 本番シーンでは false のまま。
/// </summary>
public static class DebugFlags
{
    public static bool Enabled { get; set; }

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => Enabled = false;
}
