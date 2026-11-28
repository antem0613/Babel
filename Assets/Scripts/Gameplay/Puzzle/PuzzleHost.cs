using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// パズル部品をまとめる単位。配置した道ならその道の uid、マップに固定で置いたものなら <see cref="fixedUid"/>。
    /// 部品の番号は子の <see cref="PuzzleElement"/> の並び順（全クライアントで同じ Prefab なので一致する）。
    /// </summary>
    [DisallowMultipleComponent]
    public class PuzzleHost : MonoBehaviour
    {
        /// <summary>マップ固定のホストは配置した道と被らないよう、この値以上の uid を使う。</summary>
        public const int k_FixedUidBase = 1_000_000;

        [Tooltip("マップに直接置く場合の uid（" + "1000000 以上）。配置される道では自動で上書きされる。")]
        [SerializeField] int fixedUid;

        static readonly Dictionary<int, PuzzleHost> s_Hosts = new();

        PuzzleElement[] m_Elements;
        int m_Uid;
        bool m_Registered;

        public int Uid => m_Uid;

        public IReadOnlyList<PuzzleElement> Elements
        {
            get
            {
                if (m_Elements == null) CollectElements();
                return m_Elements;
            }
        }

        public void SetFixedUidForEditor(int uid) => fixedUid = uid;

        void Awake()
        {
            CollectElements();
            if (m_Uid == 0 && fixedUid != 0) AssignUid(fixedUid);
        }

        void CollectElements()
        {
            m_Elements = GetComponentsInChildren<PuzzleElement>(true);
            for (int i = 0; i < m_Elements.Length; i++)
                m_Elements[i].Bind(this, i);
        }

        /// <summary>配置した道に uid を割り当てる（<see cref="PlacedPieceRegistry"/> が呼ぶ）。</summary>
        public void AssignUid(int uid)
        {
            if (m_Registered && s_Hosts.TryGetValue(m_Uid, out var h) && h == this) s_Hosts.Remove(m_Uid);
            m_Uid = uid;
            if (s_Hosts.ContainsKey(uid) && s_Hosts[uid] != null && s_Hosts[uid] != this)
                Debug.LogWarning($"[PuzzleHost] duplicate uid {uid}: {name}", this);
            s_Hosts[uid] = this;
            m_Registered = true;
        }

        void OnDestroy()
        {
            if (m_Registered && s_Hosts.TryGetValue(m_Uid, out var h) && h == this) s_Hosts.Remove(m_Uid);
        }

        public static PuzzleHost Find(int uid) => s_Hosts.TryGetValue(uid, out var h) ? h : null;

        public static PuzzleElement FindElement(int uid, int index)
        {
            var host = Find(uid);
            if (host == null) return null;
            var list = host.Elements;
            return index >= 0 && index < list.Count ? list[index] : null;
        }

        public static IEnumerable<PuzzleHost> All => s_Hosts.Values;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_Hosts.Clear();
    }
}
