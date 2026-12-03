using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>道の難しさの種類。</summary>
    public enum PieceStyle
    {
        /// <summary>ただの地形</summary>
        Terrain,
        /// <summary>PC の操作のうまさが要る</summary>
        Athletic,
        /// <summary>PC と VR の協力（ボタン・色）が要る</summary>
        Puzzle,
        /// <summary>両方</summary>
        Both,
        /// <summary>落ちにくくする等の助け</summary>
        Assist,
    }

    public static class PieceStyleText
    {
        public static string ToJapanese(this PieceStyle s) => s switch
        {
            PieceStyle.Terrain => "地形",
            PieceStyle.Athletic => "アスレチック",
            PieceStyle.Puzzle => "パズル",
            PieceStyle.Both => "アスレチック＋パズル",
            PieceStyle.Assist => "助け",
            _ => s.ToString(),
        };
    }

    /// <summary>
    /// 道オブジェクトの定義。<see cref="prefab"/> はネットワーク Prefab ではなく、
    /// 配置リストの同期を受けて各クライアントがローカルに生成する見た目＋当たり判定。
    /// パズル部品（<see cref="PuzzleElement"/>）は prefab の中に置く。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Path Piece", fileName = "PathPiece")]
    public class PathPieceDefinition : ItemDefinition
    {
        public override ItemKind Kind => ItemKind.PathPiece;

        [Tooltip("配置される実体。ルートの原点が設置位置（底面中央を推奨）。")]
        public GameObject prefab;

        [Tooltip("カプセルに入れる縮小モデル。未設定なら prefab を縮小して使う。")]
        public GameObject miniature;

        [Range(1, 5)] public int difficulty = 1;

        [Tooltip("これを置くと上へ登れるか。抽選で「登れる道」の割合（GameRules.climbableShare）をそろえるのに使う。")]
        public bool climbable;

        [Tooltip("何で難しいか。表示と調整用。")]
        public PieceStyle style = PieceStyle.Terrain;

        [Tooltip("VR の色ボタンが必要なパズルを含むか。表示用。")]
        public bool requiresVR;

        [Tooltip("配置判定用の外形（ローカル座標、原点基準）。")]
        public Vector3 boundsCenter = new Vector3(0f, 0.25f, 0f);
        public Vector3 boundsSize = new Vector3(2f, 0.5f, 4f);

        public Bounds LocalBounds => new Bounds(boundsCenter, boundsSize);
    }
}
