using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>配置済みの道を 1 つ消す使い捨てアイテム。</summary>
    [CreateAssetMenu(menuName = "Babel/Destroyer Item", fileName = "Destroyer")]
    public class DestroyerDefinition : ItemDefinition
    {
        public override ItemKind Kind => ItemKind.Destroyer;

        [Tooltip("狙える最大距離 (m)")]
        public float maxRange = 30f;
    }
}
