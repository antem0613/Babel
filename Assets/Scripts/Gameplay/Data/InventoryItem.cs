using System;
using Unity.Netcode;

namespace Babel.Gameplay
{
    /// <summary>
    /// VR のインベントリの 1 枠。道の種類（<see cref="itemId"/>）と、その道の形・色などを決めるパターン番号（<see cref="variant"/>）。
    /// パターン番号は補充の時点で決まり、置いて消えるまで変わらない。パターンを持たない道は 0。
    /// </summary>
    public struct InventoryItem : INetworkSerializable, IEquatable<InventoryItem>
    {
        public int itemId;
        public int variant;

        public InventoryItem(int itemId, int variant = 0)
        {
            this.itemId = itemId;
            this.variant = variant;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref itemId);
            serializer.SerializeValue(ref variant);
        }

        public bool Equals(InventoryItem o) => itemId == o.itemId && variant == o.variant;
        public override bool Equals(object obj) => obj is InventoryItem o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(itemId, variant);
        public override string ToString() => variant == 0 ? $"{itemId}" : $"{itemId}#{variant}";
    }
}
