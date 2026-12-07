using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    public struct PlacedPiece : INetworkSerializable, IEquatable<PlacedPiece>
    {
        public int uid;
        public int itemId;
        /// <summary>道のパターン番号（形・色などを決める。パターンを持たない道は 0）。</summary>
        public int variant;
        public Vector3 position;
        public byte rotationStep;
        /// <summary>置いたときの区間。通常モードのリトライでその区間の道だけ消すのに使う。</summary>
        public int section;
        /// <summary>ジップラインのゲートを立てたソケット（道の uid と番号）。ジップライン以外は 0。</summary>
        public int linkA, socketA;
        /// <summary>ジップラインの反対側のソケット。ゲートだけ（ケーブルをつながない）なら linkB は 0。</summary>
        public int linkB, socketB;

        public Quaternion Rotation => PlacementRules.RotationFromStep(rotationStep);
        public bool IsZipline => linkA != 0;
        public bool IsLinked => linkB != 0;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref uid);
            serializer.SerializeValue(ref itemId);
            serializer.SerializeValue(ref variant);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref rotationStep);
            serializer.SerializeValue(ref section);
            serializer.SerializeValue(ref linkA);
            serializer.SerializeValue(ref socketA);
            serializer.SerializeValue(ref linkB);
            serializer.SerializeValue(ref socketB);
        }

        public bool Equals(PlacedPiece o) =>
            uid == o.uid && itemId == o.itemId && variant == o.variant && position == o.position && rotationStep == o.rotationStep && section == o.section &&
            linkA == o.linkA && socketA == o.socketA && linkB == o.linkB && socketB == o.socketB;

        public override bool Equals(object obj) => obj is PlacedPiece o && Equals(o);
        public override int GetHashCode() => uid;
    }

    /// <summary>
    /// 配置された道の一覧を同期し、各クライアントでローカルに実体を作る／消す。
    /// 道は NetworkObject ではないので、ネットワーク Prefab の登録は要らない。
    /// </summary>
    public class PlacedPieceRegistry : NetworkBehaviour
    {
        public static PlacedPieceRegistry Instance { get; private set; }

        readonly NetworkList<PlacedPiece> m_Pieces = new(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        readonly NetworkVariable<int> m_NextUid = new(1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        readonly Dictionary<int, PlacedPieceInstance> m_Instances = new();
        readonly HashSet<int> m_Seen = new();
        readonly List<int> m_ToRemove = new();
        Transform m_Container;

        /// <summary>ローカルの実体が増減したとき。</summary>
        public event Action Changed;

        public int Count => IsSpawned ? m_Pieces.Count : 0;

        public IReadOnlyDictionary<int, PlacedPieceInstance> Instances => m_Instances;

        /// <summary>同期している配置の一覧。</summary>
        public IEnumerable<PlacedPiece> Pieces
        {
            get
            {
                if (!IsSpawned) yield break;
                for (int i = 0; i < m_Pieces.Count; i++) yield return m_Pieces[i];
            }
        }

        ItemCatalog Catalog => GameManager.Instance != null ? GameManager.Instance.Catalog : null;

        void Awake()
        {
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            m_Pieces.OnListChanged += OnListChanged;
            Reconcile();
        }

        public override void OnNetworkDespawn()
        {
            m_Pieces.OnListChanged -= OnListChanged;
            foreach (var inst in m_Instances.Values)
                if (inst != null) Destroy(inst.gameObject);
            m_Instances.Clear();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnListChanged(NetworkListEvent<PlacedPiece> e) => Reconcile();

        public bool TryGet(int uid, out PlacedPiece piece)
        {
            for (int i = 0; i < m_Pieces.Count; i++)
            {
                if (m_Pieces[i].uid == uid) { piece = m_Pieces[i]; return true; }
            }
            piece = default;
            return false;
        }

        /// <summary>同期リストとローカルの実体を一致させる。</summary>
        void Reconcile()
        {
            m_Seen.Clear();
            for (int i = 0; i < m_Pieces.Count; i++)
            {
                var p = m_Pieces[i];
                m_Seen.Add(p.uid);
                if (!m_Instances.ContainsKey(p.uid))
                    m_Instances[p.uid] = CreateInstance(p);
            }

            m_ToRemove.Clear();
            foreach (var kv in m_Instances)
                if (!m_Seen.Contains(kv.Key)) m_ToRemove.Add(kv.Key);
            foreach (var uid in m_ToRemove)
            {
                if (m_Instances[uid] != null) Destroy(m_Instances[uid].gameObject);
                m_Instances.Remove(uid);
            }

            Changed?.Invoke();
        }

        PlacedPieceInstance CreateInstance(PlacedPiece p)
        {
            var def = Catalog != null ? Catalog.Get<PathPieceDefinition>(p.itemId) : null;
            if (m_Container == null)
            {
                m_Container = new GameObject("Placed Pieces").transform;
            }

            GameObject go;
            if (p.IsZipline && def is ZiplineDefinition zip)
            {
                go = CreateZipline(p, zip);
            }
            else if (def != null && (go = def.Create(p.variant, m_Container, false, def.displayName)) != null)
            {
                go.transform.SetPositionAndRotation(p.position, p.Rotation);
            }
            else
            {
                Debug.LogWarning($"[PlacedPieceRegistry] unknown item {p.itemId}; placing a placeholder.");
                go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(m_Container, false);
                go.transform.SetPositionAndRotation(p.position + Vector3.up * 0.25f, p.Rotation);
                go.transform.localScale = new Vector3(2f, 0.5f, 2f);
            }
            go.name = $"{(def != null ? def.displayName : "Unknown")} #{p.uid}";

            var inst = go.AddComponent<PlacedPieceInstance>();
            inst.Uid = p.uid;
            inst.ItemId = p.itemId;
            inst.Variant = p.variant;
            inst.Section = p.section;
            inst.Definition = def;

            var host = go.GetComponent<PuzzleHost>();
            if (host == null) host = go.AddComponent<PuzzleHost>();
            host.AssignUid(p.uid);
            return inst;
        }

        /// <summary>ジップラインの実体。両端のソケットの位置は、そのソケットを持つ道の実体から求める。</summary>
        GameObject CreateZipline(PlacedPiece p, ZiplineDefinition def)
        {
            var a = ZiplineRules.TryGetSocket(p.linkA, p.socketA, out var sa) ? sa.position : p.position;
            Vector3? b = null;
            if (p.IsLinked && ZiplineRules.TryGetSocket(p.linkB, p.socketB, out var sb)) b = sb.position;
            var facing = m_Instances.TryGetValue(p.linkA, out var host) && host != null ? host.transform.forward : Vector3.forward;
            return ZiplineVisual.Build(m_Container, def, a, b, facing);
        }

        // ---- 権限者用 ----

        /// <summary>ジップラインを置く（判定は済んでいること）。b が無ければ linkB = 0（ゲートだけ）。</summary>
        public int AuthorityAddZipline(int itemId, SocketRef a, SocketRef b, int section)
        {
            if (!IsOwner) return 0;
            int uid = m_NextUid.Value;
            m_NextUid.Value = uid + 1;
            m_Pieces.Add(new PlacedPiece
            {
                uid = uid, itemId = itemId, position = a.position, section = section,
                linkA = a.uid, socketA = a.index, linkB = b.uid, socketB = b.IsValid ? b.index : 0,
            });
            return uid;
        }

        /// <summary>立っていた道が消えたジップラインを消す。</summary>
        void AuthorityRemoveOrphanZiplines()
        {
            for (int i = m_Pieces.Count - 1; i >= 0; i--)
            {
                var p = m_Pieces[i];
                if (!p.IsZipline) continue;
                if (Contains(p.linkA) && (!p.IsLinked || Contains(p.linkB))) continue;
                m_Pieces.RemoveAt(i);
            }
        }

        bool Contains(int uid)
        {
            for (int i = 0; i < m_Pieces.Count; i++) if (m_Pieces[i].uid == uid) return true;
            return false;
        }

        public int AuthorityAdd(int itemId, int variant, Vector3 position, byte rotationStep, int section)
        {
            if (!IsOwner) return 0;
            int uid = m_NextUid.Value;
            m_NextUid.Value = uid + 1;
            m_Pieces.Add(new PlacedPiece { uid = uid, itemId = itemId, variant = variant, position = position, rotationStep = (byte)(rotationStep % 4), section = section });
            return uid;
        }

        public bool AuthorityRemove(int uid)
        {
            if (!IsOwner) return false;
            for (int i = 0; i < m_Pieces.Count; i++)
            {
                if (m_Pieces[i].uid != uid) continue;
                m_Pieces.RemoveAt(i);
                if (PuzzleStateStore.Instance != null) PuzzleStateStore.Instance.AuthorityRemoveHost(uid);
                AuthorityRemoveOrphanZiplines();
                return true;
            }
            return false;
        }

        /// <summary>区間 fromSection 以降に置かれた道を消す（通常モードのリトライ用）。</summary>
        public void AuthorityRemoveFromSection(int fromSection)
        {
            if (!IsOwner) return;
            for (int i = m_Pieces.Count - 1; i >= 0; i--)
            {
                if (m_Pieces[i].section < fromSection) continue;
                int uid = m_Pieces[i].uid;
                m_Pieces.RemoveAt(i);
                if (PuzzleStateStore.Instance != null) PuzzleStateStore.Instance.AuthorityRemoveHost(uid);
            }
            AuthorityRemoveOrphanZiplines();
        }

        /// <summary>条件に合う道をまとめて消す（パズル状態と、立っていたジップラインも）。消した数を返す。</summary>
        public int AuthorityRemoveWhere(Predicate<PlacedPiece> match)
        {
            if (!IsOwner || match == null) return 0;
            int removed = 0;
            for (int i = m_Pieces.Count - 1; i >= 0; i--)
            {
                if (!match(m_Pieces[i])) continue;
                int uid = m_Pieces[i].uid;
                m_Pieces.RemoveAt(i);
                if (PuzzleStateStore.Instance != null) PuzzleStateStore.Instance.AuthorityRemoveHost(uid);
                removed++;
            }
            if (removed > 0) AuthorityRemoveOrphanZiplines();
            return removed;
        }

        public void AuthorityClear()
        {
            if (!IsOwner) return;
            m_Pieces.Clear();
        }
    }
}
