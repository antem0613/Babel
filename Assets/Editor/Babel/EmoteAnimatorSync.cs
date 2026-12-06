using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Babel.EditorTools
{
    /// <summary>
    /// <see cref="EmoteSet"/> を編集したら、その Animator Controller のエモートのステートをそろえる。
    /// Base Layer に、エントリーごとに「Emote&lt;番号&gt;」（タグ <see cref="EmoteSet.k_AutoStateTag"/>）を作ってクリップを入れ、
    /// 要らなくなった自動のステートは消す。タグの無いステート（Idle や手で作ったもの）には触れない。
    /// インスペクターでの編集と、ファイルの読み込み（外から変わったとき）の両方で動く。再生中の編集は、再生を止めたときにまとめて反映する。
    /// </summary>
    [InitializeOnLoad]
    public static class EmoteAnimatorSync
    {
        static readonly HashSet<EmoteSet> s_Pending = new();
        static bool s_Scheduled;

        static EmoteAnimatorSync()
        {
            EmoteSet.EditorChanged += Schedule;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) ScheduleFlush();
            };
        }

        /// <summary>ファイルが外から変わったとき（git pull など）も同期する。インスペクターでの編集は OnValidate から来る。</summary>
        class Postprocessor : AssetPostprocessor
        {
            static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                foreach (var path in imported)
                {
                    if (!path.EndsWith(".asset")) continue;
                    if (AssetDatabase.GetMainAssetTypeAtPath(path) != typeof(EmoteSet)) continue;
                    Schedule(AssetDatabase.LoadAssetAtPath<EmoteSet>(path));
                }
            }
        }

        static void Schedule(EmoteSet set)
        {
            if (set == null) return;
            s_Pending.Add(set);
            ScheduleFlush();
        }

        static void ScheduleFlush()
        {
            if (s_Scheduled || s_Pending.Count == 0) return;
            s_Scheduled = true;
            EditorApplication.delayCall += Flush;
        }

        static void Flush()
        {
            s_Scheduled = false;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return; // 止めたときにもう一度呼ばれる
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                ScheduleFlush();
                return;
            }
            var sets = s_Pending.ToArray();
            s_Pending.Clear();
            foreach (var set in sets)
                if (set != null) Sync(set);
        }

        /// <summary>同期する。変えたところがあれば true。</summary>
        public static bool Sync(EmoteSet set)
        {
            if (set.animatorController == null) return false;
            if (set.animatorController is not AnimatorController controller)
            {
                Debug.LogWarning($"[EmoteAnimatorSync] {set.name}: Animator Controller には元のコントローラーを入れてください（Override Controller は不可）", set);
                return false;
            }
            if (controller.layers.Length == 0) controller.AddLayer("Base Layer");
            var sm = controller.layers[0].stateMachine;
            bool changed = false;

            var auto = new Dictionary<string, AnimatorState>();
            var others = new HashSet<string>();
            foreach (var child in sm.states)
            {
                if (child.state.tag == EmoteSet.k_AutoStateTag) auto[child.state.name] = child.state;
                else others.Add(child.state.name);
            }
            var allNames = AllStateNames(sm);

            if (!others.Contains(set.idleState) && !allNames.Contains(set.idleState))
                Debug.LogWarning($"[EmoteAnimatorSync] {set.name}: 待機のステート「{set.idleState}」が {controller.name} にありません", set);

            var wanted = new HashSet<string>();
            for (int i = 0; i < set.Count; i++)
            {
                var entry = set.entries[i];
                if (entry.UsesCustomState)
                {
                    if (!allNames.Contains(entry.customState.Trim()))
                        Debug.LogWarning($"[EmoteAnimatorSync] {set.name}: 「{entry.displayName}」のステート「{entry.customState}」が {controller.name} にありません", set);
                    continue;
                }
                string name = EmoteSet.AutoStateName(i);
                if (others.Contains(name))
                {
                    Debug.LogWarning($"[EmoteAnimatorSync] {set.name}: {controller.name} に手で作った「{name}」があるので自動のステートを作れません。名前を変えるか、customState に指定してください", set);
                    continue;
                }
                wanted.Add(name);
                if (!auto.TryGetValue(name, out var state))
                {
                    state = sm.AddState(name, new Vector3(520f, 60f * i, 0f));
                    state.tag = EmoteSet.k_AutoStateTag;
                    state.writeDefaultValues = true;
                    auto[name] = state;
                    changed = true;
                }
                if (state.motion != entry.clip)
                {
                    state.motion = entry.clip;
                    changed = true;
                }
            }

            foreach (var kv in auto)
            {
                if (wanted.Contains(kv.Key)) continue;
                sm.RemoveState(kv.Value);
                changed = true;
            }

            if (changed)
            {
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssetIfDirty(controller);
                Debug.Log($"[EmoteAnimatorSync] {controller.name} のエモートのステートを {set.name} に合わせました（{wanted.Count} 個）", controller);
            }
            return changed;
        }

        static HashSet<string> AllStateNames(AnimatorStateMachine sm)
        {
            var names = new HashSet<string>();
            void Walk(AnimatorStateMachine m)
            {
                foreach (var s in m.states) names.Add(s.state.name);
                foreach (var c in m.stateMachines) Walk(c.stateMachine);
            }
            Walk(sm);
            return names;
        }
    }
}
