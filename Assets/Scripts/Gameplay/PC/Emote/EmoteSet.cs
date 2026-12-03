using System;
using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// PC プレイヤーのエモート一覧。Animator Controller のステート名と対応させる。
    /// コントローラーは「Babel/Setup/Build Content」で再生成できる。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Emote Set", fileName = "EmoteSet")]
    public class EmoteSet : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public string displayName = "Emote";
            public AnimationClip clip;
            [Tooltip("Animator Controller 上のステート名")]
            public string stateName = "Emote0";
            [Tooltip("0 なら clip の長さ")]
            public float durationOverride;

            public float Duration => durationOverride > 0f ? durationOverride : clip != null ? clip.length : 2f;
        }

        [Tooltip("待機に戻すステート名")]
        public string idleState = "Idle";
        public float crossFade = 0.15f;
        public List<Entry> entries = new();

        public Entry Get(int index) => index >= 0 && index < entries.Count ? entries[index] : null;
    }
}
