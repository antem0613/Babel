using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// 実機のヘッドセットで VR として遊んでいる間は、マウスでの UI 操作を止める。
/// <para>
/// XRUIInputModule はマウスも UI のポインターとして扱い、カーソル位置を UI のカメラ（VR ではヘッドセット）で見て当たり判定する。
/// エディタで Quest Link などを使うと、Game ビューのカーソル位置の UI が頭の向きに合わせて反応してしまう。
/// シミュレーター（実機なし）ではシミュレーターの画面上のボタンをマウスで押すので止めない。PC ロールでは常に有効。
/// </para>
/// </summary>
public class VRMouseUIGuard : MonoBehaviour
{
    const float k_Interval = 0.5f;
    float m_Next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject(nameof(VRMouseUIGuard));
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<VRMouseUIGuard>();
    }

    void Update()
    {
        if (Time.unscaledTime < m_Next) return;
        m_Next = Time.unscaledTime + k_Interval;
        bool mouse = !(RoleResolver.IsVR && RoleResolver.IsXRDeviceActive);
        // シーンを読み込み直すと EventSystem も作り直されるので毎回探す（数は 1 つ）
        foreach (var module in FindObjectsByType<XRUIInputModule>(FindObjectsSortMode.None))
            if (module.enableMouseInput != mouse) module.enableMouseInput = mouse;
    }
}
