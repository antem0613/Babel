using System;
using UnityEngine;
using UnityEngine.XR.Management;
#if UNITY_EDITOR
using Unity.Multiplayer.Playmode;
#endif

/// <summary>
/// このクライアントが PC と VR のどちらとして遊ぶかを決める唯一の場所。
///
/// 優先順位:
/// 1. <see cref="SetOverride"/>（テスト用ブートストラップやデバッグメニューから）
/// 2. コマンドライン引数 <c>-babelRole PC|VR</c>
/// 3. エディタの Multiplayer Play Mode タグ "PC" / "VR"
/// 4. XR ローダーが有効なら VR、そうでなければ PC
/// </summary>
public static class RoleResolver
{
    public const string k_CommandLineArg = "-babelRole";
    public const string k_TagPC = "PC";
    public const string k_TagVR = "VR";

    static PlayerRole? s_Override;
    static PlayerRole? s_Cached;

    /// <summary>ロールが変わったとき（主に override 設定時）に呼ばれる。</summary>
    public static event Action<PlayerRole> RoleChanged;

    public static PlayerRole Current
    {
        get
        {
            if (s_Override.HasValue) return s_Override.Value;
            if (!s_Cached.HasValue) s_Cached = Detect();
            return s_Cached.Value;
        }
    }

    public static bool IsVR => Current == PlayerRole.VR;
    public static bool IsPC => Current == PlayerRole.PC;

    /// <summary>XR ローダーが初期化されているか（ランタイムがあるだけで true になることがある）。</summary>
    public static bool IsXRLoaderActive
    {
        get
        {
            var settings = XRGeneralSettings.Instance;
            return settings != null && settings.Manager != null && settings.Manager.activeLoader != null;
        }
    }

    /// <summary>
    /// 実機の HMD が動いているか。ローダーが動いていて、表示が出ていて、頭の位置が取れているとき true。
    /// シミュレーター利用時や、ランタイムはあるが HMD が繋がっていないときは false。
    /// </summary>
    public static bool IsXRDeviceActive
    {
        get
        {
            if (!IsXRLoaderActive) return false;
            var display = XRGeneralSettings.Instance.Manager.activeLoader.GetLoadedSubsystem<UnityEngine.XR.XRDisplaySubsystem>();
            if (display == null || !display.running) return false;
            var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(UnityEngine.XR.XRNode.Head);
            return head.isValid;
        }
    }

    /// <summary>起動時に自動判定したロール（明示指定を除く）。起動画面の「自動」に使う。</summary>
    public static PlayerRole DetectedRole
    {
        get
        {
            if (!s_Cached.HasValue) s_Cached = Detect();
            return s_Cached.Value;
        }
    }

    /// <summary>
    /// XR を起動する（起動画面で VR を選んだとき）。HMD が使える状態になれば true。
    /// 起動時に XR を初期化しない設定や、PC を選んで止めたあとに使う。
    /// </summary>
    public static bool TryStartXR()
    {
        var settings = XRGeneralSettings.Instance;
        if (settings == null || settings.Manager == null) return false;
        if (settings.Manager.activeLoader == null)
        {
            settings.Manager.InitializeLoaderSync();
            if (settings.Manager.activeLoader == null) return false;
        }
        settings.Manager.StartSubsystems();
        return IsXRDeviceActive;
    }

    /// <summary>PC として遊ぶのに XR が動いていたら止める（HMD が繋がった PC でのテスト用）。</summary>
    public static void StopXRIfRunning()
    {
        if (!IsXRLoaderActive) return;
        var manager = XRGeneralSettings.Instance.Manager;
        manager.StopSubsystems();
        manager.DeinitializeLoader();
        Debug.Log("[RoleResolver] PC ロールなので XR を停止しました");
    }

    /// <summary>ロールを固定する。null で解除して自動判定に戻す。</summary>
    public static void SetOverride(PlayerRole? role)
    {
        var before = Current;
        s_Override = role;
        if (Current != before) RoleChanged?.Invoke(Current);
    }

    public static bool HasOverride => s_Override.HasValue;

    /// <summary>コマンドライン・MPPM タグなど、明示的な指定があるか（XR 判定以外）。</summary>
    public static bool TryGetExplicitRole(out PlayerRole role)
    {
        if (s_Override.HasValue) { role = s_Override.Value; return true; }
        if (TryParseCommandLine(out role)) return true;
        if (TryGetPlaymodeTag(out role)) return true;
        role = default;
        return false;
    }

    static PlayerRole Detect()
    {
        if (TryGetExplicitRole(out var role)) return role;
        // 以前の判定（ローダーの有無）に合わせる。HMD 未接続でもランタイムがあれば VR になりうるので、
        // テストでは明示指定（タグ / 引数 / TestSessionBootstrap）を使う
        return IsXRLoaderActive ? PlayerRole.VR : PlayerRole.PC;
    }

    static bool TryParseCommandLine(out PlayerRole role)
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            string value = null;
            if (a.Equals(k_CommandLineArg, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                value = args[i + 1];
            else if (a.StartsWith(k_CommandLineArg + "=", StringComparison.OrdinalIgnoreCase))
                value = a.Substring(k_CommandLineArg.Length + 1);

            if (value != null && TryParse(value, out role)) return true;
        }
        role = default;
        return false;
    }

    static bool TryGetPlaymodeTag(out PlayerRole role)
    {
#if UNITY_EDITOR
        try
        {
            foreach (var tag in CurrentPlayer.ReadOnlyTags())
                if (TryParse(tag, out role)) return true;
        }
        catch (Exception)
        {
            // MPPM が使えない環境では無視
        }
#endif
        role = default;
        return false;
    }

    public static bool TryParse(string value, out PlayerRole role)
    {
        if (string.Equals(value, k_TagPC, StringComparison.OrdinalIgnoreCase)) { role = PlayerRole.PC; return true; }
        if (string.Equals(value, k_TagVR, StringComparison.OrdinalIgnoreCase)) { role = PlayerRole.VR; return true; }
        role = default;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        // Enter Play Mode Options でドメインリロードを切っている場合に前回の値を持ち越さない
        s_Override = null;
        s_Cached = null;
        RoleChanged = null;
    }
}
