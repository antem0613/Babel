using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// ワープのあな。置き方はジップラインと同じ（VR が道のソケット 2 か所を選ぶ。つなげる先が無ければ片方だけ残る）。
    /// 片方に PC が乗ると、もう片方へ移る（両方向）。傾きの制限は無く、長さだけ制限する。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Warp", fileName = "Warp")]
    public class WarpDefinition : ZiplineDefinition
    {
        [Header("ワープ")]
        [Tooltip("穴の上でこの半径（m、水平）に足元が入ると移る")]
        [Min(0.1f)] public float triggerRadius = 0.6f;
        [Tooltip("穴の見た目の色")]
        public Color holeColor = new(0.6f, 0.3f, 1f, 1f);

        void Reset()
        {
            minLength = 3f;
            maxLength = 25f;
            minSlope = 0f;
            maxSlope = 89f;
        }
    }
}
