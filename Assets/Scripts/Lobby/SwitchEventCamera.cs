using UnityEngine;

/// <summary>ロールに合わせて VR リグ / PC 用カメラを切り替え、UI の入力カメラを合わせる。起動画面でロールを変えたら切り替え直す。</summary>
public class SwitchEventCamera : MonoBehaviour
{
    [SerializeField] Camera vrCamera, pcCamera;
    [SerializeField] GameObject vrLocal;
    Canvas canvas;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        Apply(RoleResolver.Current);
        RoleResolver.RoleChanged += Apply;
    }

    void OnDestroy()
    {
        RoleResolver.RoleChanged -= Apply;
    }

    void Apply(PlayerRole role)
    {
        bool vr = role == PlayerRole.VR;
        if (vrLocal != null) vrLocal.SetActive(vr);
        if (pcCamera != null) pcCamera.gameObject.SetActive(!vr);
        if (canvas != null) canvas.worldCamera = vr ? vrCamera : pcCamera;
    }
}
