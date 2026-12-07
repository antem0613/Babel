using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>置いた道の上のソケット 1 か所（道の uid と、その道の中での番号）。</summary>
    public struct SocketRef
    {
        public int uid;
        public int index;
        public Vector3 position;

        public bool IsValid => uid != 0;
        public bool Same(int otherUid, int otherIndex) => uid == otherUid && index == otherIndex;
        public override string ToString() => $"#{uid}/{index}";
    }

    /// <summary>
    /// ジップラインを立てられるソケットの検索と、つなげられるかの判定。VR のプレビューと権限者の最終判定で同じものを使う。
    /// ソケットは VR が置いた道（<see cref="PlacedPieceRegistry"/> の実体）にあるものだけ。
    /// </summary>
    public static class ZiplineRules
    {
        static readonly List<ZiplineSocket> s_Sockets = new();

        /// <summary>置いた道のソケットをすべて返す（ジップライン自体は除く）。</summary>
        public static List<SocketRef> AllSockets()
        {
            var list = new List<SocketRef>();
            var registry = PlacedPieceRegistry.Instance;
            if (registry == null) return list;
            foreach (var kv in registry.Instances)
            {
                var inst = kv.Value;
                if (inst == null || inst.Definition is ZiplineDefinition) continue;
                inst.GetComponentsInChildren(true, s_Sockets);
                for (int i = 0; i < s_Sockets.Count; i++)
                    list.Add(new SocketRef { uid = kv.Key, index = i, position = s_Sockets[i].transform.position });
            }
            return list;
        }

        /// <summary>uid の道の index 番目のソケット。</summary>
        public static bool TryGetSocket(int uid, int index, out SocketRef socket)
        {
            socket = default;
            var registry = PlacedPieceRegistry.Instance;
            if (registry == null || uid == 0 || !registry.Instances.TryGetValue(uid, out var inst) || inst == null) return false;
            if (inst.Definition is ZiplineDefinition) return false;
            inst.GetComponentsInChildren(true, s_Sockets);
            if (index < 0 || index >= s_Sockets.Count) return false;
            socket = new SocketRef { uid = uid, index = index, position = s_Sockets[index].transform.position };
            return true;
        }

        /// <summary>ほかのジップライン（ゲートだけのものも）が使っているソケットか。</summary>
        public static bool IsUsed(int uid, int index)
        {
            var registry = PlacedPieceRegistry.Instance;
            if (registry == null) return false;
            foreach (var p in registry.Pieces)
            {
                if (!p.IsZipline) continue;
                if ((p.linkA == uid && p.socketA == index) || (p.linkB == uid && p.socketB == index)) return true;
            }
            return false;
        }

        /// <summary>a から張れるソケット（空いていて、別の道にあり、長さと傾きが制限内）。</summary>
        public static List<SocketRef> Candidates(SocketRef a, ZiplineDefinition def)
        {
            var result = new List<SocketRef>();
            foreach (var s in AllSockets())
            {
                if (s.uid == a.uid) continue;
                if (IsUsed(s.uid, s.index)) continue;
                if (!def.CanSpan(a.position, s.position)) continue;
                result.Add(s);
            }
            return result;
        }

        /// <summary>point に一番近い、条件に合うソケット（radius 以内）。</summary>
        public static bool TryFindNearest(Vector3 point, float radius, IEnumerable<SocketRef> sockets, out SocketRef best)
        {
            best = default;
            float bestDistance = radius;
            bool found = false;
            foreach (var s in sockets)
            {
                float d = Vector3.Distance(point, s.position);
                if (d > bestDistance) continue;
                best = s;
                bestDistance = d;
                found = true;
            }
            return found;
        }

        /// <summary>空いているソケット。</summary>
        public static List<SocketRef> FreeSockets()
        {
            var list = AllSockets();
            list.RemoveAll(s => IsUsed(s.uid, s.index));
            return list;
        }

        /// <summary>
        /// 権限者の判定。b が無効（uid 0）ならゲートだけ置く要求で、a からつなげるソケットが無いときだけ認める。
        /// </summary>
        public static PlacementResult Validate(ZiplineDefinition def, int aUid, int aIndex, int bUid, int bIndex)
        {
            if (def == null) return PlacementResult.WrongItemKind;
            if (!TryGetSocket(aUid, aIndex, out var a)) return PlacementResult.NoSocket;
            if (IsUsed(aUid, aIndex)) return PlacementResult.SocketUsed;
            if (bUid == 0)
                return Candidates(a, def).Count == 0 ? PlacementResult.Ok : PlacementResult.ZiplineCanConnect;
            if (!TryGetSocket(bUid, bIndex, out var b)) return PlacementResult.NoSocket;
            if (aUid == bUid) return PlacementResult.ZiplineOutOfRange;
            if (IsUsed(bUid, bIndex)) return PlacementResult.SocketUsed;
            if (!def.CanSpan(a.position, b.position)) return PlacementResult.ZiplineOutOfRange;
            return PlacementResult.Ok;
        }
    }
}
