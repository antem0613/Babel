using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>パターンで形と中身が変わるギミック（ID 62〜66）のシナリオ。T06 で実行する。</summary>
    public partial class ScenarioRunner
    {
        Transform GeneratedSample(string prefix, string tag = null) =>
            GameObject.Find("Course").transform.Cast<Transform>()
                .FirstOrDefault(t => t.name.StartsWith(prefix) && (tag == null || t.name.Contains($"_{tag}_")));

        IEnumerator GeneratedGimmicks()
        {
            var defs = new (int id, int minD, int maxD, string[] tags)[]
            {
                (62, 2, 4, new[] { "single", "cross", "double" }),
                (63, 2, 4, new[] { "low", "high", "mixed" }),
                (64, 3, 5, new[] { "gap", "nogap" }),
                (65, 3, 4, new[] { "alternate", "progressive" }),
                (66, 2, 4, new[] { "low", "high", "mixed" }),
            };
            foreach (var (id, minD, maxD, expectTags) in defs)
            {
                var def = Game.Catalog.Get(id) as GeneratedPieceDefinition;
                if (def == null) { Check(false, $"生成のギミック ID {id} がカタログに無い"); continue; }
                bool same = true;
                for (int v = 1; v <= 30; v++) same &= Signature(def.Generate(v)) == Signature(def.Generate(v));
                int valid = 0, climb = 0;
                var problems = new List<string>();
                var invalids = new List<string>();
                var shapes = new HashSet<string>();
                var tags = new HashSet<string>();
                var diffs = new List<int>();
                for (int v = 1; v <= 1000; v++)
                {
                    var l = def.Generate(v);
                    if (!l.valid) { if (invalids.Count < 3) invalids.Add($"#{v} {l.invalidReason}"); continue; }
                    valid++;
                    var size = l.bounds.size;
                    if (size.x > def.maxSize.x + 0.01f || size.y > def.maxSize.y + 0.01f || size.z > def.maxSize.z + 0.01f) problems.Add($"#{v} 大きすぎ {size}");
                    if (l.bounds.min.y < -0.01f) problems.Add($"#{v} 地面より下");
                    if (l.anchors.Count(a => a.kind == LayoutAnchor.Kind.ZiplineSocket) != 2) problems.Add($"#{v} ソケット");
                    if (l.Climbable) climb++;
                    shapes.Add($"{size.x:0.0}x{size.y:0.0}x{size.z:0.0}");
                    foreach (var t in l.tags) tags.Add(t);
                    diffs.Add(l.Difficulty);
                }
                string n = def.displayName;
                Check(same, $"{n}: 同じパターン番号からは毎回同じ形");
                Check(valid >= 950, $"{n}: 1000 通り中 {valid} 通りが渡れる形（{string.Join(", ", invalids)}）");
                Check(problems.Count == 0,
                    $"{n}: 大きさの制限内・地面より上・ソケット 2 つ（{string.Join(", ", problems.Take(5))}）");
                Check(shapes.Count >= (id == 64 ? 6 : 8), $"{n}: 外形が {shapes.Count} 種類ある");
                Check(expectTags.All(tags.Contains), $"{n}: パターンに {string.Join("・", expectTags)} がある（{string.Join(",", tags)}）");
                Check(diffs.Count > 0 && diffs.Min() >= minD && diffs.Max() <= maxD && diffs.Distinct().Count() >= 2,
                    $"{n}: 難易度は {minD}〜{maxD} でパターンで変わる（{(diffs.Count > 0 ? diffs.Min() : 0)}〜{(diffs.Count > 0 ? diffs.Max() : 0)}）");
                Check(id == 65 ? climb == valid : climb == 0, $"{n}: {(id == 65 ? "どれも登れる" : "登らない")}（{climb}/{valid}）");

                // 組み立てた実物に、まとまりの数だけ仕掛けが付く
                int sv = Enumerable.Range(1, 200).First(v => def.GetLayout(v).valid);
                var layout = def.GetLayout(sv);
                var go = def.Create(sv, null, false, "GimmickTest");
                go.transform.position = new Vector3(0, -300, 0);
                int groups = layout.groups.Count;
                switch (id)
                {
                    case 62: Check(go.GetComponentsInChildren<RotatingPlatform>().Length == groups && go.GetComponentsInChildren<PlatformMotion>().Length == groups, $"{n}: 板の数だけ回る仕掛けが付く（{groups}）"); break;
                    case 63: Check(go.GetComponentsInChildren<PCKnockback>().Length == groups && go.GetComponentsInChildren<RotatingPlatform>().Length == groups, $"{n}: バーの数だけ回って弾く仕掛けが付く（{groups}）"); break;
                    case 64: Check(go.GetComponentsInChildren<RoleVisibility>().Length == 1, $"{n}: 足場のまとまりに片方にだけ見せる仕掛けが付く"); break;
                    case 65: Check(go.GetComponentsInChildren<MovingPlatform>().Length == groups, $"{n}: 段の数だけ上下する仕掛けが付く（{groups}）"); break;
                    case 66: Check(go.GetComponentsInChildren<PCSensor>().Length == groups && go.transform.Find("Respawn") != null, $"{n}: 帯の数だけセンサーが付き、戻す位置がある（{groups}）"); break;
                }
                Object.Destroy(go);
            }
            // みえないゆか: どのパターンも、入口の床から出口の床まで走ってジャンプ 1 回では届かない長さ
            {
                var fdef = (InvisibleFloorDefinition)Game.Catalog.Get(64);
                float shortest = float.MaxValue;
                for (int v = 1; v <= 1000; v++)
                {
                    var l = fdef.GetLayout(v);
                    if (!l.valid) continue;
                    InvisibleFloorDefinition.CellsOf(l, out _, out int rows);
                    shortest = Mathf.Min(shortest, rows);
                }
                Check(shortest >= fdef.BlindReach * fdef.jumpMargin, $"みえないゆか: 入口から出口の床まで {shortest:0}m 以上（走ってジャンプで届く {fdef.BlindReach:0.0}m の {fdef.jumpMargin} 倍以上）");
            }

            Check(((PathPieceDefinition)Game.Catalog.Get(64)).requiresVR, "みえないゆかは VR の案内が要る道");

            // みえないゆか: プレビュー・ミニチュアでも PC の画面には足場を作らない
            var inv = (GeneratedPieceDefinition)Game.Catalog.Get(64);
            int iv = Enumerable.Range(1, 200).First(v => inv.GetLayout(v).valid);
            var ghost = inv.Create(iv, null, true, "InvisibleGhost");
            int tilesShown = ghost.GetComponentsInChildren<Renderer>().Count(r => r.transform.parent != null && r.transform.parent.name.StartsWith("Group"));
            Check(RoleResolver.Current != PlayerRole.PC || tilesShown == 0, $"みえないゆかの見た目だけの模型でも、PC の画面には足場を作らない（{tilesShown}）");
            Object.Destroy(ghost);
            yield return ReleaseColors();

            // ---- 見本で動きを確かめる ----
            // センサーのつうろ: 立ったまま高い帯に触れるとこの道のスタートへ戻される
            var hall = GeneratedSample("66_SensorHall_", "high");
            if (hall == null) Check(false, "センサーのつうろの見本が無い");
            else
            {
                var sensor = hall.GetComponentInChildren<PCSensor>();
                float trip = PCSensor.LastTripTime;
                yield return TeleportAndSettle(new Vector3(sensor.transform.position.x, hall.position.y + 0.55f, sensor.transform.position.z), hall.eulerAngles.y);
                yield return new WaitForSeconds(0.2f);
                Check(PCSensor.LastTripTime != trip && hall.InverseTransformPoint(PC.transform.position).z < 1.2f, "生成のセンサーのつうろも、高い帯に触れると入口へ戻される");
                trip = PCSensor.LastTripTime;
                PC.debugForceCrouch = true;
                yield return new WaitForSeconds(0.2f);
                PC.Teleport(new Vector3(sensor.transform.position.x, hall.position.y + 0.55f, sensor.transform.position.z), Quaternion.Euler(0, hall.eulerAngles.y, 0));
                yield return new WaitForSeconds(0.3f);
                PC.debugForceCrouch = false;
                Check(PCSensor.LastTripTime == trip, "しゃがめば生成のセンサーの高い帯をくぐれる");
                yield return BackToSpawn();
            }

            // まわるバー: 低いバーの通り道に立っていると、回ってきたバーに弾かれる
            var bars = GeneratedSample("63_SpinBars_", "low");
            if (bars == null) Check(false, "まわるバーの見本が無い");
            else
            {
                var kb = bars.GetComponentInChildren<PCKnockback>();
                var rot = kb.GetComponent<RotatingPlatform>();
                float before = kb.LastHitTime;
                var pole = kb.transform.position;
                yield return TeleportAndSettle(new Vector3(pole.x, bars.position.y + 0.55f, pole.z) + bars.right * 0.9f, bars.eulerAngles.y);
                float wait = 360f / Mathf.Abs(rot.degreesPerSecond) + 0.5f;
                for (float t = 0; t < wait && kb.LastHitTime == before; t += Time.deltaTime) yield return null;
                Check(kb.LastHitTime != before, $"生成のまわるバーに当たると弾かれる（{rot.degreesPerSecond:0} 度/秒）");
                yield return BackToSpawn();
            }

            // うごくかいだん: 段が大きく上下する
            var stairs = GeneratedSample("65_BobbingStairs_");
            if (stairs == null) Check(false, "うごくかいだんの見本が無い");
            else
            {
                var step = stairs.GetComponentInChildren<MovingPlatform>();
                float lo = float.MaxValue, hi = float.MinValue;
                for (float t = 0; t < step.period; t += Time.deltaTime)
                {
                    lo = Mathf.Min(lo, step.transform.position.y);
                    hi = Mathf.Max(hi, step.transform.position.y);
                    yield return null;
                }
                Check(hi - lo > step.travel.y * 0.9f, $"生成のうごくかいだんは {step.travel.y:0.0}m 上下する（{hi - lo:0.0}m）");
            }

            // みえないゆか: PC には見えないが、足場に立てる
            var floor = GeneratedSample("64_InvisibleFloor_");
            if (floor == null) Check(false, "みえないゆかの見本が無い");
            else
            {
                var vis = floor.GetComponentInChildren<RoleVisibility>();
                Check(!vis.IsVisible, "生成のみえないゆかの足場は PC には見えない");
                var tile = vis.GetComponentsInChildren<Collider>()[2];
                yield return TeleportAndSettle(tile.bounds.center + Vector3.up * 0.6f, floor.eulerAngles.y);
                yield return new WaitForSeconds(0.5f);
                Check(PC.IsGrounded && PC.transform.position.y > tile.bounds.max.y - 0.1f, "見えない足場の上に立てる");
                yield return BackToSpawn();
            }

            // みえないゆか: 足場の無い列で、入口の床の端から走ってジャンプしても出口の床に届かない（実際に跳んで測る）
            if (floor != null)
            {
                var fdef = (InvisibleFloorDefinition)Game.Catalog.Get(64);
                var fl = fdef.GetLayout(floor.GetComponent<PieceVariant>().variant);
                var cells = InvisibleFloorDefinition.CellsOf(fl, out int cols, out int rows);
                // 足場が一番少ない列を選ぶ（途中で足場に着地しないように）
                int lane = Enumerable.Range(0, cols).OrderBy(c => cells.Count(x => x.c == c)).First();
                float x = lane - (cols - 1) * 0.5f;
                yield return TeleportAndSettle(floor.TransformPoint(new Vector3(x, 0.55f, 0.1f)), floor.eulerAngles.y);
                PC.debugForceRun = true;
                PC.SetMoveInput(new Vector2(0, 1));
                bool jumped = false;
                float takeoff = 0f, farthest = 0f;
                for (float t = 0; t < 3f; t += Time.deltaTime)
                {
                    var local = floor.InverseTransformPoint(PC.transform.position);
                    if (!jumped && local.z > 0.9f) { PC.Jump(); jumped = true; takeoff = local.z; }
                    // 跳んだ高さ（入口の床の上面）まで戻ってくるまでの距離
                    if (jumped && local.y >= 0.5f) farthest = Mathf.Max(farthest, local.z);
                    if (jumped && local.y < 0.3f) break;
                    yield return null;
                }
                PC.SetMoveInput(Vector2.zero);
                PC.debugForceRun = false;
                Check(jumped && farthest < 1f + rows, $"走ってジャンプしても、みえないゆかの出口の床（{rows}m 先）には届かない（{farthest - takeoff:0.0}m）");
                yield return BackToSpawn();
            }

            // まわるあしば: 板に乗ると一緒に回って運ばれる
            var plank = GeneratedSample("62_RotatingPlank_", "single");
            if (plank == null) Check(false, "まわるあしばの見本が無い");
            else
            {
                var rp = plank.GetComponentInChildren<RotatingPlatform>();
                var board = rp.GetComponentInChildren<Collider>();
                var start = rp.transform.position + rp.transform.forward * 1f + Vector3.up * 0.55f;
                yield return TeleportAndSettle(start, plank.eulerAngles.y);
                var p0 = PC.transform.position;
                yield return new WaitForSeconds(1f);
                var p1 = PC.transform.position;
                Check(Vector3.Distance(new Vector3(p0.x, 0, p0.z), new Vector3(p1.x, 0, p1.z)) > 0.2f && p1.y > board.bounds.max.y - 0.2f,
                    $"生成のまわるあしばに乗ると、落ちずに一緒に回る（{rp.degreesPerSecond:0} 度/秒）");
                yield return BackToSpawn();
            }
        }
    }
}
