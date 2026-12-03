using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC が上に立ったときの床の性質。ベルトコンベア（流される）、すべる床（止まりにくい）、ジャンプ台（跳ね上げる）。
    /// 当たり判定を持つオブジェクトか、その親に付ける。
    /// </summary>
    public class PCSurface : MonoBehaviour
    {
        [Header("ベルトコンベア")]
        [Tooltip("ローカルの +Z 方向へ流す速さ（m/s）。0 なら流さない。")]
        public float beltSpeed;
        [Tooltip("on の間は流れが逆になる（未設定なら逆にならない）")]
        public SignalRef beltReverse = new();

        [Header("すべる床")]
        public bool slippery;
        [Tooltip("すべる床で速さが変わる加速度（m/s²）。小さいほど止まりにくい")]
        [Min(0.1f)] public float slipAcceleration = 3f;

        [Header("ジャンプ台")]
        [Tooltip("乗ったときに上へ跳ね上げる速さ（m/s）。0 なら跳ねない。12 で約 5m")]
        public float bounceSpeed;
        [Tooltip("on の間だけ跳ねる（未設定なら常に跳ねる）")]
        public SignalRef bounceEnabled = new();

        [Header("トランポリン")]
        [Tooltip("落ちてきた高さの何倍まで跳ね返すか。0 ならトランポリンではない（ジャンプ台の速さを使う）")]
        [Min(0f)] public float reboundMultiplier;
        [Tooltip("トランポリンで跳ね返る高さの最小（m）。立っているだけ・低い所から乗ったときはこの高さ")]
        [Min(0f)] public float minReboundHeight = 1f;
        [Tooltip("トランポリンで跳ね返る高さの最大（m）")]
        [Min(0.1f)] public float maxReboundHeight = 12f;

        public bool IsBouncy => (bounceSpeed > 0f || reboundMultiplier > 0f) && (!bounceEnabled.HasSource || bounceEnabled.IsOn);

        /// <summary>跳ね上げる速さ（m/s）。fallHeight は着地までに落ちてきた高さ。</summary>
        public float BounceSpeed(float fallHeight, float gravity)
        {
            if (reboundMultiplier <= 0f) return bounceSpeed;
            float height = Mathf.Clamp(fallHeight * reboundMultiplier, minReboundHeight, maxReboundHeight);
            return Mathf.Sqrt(2f * gravity * height);
        }

        /// <summary>今の流れ（ワールド、m/s）。</summary>
        public Vector3 BeltVelocity
        {
            get
            {
                if (Mathf.Approximately(beltSpeed, 0f)) return Vector3.zero;
                bool reversed = beltReverse.HasSource && beltReverse.IsOn;
                return transform.TransformDirection(Vector3.forward) * (reversed ? -beltSpeed : beltSpeed);
            }
        }
    }
}
