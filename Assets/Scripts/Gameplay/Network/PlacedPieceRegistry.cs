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
        public Vector3 position;
        public byte rotationStep;
        /// <summary>置いたときの区間。ストーリーのリトライでその区間の道だけ消すのに使う。</summary>
        public int section;

        public Quaternion Rotation => PlacementRules.RotationFromStep(rotationStep);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref uid);
            serializer.SerializeValue(ref itemId);
            serializer.SerializeValue(ref position);
            serializer.SerializeValue(ref rotationStep);
            serializer.SerializeValue(ref section);
        }

        public bool Equals(PlacedPiece o) =>
            uid == o.uid && itemId == o.itemId && position == o.position && rotationStep == o.rotationStep && section == o.section;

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

        ItemCatalog Catalog => BabelGameManager.Instance != null ? BabelGameManager.Instance.Catalog : null;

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
            if (def != null && def.prefab != null)
            {
                go = Instantiate(def.prefab, p.position, p.Rotation, m_Container);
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
            inst.Section = p.section;
            inst.Definition = def;

            var host = go.GetComponent<PuzzleHost>();
            if (host == null) host = go.AddComponent<PuzzleHost>();
            host.AssignUid(p.uid);
            return inst;
        }

        // ---- 権限者用 ----

        public int AuthorityAdd(int itemId, Vector3 position, byte rotationStep, int section)
        {
            if (!IsOwner) return 0;
            int uid = m_NextUid.Value;
            m_NextUid.Value = uid + 1;
            m_Pieces.Add(new PlacedPiece { uid = uid, itemId = itemId, position = position, rotationStep = (byte)(rotationStep % 4), section = section });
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
                return true;
            }
            return false;
        }

        /// <summary>区間 fromSection 以降に置かれた道を消す（ストーリーのリトライ用）。</summary>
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
        }

        public void AuthorityClear()
        {
            if (!IsOwner) return;
            m_Pieces.Clear();
        }
    }
}
