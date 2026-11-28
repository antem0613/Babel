using UnityEngine;

/// <summary>
/// ロールに合わせて PC 用 / VR 用の UI のどちらかだけを出す。起動画面でロールを変えたら切り替え直す。
/// 合う方の UI は、シーンで設定された初期状態（有効 / 無効）を尊重する。
/// </summary>
public class SwitchUI : MonoBehaviour
{
    [SerializeField] GameObject vrUI, pcUI;

    bool m_VRInitiallyActive, m_PCInitiallyActive;

    void Awake()
    {
        m_VRInitiallyActive = vrUI != null && vrUI.activeSelf;
        m_PCInitiallyActive = pcUI != null && pcUI.activeSelf;

        // 起動時は以前と同じく「合わない方を消す」だけ（合う方を有効にすると、他より先に Awake が走って順序が崩れる）
        var other = RoleResolver.IsVR ? pcUI : vrUI;
        if (other != null) other.SetActive(false);
        RoleResolver.RoleChanged += Apply;
    }

    void OnDestroy()
    {
        RoleResolver.RoleChanged -= Apply;
    }

    /// <summary>起動画面でロールを変えたとき。合う方はシーンの初期状態に戻し、合わない方は消す。</summary>
    void Apply(PlayerRole role)
    {
        bool vr = role == PlayerRole.VR;
        if (vrUI != null) vrUI.SetActive(vr && m_VRInitiallyActive);
        if (pcUI != null) pcUI.SetActive(!vr && m_PCInitiallyActive);
    }
}
