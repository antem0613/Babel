using System;
using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC プレイヤーのエモート一覧（最大 <see cref="k_MaxCount"/> 個）。ラジアルメニューにはこの並び順で、上から時計回りに並ぶ。
    ///
    /// エモートを足す・変えるには、このアセットの <see cref="entries"/> を編集するだけでよい。
    /// エディターでは編集するたびに <see cref="animatorController"/> の Base Layer に
    /// 「Emote0, Emote1, …」（タグ <see cref="k_AutoStateTag"/>）のステートが自動で作られ、クリップが入る（要らなくなった分は消える）。
    /// ブレンドツリーや複数ステートのつながったエモートを作りたいときは、コントローラーに自分でステートを作り、
    /// その名前を <see cref="Entry.customState"/> に書く（自動のステートは作られない）。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Emote Set", fileName = "EmoteSet")]
    public class EmoteSet : ScriptableObject
    {
        /// <summary>自動で作るステートの名前の頭（後ろに番号が付く）。</summary>
        public const string k_AutoStatePrefix = "Emote";
        /// <summary>自動で作ったステートに付けるタグ。このタグのステートは同期のときに作り直し・削除される。</summary>
        public const string k_AutoStateTag = "AutoEmote";
        /// <summary>登録できるエモートの最大数（ラジアルメニューの 1 周に並ぶ数）。</summary>
        public const int k_MaxCount = 10;

        [Serializable]
        public class Entry
        {
            public string displayName = "Emote";
            [Tooltip("ラジアルメニューに出すアイコン（無ければ名前だけ）")]
            public Sprite icon;
            public AnimationClip clip;
            [Tooltip("ループして、動くか別のエモートを選ぶまで続ける")]
            public bool loop;
            [Tooltip("0 なら clip の長さ（ループのときは使わない）")]
            public float durationOverride;
            [Tooltip("空なら自動のステート（Emote<番号>）を使う。コントローラーに手で作ったステートを使うときだけ、その名前を書く")]
            public string customState;

            public float Duration => durationOverride > 0f ? durationOverride : clip != null ? clip.length : 2f;
            public bool UsesCustomState => !string.IsNullOrWhiteSpace(customState);
        }

        [Tooltip("ステートを自動で作る Animator Controller（PC アバターに付けるもの）")]
        public RuntimeAnimatorController animatorController;
        [Tooltip("待機に戻すステート名")]
        public string idleState = "Idle";
        public float crossFade = 0.15f;
        [Tooltip("最大 10 個。ラジアルメニューに上から時計回りに並ぶ")]
        public List<Entry> entries = new();

        public int Count => entries != null ? Mathf.Min(entries.Count, k_MaxCount) : 0;

        public Entry Get(int index) => index >= 0 && index < Count ? entries[index] : null;

        /// <summary><paramref name="index"/> 番のエモートで再生する Animator のステート名。</summary>
        public string StateNameOf(int index)
        {
            var e = Get(index);
            if (e == null) return null;
            return e.UsesCustomState ? e.customState.Trim() : AutoStateName(index);
        }

        public static string AutoStateName(int index) => k_AutoStatePrefix + index;

#if UNITY_EDITOR
        /// <summary>エディターで編集されたとき（Animator Controller の同期に使う。Editor 側が購読する）。</summary>
        public static event Action<EmoteSet> EditorChanged;

        void OnValidate()
        {
            if (entries != null && entries.Count > k_MaxCount)
            {
                Debug.LogWarning($"[EmoteSet] {name}: エモートは {k_MaxCount} 個までです。{k_MaxCount + 1} 個目以降を消しました", this);
                entries.RemoveRange(k_MaxCount, entries.Count - k_MaxCount);
            }
            EditorChanged?.Invoke(this);
        }

        [ContextMenu("Animator Controller を同期")]
        void SyncNow() => EditorChanged?.Invoke(this);
#endif
    }
}
