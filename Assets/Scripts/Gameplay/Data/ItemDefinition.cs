using UnityEngine;

namespace Babel.Gameplay
{
    public enum ItemKind
    {
        /// <summary>配置すると道になる。</summary>
        PathPiece,
        /// <summary>配置済みの道を 1 つ消して自分も消える。</summary>
        Destroyer,
    }

    /// <summary>
    /// VR のインベントリに入るアイテムの共通定義。ネットワークでは <see cref="id"/> だけをやり取りする。
    /// </summary>
    public abstract class ItemDefinition : ScriptableObject
    {
        [Tooltip("カタログ内で一意の ID（1 以上）。ネットワーク同期に使うので、公開後は変えないこと。")]
        public int id = 1;

        public string displayName = "Item";

        [Tooltip("カプセルの色。ミニチュアが無いときの見分けにも使う。")]
        public Color capsuleColor = Color.white;

        [Tooltip("抽選時の重み。0 なら抽選されない。")]
        [Min(0f)] public float weight = 1f;

        public abstract ItemKind Kind { get; }
    }
}
