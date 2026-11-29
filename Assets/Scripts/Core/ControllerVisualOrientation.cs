using UnityEngine;
using UnityEngine.XR;

/// <summary>
/// コントローラーのモデルの向きを、実行環境のコントローラーの向きの出し方に合わせる。
/// <para>
/// コントローラー（XR Controller）は先端の向き（pointerRotation / aim）で動く。Quest Link などでは
/// 先端の向きが握りの向き（deviceRotation / grip）に対して 180° ロールして届き、モデルが上下逆に見える。
/// シミュレーターには先端の向きが無く握りの向きで動くので、ロールしない。
/// 毎フレーム、握りの向きから見た先端の「上」が本来の向き（握りを前へ約 60° 傾けた向き）と逆かを調べ、
/// 逆ならモデルを Z 軸まわりに 180° 回す。
/// </para>
/// </summary>
public class ControllerVisualOrientation : MonoBehaviour
{
    [SerializeField] XRNode m_Hand = XRNode.LeftHand;
    [Tooltip("向きを合わせるモデル（Controller Visual）")]
    [SerializeField] Transform m_Visual;
    [Tooltip("ロールしていないときのモデルの回転（XRI のリグと同じ値）")]
    [SerializeField] Vector3 m_VisualEuler = new(0f, 180f, 0f);
    [Tooltip("握りの向きに対する先端の向きの前傾（度）。上下が逆かどうかを見るだけなので大まかでよい")]
    [SerializeField] float m_AimPitch = 60f;

    static readonly InputFeatureUsage<Quaternion> k_PointerRotation = new("PointerRotation");

    /// <summary>いま先端の向きが 180° ロールしているとみなしているか。</summary>
    public bool Rolled { get; private set; }

    void OnEnable() => Apply(false);

    void Update()
    {
        var device = InputDevices.GetDeviceAtXRNode(m_Hand);
        bool rolled = Rolled;
        if (device.isValid &&
            device.TryGetFeatureValue(CommonUsages.deviceRotation, out var grip) &&
            device.TryGetFeatureValue(k_PointerRotation, out var aim))
        {
            var expectedUp = grip * Quaternion.Euler(m_AimPitch, 0f, 0f) * Vector3.up;
            float dot = Vector3.Dot(aim * Vector3.up, expectedUp);
            // 0 付近で切り替わり続けないよう、はっきり逆 / はっきり同じときだけ変える
            if (dot < -0.5f) rolled = true;
            else if (dot > 0.5f) rolled = false;
        }
        else rolled = false; // 先端の向きが無い（シミュレーター、握りの向きで動いている）
        if (rolled != Rolled) Apply(rolled);
    }

    void Apply(bool rolled)
    {
        Rolled = rolled;
        if (m_Visual == null) return;
        var rotation = Quaternion.Euler(m_VisualEuler);
        m_Visual.localRotation = rolled ? Quaternion.Euler(0f, 0f, 180f) * rotation : rotation;
    }
}
