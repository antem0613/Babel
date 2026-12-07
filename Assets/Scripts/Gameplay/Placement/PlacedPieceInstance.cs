using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>配置された道のローカル実体に付く目印。</summary>
    public class PlacedPieceInstance : MonoBehaviour
    {
        public int Uid { get; internal set; }
        public int ItemId { get; internal set; }
        public int Variant { get; internal set; }
        public int Section { get; internal set; }
        public PathPieceDefinition Definition { get; internal set; }

        public static PlacedPieceInstance FromCollider(Collider c) => c != null ? c.GetComponentInParent<PlacedPieceInstance>() : null;

        public Bounds LocalBounds => Definition != null ? Definition.GetBounds(Variant) : new Bounds(Vector3.zero, Vector3.one);
    }
}
