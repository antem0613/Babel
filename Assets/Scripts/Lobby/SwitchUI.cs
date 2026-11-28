using UnityEngine;

/// <summary>
/// 端末（ロール）に合わせて PC 用 / VR 用の UI のどちらかだけを出す。起動画面でロールを変えたら切り替え直す。
/// シーンではどちらを非表示にしておいてもよい（合う方をここで表示する）。
/// </summary>
public class SwitchUI : MonoBehaviour
{
    [SerializeField] GameObject vrUI, pcUI;

    void Awake()
    {
        // 合わない方は先に消す（その UI のスクリプトを動かさないため）
        var other = RoleResolver.IsVR ? pcUI : vrUI;
        if (other != null) other.SetActive(false);
        RoleResolver.RoleChanged += Apply;
    }

    void Start()
    {
        // 合う方の表示は、全スクリプトの Awake が済んだあと（NetworkGameManager などより先に UI が動かないように）
        Apply(RoleResolver.Current);
    }

    void OnDestroy()
    {
        RoleResolver.RoleChanged -= Apply;
    }

    void Apply(PlayerRole role)
    {
        bool vr = role == PlayerRole.VR;
        if (vrUI != null) vrUI.SetActive(vr);
        if (pcUI != null) pcUI.SetActive(!vr);
    }
}
