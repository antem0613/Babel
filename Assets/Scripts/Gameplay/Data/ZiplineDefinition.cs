using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// ジップライン。VR が置いた道の「ソケット」（<see cref="ZiplineSocket"/>）2 か所にゲートを立て、その間にケーブルを張る。
    /// 1 つ目のゲートを置いたとき、長さと傾きの制限内につなげるソケットが無ければ、ゲートだけを残してケーブルは張らない。
    /// 使ったソケット（ゲートだけのものも）は、ほかのジップラインには使えない。
    /// <see cref="PathPieceDefinition.prefab"/> はゲート 1 本の見た目（ミニチュアとプレビュー用）。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Zipline", fileName = "Zipline")]
    public class ZiplineDefinition : AttachmentDefinition
    {
        [Header("長さと傾き")]
        [Tooltip("2 つのソケットの間の距離の最小（m）")]
        [Min(1f)] public float minLength = 5f;
        [Tooltip("2 つのソケットの間の距離の最大（m）")]
        [Min(1f)] public float maxLength = 16f;
        [Tooltip("傾きの最小（度）。これより緩いと滑らない")]
        [Range(0f, 89f)] public float minSlope = 3f;
        [Tooltip("傾きの最大（度）")]
        [Range(1f, 89f)] public float maxSlope = 30f;

        [Header("配置")]
        [Tooltip("手からこの距離（m、ワールド）以内のソケットに吸い付く")]
        [Min(0.1f)] public float socketSnapRadius = 2f;
        [Tooltip("ケーブルを張る高さ（ソケットから, m）")]
        [Min(0.5f)] public float cableHeight = 3f;
        [Tooltip("ケーブルの見た目")]
        public Material cableMaterial;

        [Header("滑る速さ")]
        [Tooltip("つかまった直後の速さ（m/s）")]
        [Min(0f)] public float startSpeed = 3f;
        [Tooltip("加速（m/s²）")]
        [Min(0f)] public float acceleration = 6f;
        [Tooltip("最高速（m/s）")]
        [Min(0.1f)] public float maxSpeed = 10f;

        /// <summary>a と b の間に張れるか（長さと傾き）。</summary>
        public bool CanSpan(Vector3 a, Vector3 b)
        {
            var d = b - a;
            float length = d.magnitude;
            if (length < minLength || length > maxLength) return false;
            float horizontal = new Vector2(d.x, d.z).magnitude;
            float slope = Mathf.Atan2(Mathf.Abs(d.y), horizontal) * Mathf.Rad2Deg;
            return slope >= minSlope && slope <= maxSlope;
        }
    }
}
