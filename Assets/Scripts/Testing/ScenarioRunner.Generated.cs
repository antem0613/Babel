using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>形をパターン番号から計算で作る道（ID 60〜）のシナリオ。T06 で実行する。</summary>
    public partial class ScenarioRunner
    {
        static string Signature(PieceLayout l) =>
            $"{l.parts.Count}|{l.bounds.center:F3}|{l.bounds.size:F3}|{l.exitPosition:F3}|{l.exitYaw:F1}|" +
            string.Join(";", l.parts.Select(p => $"{p.role}{p.position:F3}{p.size:F3}{p.group}"));

        IEnumerator GeneratedPieces()
        {
            var road = Game.Catalog.Get<RoadDefinition>(60);
            var crumble = Game.Catalog.Get<CrumbleRoadDefinition>(61);
            if (road == null || crumble == null) { Check(false, "生成の道（ID 60, 61）がカタログに無い"); yield break; }

            // ---- 同じ番号なら同じ形 ----
            bool same = true;
            foreach (GeneratedPieceDefinition def in new GeneratedPieceDefinition[] { road, crumble })
                for (int v = 1; v <= 50; v++) same &= Signature(def.Generate(v)) == Signature(def.Generate(v));
            Check(same, "同じパターン番号からは毎回同じ形になる");

            // ---- 多数のパターンを確かめる ----
            foreach (GeneratedPieceDefinition def in new GeneratedPieceDefinition[] { road, crumble })
            {
                int valid = 0, climb = 0;
                var problems = new List<string>();
                var shapes = new HashSet<string>();
                var tags = new HashSet<string>();
                for (int v = 1; v <= 1000; v++)
                {
                    var l = def.Generate(v);
                    if (!l.valid) continue;
                    valid++;
                    var size = l.bounds.size;
                    if (size.x > def.maxSize.x + 0.01f || size.y > def.maxSize.y + 0.01f || size.z > def.maxSize.z + 0.01f) problems.Add($"#{v} 大きすぎ {size}");
                    if (l.bounds.min.y < -0.01f) problems.Add($"#{v} 地面より下");
                    if (l.metrics.length < 3.5f || l.metrics.length > 11f) problems.Add($"#{v} 長さ {l.metrics.length:0.0}");
                    if (l.Climbable != (l.metrics.rise >= 1f)) problems.Add($"#{v} 登れる判定");
                    if (l.anchors.Count(a => a.kind == LayoutAnchor.Kind.ZiplineSocket) != 2) problems.Add($"#{v} ソケット");
                    if (l.Climbable) climb++;
                    shapes.Add($"{size.x:0.0}x{size.y:0.0}x{size.z:0.0}");
                    foreach (var t in l.tags) tags.Add(t);
                }
                Check(valid >= 950, $"{def.displayName}: 1000 通り中 {valid} 通りが渡れる形（95% 以上）");
                Check(problems.Count == 0, $"{def.displayName}: すべて大きさの制限内・地面より上・長さ 4〜10m 前後・ソケット 2 つ（問題 {problems.Count}: {string.Join(", ", problems.Take(5))}）");
                Check(shapes.Count >= 30, $"{def.displayName}: 外形が {shapes.Count} 種類あり、長さや形が変わる");
                Debug.Log($"[Scenario] info: {def.displayName} 登れる形 {climb}/{valid}、特徴 {string.Join(",", tags)}");
                if (def == road)
                {
                    Check(new[] { "straight", "turn", "scurve", "stairs", "ramp" }.All(tags.Contains), "みちには、まっすぐ・曲がる・S 字・階段・坂の形がある");
                    Check(climb > valid * 0.1f && climb < valid * 0.6f, $"みちには登れる形と登れない形の両方がある（{climb}/{valid}）");
                    var diffs = Enumerable.Range(1, 1000).Select(v => road.GetLayout(v)).Where(l => l.valid).Select(l => l.Difficulty).ToList();
                    Check(diffs.All(d => d <= 2), $"みちの難易度は 1〜2（最大 {diffs.Max()}）");
                }
                else
                {
                    var diffs = Enumerable.Range(1, 1000).Select(v => crumble.GetLayout(v)).Where(l => l.valid).Select(l => l.Difficulty).ToList();
                    Check(diffs.Min() >= 2 && diffs.Max() <= 4 && diffs.Distinct().Count() >= 2, $"くずれるゆかの難易度は 2〜4 で、パターンで変わる（{diffs.Min()}〜{diffs.Max()}）");
                    Check(climb == 0, "くずれるゆかは登らない");
                }
            }

            // ---- 抽選でパターン番号付きで出てくる ----
            var items = Enumerable.Range(0, 400).SelectMany(i => Game.Catalog.PickRefill(99, i, 1000f, 5, Game.Rules)).ToList();
            var generated = items.Where(it => it.itemId == 60 || it.itemId == 61).ToList();
            Check(generated.Count > 0 && generated.All(it => it.variant != 0 && ((GeneratedPieceDefinition)Game.Catalog.Get(it.itemId)).GetLayout(it.variant).valid),
                $"抽選で生成の道がパターン番号付きで出て、どれも渡れる形（{generated.Count} 個）");

            // ---- 組み立て: 当たり判定と見た目が分かれている ----
            int sample = road.GetLayout(Enumerable.Range(1, 200).First(v => road.GetLayout(v).valid && road.GetLayout(v).tags.Contains("stairs"))).parts.Count > 0
                ? Enumerable.Range(1, 200).First(v => road.GetLayout(v).valid && road.GetLayout(v).tags.Contains("stairs")) : 1;
            var real = road.Create(sample, null, false, "GenTest");
            real.transform.position = new Vector3(0, -300, 0);
            var colliders = real.GetComponentsInChildren<Collider>();
            var renderers = real.GetComponentsInChildren<Renderer>();
            Check(colliders.Length > 0 && renderers.Length > 0 && colliders.All(c => c.GetComponent<Renderer>() == null),
                $"実物は当たり判定と見た目が別のオブジェクト（当たり {colliders.Length} / 見た目 {renderers.Length}）");
            Check(real.GetComponentsInChildren<ZiplineSocket>().Length == 2, "実物には入口と出口にジップラインのソケットがある");
            Check(real.GetComponent<PieceVariant>() != null && real.GetComponent<PieceVariant>().variant == sample, "実物にパターン番号が付く");
            // 当たり判定は道の中での位置と大きさで比べる（ワールドの bounds は物理の同期が済むまで古いことがある）
            string ColliderSignature(GameObject go) => string.Join(";", go.GetComponentsInChildren<BoxCollider>()
                .Select(c => $"{go.transform.InverseTransformPoint(c.transform.position):F3}{c.transform.rotation.eulerAngles:F1}{c.size:F3}"));
            var colSignature = ColliderSignature(real);

            // 見た目を差し替えても、当たり判定は変わらない
            var oldSkin = road.skin;
            var tempSkin = ScriptableObject.CreateInstance<PieceSkin>();
            var tempMat = new Material(oldSkin.MaterialFor(PartRole.Floor)) { name = "TestSkinFloor" };
            tempSkin.entries.Add(new PieceSkin.Entry { role = PartRole.Floor, material = tempMat });
            tempSkin.fallback = oldSkin.fallback;
            road.skin = tempSkin;
            var reskinned = road.Create(sample, null, false, "GenTestSkin");
            road.skin = oldSkin;
            reskinned.transform.position = new Vector3(0, -300, 0);
            yield return null;
            Check(reskinned.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterial == tempMat), "スキンを変えると見た目の素材が変わる");
            Check(ColliderSignature(reskinned) == colSignature, "スキンを変えても当たり判定は同じ");
            Object.Destroy(real);
            Object.Destroy(reskinned);

            var ghost = crumble.Create(Enumerable.Range(1, 200).First(v => crumble.GetLayout(v).valid), null, true, "GenGhost");
            Check(ghost.GetComponentsInChildren<Collider>().Length == 0 && ghost.GetComponentsInChildren<MonoBehaviour>().Length == 0 && ghost.GetComponentsInChildren<Renderer>().Length > 0,
                "プレビュー・ミニチュア用は見た目だけ（当たり判定・スクリプト無し）");
            Object.Destroy(ghost);
            var cv = Enumerable.Range(1, 400).First(v => crumble.GetLayout(v).valid && crumble.GetLayout(v).groups.Count > 0);
            var cr = crumble.Create(cv, null, false, "GenCrumble");
            Check(cr.GetComponentsInChildren<CrumblingBlock>().Length == crumble.GetLayout(cv).groups.Count, "崩れる床の数だけ崩れる仕掛けが付く");
            Object.Destroy(cr);

            // ---- インベントリに入れて置くと、そのパターンの形で置かれる ----
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.3f);
            yield return Give(60);
            var inv = VRInventory.Instance;
            int gv = inv.Count > 0 ? inv.VariantAt(0) : 0;
            Check(inv.Count == 1 && inv[0] == 60 && gv != 0, $"生成の道はパターン番号付きでインベントリに入る（#{gv}）");
            var registry = PlacedPieceRegistry.Instance;
            var before = registry.Instances.Keys.ToList();
            inv.DebugPlaceFirst(new Vector3(-30, 0, -30), 0);
            yield return new WaitForSeconds(0.4f);
            var placed = registry.Instances.FirstOrDefault(kv => !before.Contains(kv.Key)).Value;
            Check(placed != null && placed.Variant == gv && placed.ItemId == 60, "置いた道は、インベントリのときと同じパターン番号で作られる");
            if (placed != null)
            {
                var pb = placed.GetComponentsInChildren<Collider>().Select(c => c.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                var lb = road.GetBounds(gv);
                Check(Mathf.Abs(pb.size.x - lb.size.x) < 0.1f && Mathf.Abs(pb.size.z - lb.size.z) < 0.1f, $"置いた実物の大きさが、そのパターンの外形と一致する（{pb.size:F1} / {lb.size:F1}）");
            }
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);

            // ---- 見本の道を実際に歩く ----
            var course = GameObject.Find("Course").transform;
            foreach (var tag in new[] { "stairs", "ramp" })
            {
                var piece = course.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("60_Road_") && t.name.Contains($"_{tag}_"));
                if (piece == null) { Check(false, $"見本の {tag} が無い"); continue; }
                int v = piece.GetComponent<PieceVariant>().variant;
                var layout = road.GetLayout(v);
                var exit = piece.TransformPoint(layout.exitPosition);
                yield return TeleportAndSettle(piece.TransformPoint(new Vector3(0, 0.55f, 0.3f)), piece.eulerAngles.y + layout.exitYaw * 0f);
                PC.SetMoveInput(new Vector2(0, 1));
                for (float t = 0; t < 6f && piece.InverseTransformPoint(PC.transform.position).z < layout.exitPosition.z - 0.4f; t += Time.deltaTime) yield return null;
                PC.SetMoveInput(Vector2.zero);
                yield return WaitGrounded();
                Check(PC.transform.position.y > exit.y - 0.25f, $"{tag} のみちを歩いて出口の高さ（{layout.metrics.rise:0.0}m 上）まで登れる（足元 {PC.transform.position.y - piece.position.y:0.0}m）");
                yield return BackToSpawn();
            }

            var cpiece = course.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("61_CrumbleRoad_") && t.GetComponentInChildren<CrumblingBlock>() != null);
            if (cpiece != null)
            {
                var block = cpiece.GetComponentInChildren<CrumblingBlock>();
                var top = block.GetComponentsInChildren<Collider>()[0].bounds;
                PC.Teleport(new Vector3(top.center.x, top.max.y + 0.1f, top.center.z), Quaternion.identity);
                yield return new WaitForSeconds(block.delay + 0.5f);
                Check(block.IsGone, $"生成のくずれるゆかも、乗ると {block.delay:0.0} 秒で崩れる");
                yield return BackToSpawn();
            }
        }
    }
}
