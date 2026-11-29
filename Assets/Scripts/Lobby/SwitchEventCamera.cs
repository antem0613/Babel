using UnityEngine;

/// <summary>
/// ロールに合わせて VR リグ / PC 用カメラを切り替え、UI の入力カメラを合わせる。起動画面でロールを変えたら切り替え直す。
/// <para>
/// この Canvas は PC 用カメラから遠く（数百 m 先）に置いた大きな World Space の Canvas。
/// VR のコントローラーのレイは数 m しか届かないので、VR では VR カメラを中心に縮めて手の届く距離へ寄せる
/// （カメラを中心にした相似変換なので、見た目の大きさと位置は変わらない）。PC に戻すと元の位置に戻す。
/// </para>
/// </summary>
public class SwitchEventCamera : MonoBehaviour
{
    [SerializeField] Camera vrCamera, pcCamera;
    [SerializeField] GameObject vrLocal;
    [Tooltip("VR のとき、VR カメラからこの距離（m）まで Canvas を寄せる。起動画面（1.4 m）より奥にする")]
    [SerializeField] float m_VRDistance = 1.6f;

    Canvas canvas;
    Vector3 m_PCPosition, m_PCScale;
    bool m_PCPlacementSaved;

    private void Awake()
    {
        canvas = GetComponent<Canvas>();
        m_PCPosition = transform.position;
        m_PCScale = transform.localScale;
        m_PCPlacementSaved = true;
        Apply(RoleResolver.Current);
        RoleResolver.RoleChanged += Apply;
    }

    System.Collections.IEnumerator Start()
    {
        // 起動直後はヘッドセットの位置がまだ定まっていないことがあるので、少し待って寄せ直す
        yield return new WaitForSeconds(1f);
        if (RoleResolver.IsVR) Place(true);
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
        Place(vr);
    }

    void Place(bool vr)
    {
        if (!m_PCPlacementSaved) return;
        transform.position = m_PCPosition;
        transform.localScale = m_PCScale;
        if (!vr || vrCamera == null) return;

        var eye = vrCamera.transform.position;
        var toCanvas = m_PCPosition - eye;
        float distance = Mathf.Abs(Vector3.Dot(toCanvas, transform.forward)); // Canvas の面までの距離
        if (distance <= m_VRDistance) return;
        float k = m_VRDistance / distance;
        transform.position = eye + toCanvas * k;
        transform.localScale = m_PCScale * k;
    }
}
