using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>1 つのパズル部品の状態。(hostUid, index) で部品を特定する。</summary>
    public struct PuzzleElementState : INetworkSerializable, IEquatable<PuzzleElementState>
    {
        public int hostUid;
        public short index;
        public bool on;
        /// <summary>時間制限付きで on になっている場合の off にする時刻（ServerTime 秒）。0 なら無期限。</summary>
        public double offAt;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref hostUid);
            serializer.SerializeValue(ref index);
            serializer.SerializeValue(ref on);
            serializer.SerializeValue(ref offAt);
        }

        public bool Equals(PuzzleElementState other) =>
            hostUid == other.hostUid && index == other.index && on == other.on && offAt.Equals(other.offAt);

        public override bool Equals(object obj) => obj is PuzzleElementState o && Equals(o);
        public override int GetHashCode() => HashCode.Combine(hostUid, index, on, offAt);
    }

    /// <summary>
    /// パズル部品の on/off をまとめて同期する。書き込みは権限者だけ。
    /// 部品は配置済みの道ごとにローカル生成されるので、NetworkObject を持たずにここで状態を引く。
    /// </summary>
    public class PuzzleStateStore : NetworkBehaviour
    {
        public static PuzzleStateStore Instance { get; private set; }

        readonly NetworkList<PuzzleElementState> m_States = new(null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        readonly Dictionary<long, int> m_IndexCache = new();
        bool m_CacheDirty = true;

        /// <summary>状態が変わったとき（全クライアント）。</summary>
        public event Action Changed;

        static long Key(int hostUid, int index) => ((long)hostUid << 16) ^ (ushort)index;

        void Awake()
        {
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            m_States.OnListChanged += OnListChanged;
            m_CacheDirty = true;
        }

        public override void OnNetworkDespawn()
        {
            m_States.OnListChanged -= OnListChanged;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnListChanged(NetworkListEvent<PuzzleElementState> e)
        {
            m_CacheDirty = true;
            Changed?.Invoke();
        }

        int Find(int hostUid, int index)
        {
            if (m_CacheDirty)
            {
                m_IndexCache.Clear();
                for (int i = 0; i < m_States.Count; i++)
                    m_IndexCache[Key(m_States[i].hostUid, m_States[i].index)] = i;
                m_CacheDirty = false;
            }
            return m_IndexCache.TryGetValue(Key(hostUid, index), out var idx) ? idx : -1;
        }

        public bool Get(int hostUid, int index)
        {
            if (!IsSpawned) return false;
            int i = Find(hostUid, index);
            return i >= 0 && m_States[i].on;
        }

        /// <summary>権限者用。</summary>
        public void AuthoritySet(int hostUid, int index, bool on, double offAt = 0)
        {
            if (!IsOwner) return;
            var state = new PuzzleElementState { hostUid = hostUid, index = (short)index, on = on, offAt = on ? offAt : 0 };
            int i = Find(hostUid, index);
            if (i >= 0)
            {
                if (!m_States[i].Equals(state)) m_States[i] = state;
            }
            else
            {
                m_States.Add(state);
                m_CacheDirty = true;
            }
        }

        /// <summary>権限者用。道を消したときにその道の部品状態を消す。</summary>
        public void AuthorityRemoveHost(int hostUid)
        {
            if (!IsOwner) return;
            for (int i = m_States.Count - 1; i >= 0; i--)
                if (m_States[i].hostUid == hostUid) m_States.RemoveAt(i);
            m_CacheDirty = true;
        }

        public void AuthorityClear()
        {
            if (!IsOwner) return;
            m_States.Clear();
            m_CacheDirty = true;
        }

        void Update()
        {
            if (!IsSpawned || !IsOwner) return;

            // 時間制限付きの on を戻す
            double now = NetworkManager.ServerTime.Time;
            for (int i = 0; i < m_States.Count; i++)
            {
                var s = m_States[i];
                if (s.on && s.offAt > 0 && now >= s.offAt)
                {
                    s.on = false;
                    s.offAt = 0;
                    m_States[i] = s;
                }
            }
        }

        // ---- 要求（クライアント → 権限者） ----

        /// <summary>PC が「使う」を押した。</summary>
        public void RequestInteract(PuzzleElement element)
        {
            if (!IsSpawned || element == null || element.Host == null) return;
            InteractRpc(element.Host.Uid, (short)element.Index);
        }

        /// <summary>PC が感圧板に乗った/降りた。</summary>
        public void RequestPlate(PuzzleElement element, bool pressed)
        {
            if (!IsSpawned || element == null || element.Host == null) return;
            PlateRpc(element.Host.Uid, (short)element.Index, pressed);
        }

        [Rpc(SendTo.Owner)]
        void InteractRpc(int hostUid, short index, RpcParams rpcParams = default)
        {
            if (!DebugFlags.Enabled && !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.PC)) return;
            var element = PuzzleHost.FindElement(hostUid, index);
            if (element != null) element.AuthorityInteract();
        }

        [Rpc(SendTo.Owner)]
        void PlateRpc(int hostUid, short index, bool pressed, RpcParams rpcParams = default)
        {
            if (!DebugFlags.Enabled && !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.PC)) return;
            var element = PuzzleHost.FindElement(hostUid, index);
            if (element != null) element.AuthorityPlate(pressed);
        }
    }
}
