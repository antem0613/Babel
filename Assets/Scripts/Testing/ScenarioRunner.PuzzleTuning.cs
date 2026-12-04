using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>手作りの協力パズルの調整値がパターン番号で変わること（5 段目）のシナリオ。T06 で実行する。</summary>
    public partial class ScenarioRunner
    {
        static readonly int[] k_TunedPieces = { 10, 11, 15, 17, 30, 31, 33, 41, 44, 47 };

        IEnumerator PuzzleTuning()
        {
            foreach (int id in k_TunedPieces)
            {
                var def = Game.Catalog.Get(id) as PathPieceDefinition;
                var tuning = def != null && def.prefab != null ? def.prefab.GetComponent<VariantTuning>() : null;
                if (tuning == null || tuning.entries.Length == 0) { Check(false, $"ID {id} に調整値の変化が無い"); continue; }
                string n = def.displayName;

                bool inRange = true, deterministic = true;
                var distinct = tuning.entries.Select(_ => new HashSet<float>()).ToArray();
                var diffs = new HashSet<int>();
                for (int v = 1; v <= 300; v++)
                {
                    var values = tuning.Values(v);
                    deterministic &= values.SequenceEqual(tuning.Values(v));
                    for (int i = 0; i < values.Length; i++)
                    {
                        var e = tuning.entries[i];
                        inRange &= values[i] >= Mathf.Min(e.min, e.max) - 1e-4f && values[i] <= Mathf.Max(e.min, e.max) + 1e-4f;
                        distinct[i].Add(Mathf.Round(values[i] * 1000f));
                    }
                    diffs.Add(def.DifficultyOf(v));
                }
                Check(def.UsesVariant && deterministic && inRange && distinct.All(d => d.Count >= 3),
                    $"{n}: パターンで {string.Join("・", tuning.entries.Select(e => e.field))} が範囲内で変わる（{string.Join("/", distinct.Select(d => d.Count))} 通り）");
                Check(diffs.All(d => d == def.difficulty || d == Mathf.Min(5, def.difficulty + 1)) && (def.difficulty == 5 || diffs.Count == 2),
                    $"{n}: 難易度は {def.difficulty}（難しい組み合わせなら +1）（{string.Join(",", diffs.OrderBy(d => d))}）");

                // 実物に値が入る。番号 0（シーンに直接置いた道）は作ったときの値のまま
                int sv = Enumerable.Range(1, 50).First(v => !tuning.Values(v).SequenceEqual(tuning.Values(v + 1)));
                var go = def.Create(sv, null, false, "TuningTest");
                go.transform.position = new Vector3(0, -300, 0);
                var t = go.GetComponent<VariantTuning>();
                var expected = tuning.Values(sv);
                bool applied = t.entries.Select((e, i) => Mathf.Abs(VariantTuning.Get(e) - expected[i]) < 1e-4f).All(x => x);
                Object.Destroy(go);
                var plain = def.Create(0, null, false, "TuningPlain");
                var tp = plain.GetComponent<VariantTuning>();
                bool untouched = tp.entries.Select((e, i) => Mathf.Abs(VariantTuning.Get(e) - VariantTuning.Get(tuning.entries[i])) < 1e-4f).All(x => x);
                Object.Destroy(plain);
                Check(applied && untouched, $"{n}: 置いた実物にそのパターンの値が入り、番号の無い道は元の値のまま");
            }

            // 渡れる範囲に収まっている
            float walk = 3f, crouchWalk = walk * 0.8f;
            var wind = Game.Catalog.Get<PathPieceDefinition>(30).prefab.GetComponent<VariantTuning>();
            var windCrouch = Game.Catalog.Get<PathPieceDefinition>(44).prefab.GetComponent<VariantTuning>();
            var pushes = Enumerable.Range(1, 300).Select(v => wind.Values(v)[1]).ToList();
            var crouchPushes = Enumerable.Range(1, 300).Select(v => windCrouch.Values(v)[1]).ToList();
            Check(pushes.All(p => -p > walk), $"かぜのみちの風はどのパターンでも歩く速さより強い（風よけが要る）（{-pushes.Max():0.0}〜{-pushes.Min():0.0}m/s）");
            Check(crouchPushes.All(p => -p * 0.5f < crouchWalk && -p > walk), "ふせるかぜのみちは、どのパターンでもしゃがめば少しずつ進める");

            // ボタンの案内に、そのパターンの時間が出る
            var bridgeDef = Game.Catalog.Get<PathPieceDefinition>(11);
            int bv = Enumerable.Range(1, 100).First(v => bridgeDef.prefab.GetComponent<VariantTuning>().Values(v)[0] <= 4f);
            var bridgeGo = bridgeDef.Create(bv, null, false, "PromptTest");
            bridgeGo.transform.position = new Vector3(0, -300, 0);
            var btn = bridgeGo.GetComponentInChildren<PCButton>();
            Check(btn.Prompt.Contains($"{btn.duration:0.#} 秒") && !btn.Prompt.Contains("{"), $"ボタンの案内にそのパターンの時間が出る（{btn.Prompt}）");
            Object.Destroy(bridgeGo);

            // 抽選でパターン番号付きで出る
            var items = Enumerable.Range(0, 400).SelectMany(i => Game.Catalog.PickRefill(99, i, 1000f, 5, Game.Rules)).ToList();
            var tuned = items.Where(it => k_TunedPieces.Contains(it.itemId)).ToList();
            Check(tuned.Count > 0 && tuned.All(it => it.variant != 0), $"調整値が変わる道は、抽選でパターン番号付きで出る（{tuned.Count} 個）");

            // 置いて動かす: じかんのはしは、そのパターンの時間だけ橋が出る
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.3f);
            yield return Give(11);
            var inv = VRInventory.Instance;
            int gv = inv.Count > 0 ? inv.VariantAt(0) : 0;
            var registry = PlacedPieceRegistry.Instance;
            var before = registry.Instances.Keys.ToList();
            inv.DebugPlaceFirst(new Vector3(-30, 0, -30), 0);
            yield return new WaitForSeconds(0.5f);
            var placed = registry.Instances.FirstOrDefault(kv => !before.Contains(kv.Key)).Value;
            if (placed == null || gv == 0) { Check(false, "じかんのはしをパターン番号付きで置けなかった"); yield break; }
            var button = placed.GetComponentInChildren<PCButton>();
            float want = bridgeDef.prefab.GetComponent<VariantTuning>().Values(gv)[0];
            var act = placed.GetComponentsInChildren<SignalActivator>().First(a => a.targets.Length > 0 && a.targets[0] != null);
            var bridge = act.targets[0];
            button.Interact();
            float t0 = -1f;
            for (float t = 0; t < 1f && t0 < 0f; t += Time.deltaTime) { if (bridge.activeSelf) t0 = Time.time; yield return null; }
            float t1 = -1f;
            for (float t = 0; t < want + 2f && t1 < 0f && t0 >= 0f; t += Time.deltaTime) { if (!bridge.activeSelf) t1 = Time.time; yield return null; }
            Check(t0 >= 0f && t1 >= 0f && Mathf.Abs((t1 - t0) - want) < 0.35f, $"置いたじかんのはしは、そのパターンの時間（{want:0.0} 秒）だけ橋が出る（{(t1 - t0):0.00} 秒）");
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
        }
    }
}
