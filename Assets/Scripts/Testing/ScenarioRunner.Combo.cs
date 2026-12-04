using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>組み合わせの道（ID 67）のシナリオ。T06 で実行する。</summary>
    public partial class ScenarioRunner
    {
        IEnumerator GeneratedCombo()
        {
            var combo = Game.Catalog.Get<ComboPieceDefinition>(67);
            if (combo == null || combo.road == null || combo.gimmicks.Length == 0) { Check(false, "くみあわせのみち（ID 67）が無いか、部品が設定されていない"); yield break; }
            Check(!combo.gimmicks.Any(g => g.requiresVR) && !combo.gimmicks.Contains(combo.road), "組み合わせに使うのは、VR の案内が要らない生成のギミック");

            bool same = true;
            for (int v = 1; v <= 30; v++) same &= Signature(combo.Generate(v)) == Signature(combo.Generate(v));
            Check(same, "同じパターン番号からは毎回同じ組み合わせ・同じ形");

            const float top = PathSpine.FloorTop;
            int valid = 0, climb = 0;
            var problems = new List<string>();
            var invalids = new List<string>();
            var tags = new HashSet<string>();
            var diffs = new List<int>();
            var pairs = new HashSet<string>();
            for (int v = 1; v <= 500; v++)
            {
                var l = combo.Generate(v);
                if (!l.valid) { if (invalids.Count < 3) invalids.Add($"#{v} {l.invalidReason}"); continue; }
                valid++;
                var size = l.bounds.size;
                if (size.x > combo.maxSize.x + 0.01f || size.y > combo.maxSize.y + 0.01f || size.z > combo.maxSize.z + 0.01f) problems.Add($"#{v} 大きすぎ {size}");
                if (l.bounds.min.y < -0.01f) problems.Add($"#{v} 地面より下");
                if (l.modules.Count < 2 || l.modules.Count > 3) problems.Add($"#{v} 部品 {l.modules.Count} 個");
                if (l.anchors.Count(a => a.kind == LayoutAnchor.Kind.ZiplineSocket) != 2) problems.Add($"#{v} ソケット");
                int gimmicks = l.modules.Count(m => m.itemId != combo.road.id);
                if (gimmicks < 1) problems.Add($"#{v} ギミックが無い");
                for (int i = 1; i < l.modules.Count; i++)
                    if (l.modules[i].itemId == l.modules[i - 1].itemId && l.modules[i].itemId != combo.road.id) problems.Add($"#{v} 同じギミックが続く");

                // つなぎ目: 次の部品の入口が、前の部品の出口と同じ位置・向き
                int groups = 0;
                for (int i = 0; i < l.modules.Count; i++)
                {
                    var m = l.modules[i];
                    var def = (GeneratedPieceDefinition)Game.Catalog.Get(m.itemId);
                    var ml = def.GetLayout(m.variant);
                    groups += ml.groups.Count;
                    var exit = m.entry + Quaternion.Euler(0, m.yaw, 0) * (ml.exitPosition - new Vector3(0, top, 0));
                    float exitYaw = m.yaw + ml.exitYaw;
                    var next = i + 1 < l.modules.Count ? (l.modules[i + 1].entry, l.modules[i + 1].yaw) : (l.exitPosition, l.exitYaw);
                    if (Vector3.Distance(exit, next.Item1) > 0.01f || Mathf.Abs(Mathf.DeltaAngle(exitYaw, next.Item2)) > 0.1f) problems.Add($"#{v} つなぎ目 {i}");
                }
                if (groups != l.groups.Count) problems.Add($"#{v} 仕掛けの数 {l.groups.Count}/{groups}");
                if (Vector3.Distance(l.modules[0].entry, new Vector3(0, top, 0)) > 0.01f) problems.Add($"#{v} 入口");

                if (l.Climbable) climb++;
                foreach (var t in l.tags) tags.Add(t);
                diffs.Add(l.Difficulty);
                pairs.Add(string.Join("+", l.modules.Select(m => m.itemId)));
            }
            Check(valid >= 450, $"500 通り中 {valid} 通りが収まって渡れる形（{string.Join(", ", invalids)}）");
            Check(problems.Count == 0, $"どれも大きさの制限内・部品 2〜3 個・ギミック 1 個以上・同じギミックが続かない・つなぎ目が合う（問題 {problems.Count}: {string.Join(", ", problems.Take(5))}）");
            Check(new[] { "m2", "m3", "g1", "g2", "crumble", "plank", "bars", "bobbing", "sensors" }.All(tags.Contains), $"2 個と 3 個の組み合わせがあり、どのギミックも使われる（{string.Join(",", tags.Where(t => t.Length <= 8))}）");
            Check(pairs.Count >= 20, $"部品の並びが {pairs.Count} 通りある");
            Check(diffs.Count > 0 && diffs.Min() >= 2 && diffs.Max() <= 5 && diffs.Distinct().Count() >= 3, $"難易度は 2〜5 でパターンで変わる（{diffs.Min()}〜{diffs.Max()}）");
            Check(climb > 0 && climb < valid, $"登れる組み合わせと登れない組み合わせの両方がある（{climb}/{valid}）");

            // 組み立てると、部品の仕掛けがそのまま付く
            int cv = Enumerable.Range(1, 300).First(v => combo.GetLayout(v).valid && combo.GetLayout(v).modules.Count == 3);
            var cl = combo.GetLayout(cv);
            var go = combo.Create(cv, null, false, "ComboTest");
            go.transform.position = new Vector3(0, -300, 0);
            int behaviours = go.GetComponentsInChildren<CrumblingBlock>().Length + go.GetComponentsInChildren<RotatingPlatform>().Length
                + go.GetComponentsInChildren<MovingPlatform>().Length + go.GetComponentsInChildren<PCSensor>().Length;
            int expected = cl.groups.Values.Sum(b => (b.crumble ? 1 : 0) + (b.rotate ? 1 : 0) + (b.bob ? 1 : 0) + (b.sensor ? 1 : 0));
            Check(behaviours == expected && expected > 0, $"組み立てた実物に部品の仕掛けがすべて付く（{behaviours}/{expected}）");
            Check(go.GetComponentsInChildren<ZiplineSocket>().Length == 2, "ジップラインのソケットは全体の入口と出口の 2 つ");
            Object.Destroy(go);
            var ghost = combo.Create(cv, null, true, "ComboGhost");
            Check(ghost.GetComponentsInChildren<Collider>().Length == 0 && ghost.GetComponentsInChildren<Renderer>().Length > 0, "プレビュー・ミニチュア用は見た目だけ");
            Object.Destroy(ghost);

            // 抽選で出てくる
            var items = Enumerable.Range(0, 400).SelectMany(i => Game.Catalog.PickRefill(99, i, 1000f, 5, Game.Rules)).ToList();
            var combos = items.Where(it => it.itemId == 67).ToList();
            Check(combos.Count > 0 && combos.All(it => combo.GetLayout(it.variant).valid), $"抽選でくみあわせのみちが渡れるパターンで出る（{combos.Count} 個）");
            yield return ReleaseColors();

            // 見本: センサーに触れると、そのセンサーのある部品の入口へ戻される
            var sample = GeneratedSample("67_Combo_", "sensors");
            if (sample == null) { Check(false, "センサーを含むくみあわせのみちの見本が無い"); yield break; }
            var sl = combo.GetLayout(sample.GetComponent<PieceVariant>().variant);
            var sensorModule = sl.modules.First(m => Game.Catalog.Get(m.itemId) is SensorHallGenDefinition);
            var high = sample.GetComponentsInChildren<PCSensor>().OrderByDescending(s => s.transform.localPosition.y).First();
            float trip = PCSensor.LastTripTime;
            var feet = high.transform.position;
            feet.y = sample.TransformPoint(sensorModule.entry).y + 0.05f;
            yield return TeleportAndSettle(feet, sample.eulerAngles.y + sensorModule.yaw);
            yield return new WaitForSeconds(0.2f);
            var entryWorld = sample.TransformPoint(sensorModule.entry);
            Check(PCSensor.LastTripTime != trip && Vector3.Distance(PC.transform.position, entryWorld) < 1.2f,
                $"組み合わせの中のセンサーに触れると、その部品の入口へ戻される（入口から {Vector3.Distance(PC.transform.position, entryWorld):0.0}m）");
            yield return BackToSpawn();
        }
    }
}
