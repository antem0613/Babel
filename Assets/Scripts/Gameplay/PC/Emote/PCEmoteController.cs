using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC アバターのエモート再生。PC Network Player に付ける。
    /// 所有者が <see cref="Request"/> すると全員のアバターで同じアニメーションが流れる。
    /// </summary>
    public class PCEmoteController : NetworkBehaviour
    {
        [SerializeField] EmoteSet m_EmoteSet;
        [Tooltip("未設定なら子から探す")]
        [SerializeField] Animator m_Animator;
        [Tooltip("連打防止の最短間隔 (秒)")]
        [SerializeField] float m_Cooldown = 0.3f;

        [Tooltip("自分（所有者）の画面では、エモート中以外は自分のアバターを隠す（一人称でカメラに体が映らないように）")]
        [SerializeField] bool m_HideForOwnerInFirstPerson = true;

        Coroutine m_Routine;
        float m_NextAllowed;
        Renderer[] m_Renderers;

        public EmoteSet Set => m_EmoteSet;
        public bool IsPlaying => m_Routine != null;
        public int CurrentIndex { get; private set; } = -1;

        /// <summary>再生開始（全クライアント）。引数は番号と長さ（ループするものは -1）。</summary>
        public event Action<int, float> EmoteStarted;
        public event Action EmoteEnded;

        /// <summary>このクライアントの PC アバターのエモート（PC ロールでなければ null）。</summary>
        public static PCEmoteController Local { get; private set; }

        void Awake()
        {
            if (m_Animator == null) m_Animator = GetComponentInChildren<Animator>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner) Local = this;
            m_Renderers = GetComponentsInChildren<Renderer>(true);
            UpdateOwnerVisibility();
        }

        void UpdateOwnerVisibility()
        {
            if (!IsOwner || !m_HideForOwnerInFirstPerson || m_Renderers == null) return;
            bool visible = m_Routine != null;
            foreach (var r in m_Renderers)
                if (r != null) r.enabled = visible;
        }

        public override void OnNetworkDespawn()
        {
            if (Local == this) Local = null;
        }

        /// <summary>所有者が呼ぶ。</summary>
        public bool Request(int index)
        {
            if (!IsSpawned || !IsOwner || m_EmoteSet == null || m_EmoteSet.Get(index) == null) return false;
            if (Time.time < m_NextAllowed) return false;
            m_NextAllowed = Time.time + m_Cooldown;
            PlayEmoteRpc((byte)index);
            return true;
        }

        /// <summary>再生中のエモートを止める（移動し始めたとき等）。</summary>
        public void RequestStop()
        {
            if (IsSpawned && IsOwner && IsPlaying) StopEmoteRpc();
        }

        [Rpc(SendTo.Everyone)]
        void PlayEmoteRpc(byte index) => PlayLocal(index);

        [Rpc(SendTo.Everyone)]
        void StopEmoteRpc() => StopLocal();

        /// <summary>ネットワークを介さずに再生する（テストやプレビュー用）。</summary>
        public void PlayLocal(int index)
        {
            var entry = m_EmoteSet != null ? m_EmoteSet.Get(index) : null;
            if (entry == null) return;
            if (m_Routine != null) StopCoroutine(m_Routine);
            m_Routine = StartCoroutine(PlayRoutine(index, entry));
            UpdateOwnerVisibility();
        }

        void StopLocal()
        {
            if (m_Routine == null) return;
            StopCoroutine(m_Routine);
            m_Routine = null;
            ReturnToIdle();
        }

        IEnumerator PlayRoutine(int index, EmoteSet.Entry entry)
        {
            CurrentIndex = index;
            // ループするものは止められるまで続ける（長さは -1 で知らせる）
            float duration = entry.loop ? -1f : entry.Duration;
            if (m_Animator != null && m_Animator.runtimeAnimatorController != null)
            {
                string state = m_EmoteSet.StateNameOf(index);
                if (m_Animator.HasState(0, Animator.StringToHash(state)))
                    m_Animator.CrossFadeInFixedTime(state, m_EmoteSet.crossFade, 0, 0f);
                else
                    Debug.LogWarning($"[PCEmoteController] Animator に「{state}」がありません（{entry.displayName}）。EmoteSet の Animator Controller を同期してください", this);
            }
            EmoteStarted?.Invoke(index, duration);

            if (entry.loop)
                while (true) yield return null;
            yield return new WaitForSeconds(duration);

            m_Routine = null;
            ReturnToIdle();
        }

        void ReturnToIdle()
        {
            CurrentIndex = -1;
            UpdateOwnerVisibility();
            if (m_Animator != null && m_Animator.runtimeAnimatorController != null && m_EmoteSet != null)
                m_Animator.CrossFadeInFixedTime(m_EmoteSet.idleState, m_EmoteSet.crossFade, 0);
            EmoteEnded?.Invoke();
        }
    }
}
