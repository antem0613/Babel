using System.Collections;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>ジャンプなどでギミックを飛ばせないようにした道のシナリオ。T06 で実行する。</summary>
    public partial class ScenarioRunner
    {
        static Bounds ChildBounds(GameObject prefab, string name)
        {
            var t = prefab.GetComponentsInChildren<Transform>(true).First(x => x.name == name);
            return new Bounds(t.localPosition, Vector3.Scale(t.GetComponent<BoxCollider>().size, t.localScale));
        }

        IEnumerator SkipGuards()
        {
            const float minGap = 6.5f;
            // 入口と出口の床の間が 6.5m 以上（走ってジャンプ 5.2m では届かない）
            foreach (int id in new[] { 8, 11, 13, 16, 33, 36, 47 })
            {
                var def = Game.Catalog.Get<PathPieceDefinition>(id);
                float gap = ChildBounds(def.prefab, "End").min.z - ChildBounds(def.prefab, "Start").max.z;
                Check(gap >= minGap - 0.01f, $"{def.displayName}: 入口と出口の床の間が {gap:0.0}m（{minGap}m 以上）");
            }
            var green = Game.Catalog.Get<PathPieceDefinition>(15);
            float rise = ChildBounds(green.prefab, "End").max.y - ChildBounds(green.prefab, "Start").max.y;
            Check(rise >= 1.9f, $"いろのだん: 出口は入口より {rise:0.0}m 高い（ジャンプ 1.6m では届かない）");
            var tunnel = Game.Catalog.Get<PathPieceDefinition>(38);
            float roof = ChildBounds(tunnel.prefab, "Ceiling").max.y - ChildBounds(tunnel.prefab, "Slab").max.y;
            Check(roof >= 1.9f, $"ひくいトンネル: 屋根の上面は床から {roof:0.0}m（ジャンプで乗れない）");
            float run = Game.Catalog.Get<RotatingPlankDefinition>(62).abilities.runSpeed;
            var belt = Game.Catalog.Get<PathPieceDefinition>(33).prefab.GetComponentInChildren<PCSurface>();
            var beltTuning = Game.Catalog.Get<PathPieceDefinition>(33).prefab.GetComponent<VariantTuning>();
            Check(-belt.beltSpeed > run && Enumerable.Range(1, 200).All(v => -beltTuning.Values(v)[0] > run),
                $"ベルトコンベア: どのパターンもベルトは走る速さ（{run}m/s）より速い（VR が向きを変えないと進めない）");

            // まわるあしば（生成）: 入口と出口の床の間が 6.5m 以上
            var plank = Game.Catalog.Get<RotatingPlankDefinition>(62);
            float shortest = float.MaxValue;
            for (int v = 1; v <= 500; v++)
            {
                var l = plank.GetLayout(v);
                if (!l.valid) continue;
                var pads = l.parts.Where(p => p.group == 0 && p.role == PartRole.Floor).ToList();
                shortest = Mathf.Min(shortest, (pads[^1].position.z - pads[^1].size.z * 0.5f) - (pads[0].position.z + pads[0].size.z * 0.5f));
            }
            Check(shortest >= minGap - 0.01f, $"まわるあしば: どのパターンも入口と出口の床の間が {shortest:0.0}m 以上");

            // くらやみのみち: 床の道筋がパターンで変わり、どれも渡れる（すきまは 1 段だけ、横へは隣の列へ）
            var dark = Game.Catalog.Get<PathPieceDefinition>(55).prefab.GetComponent<DarkCorridor>();
            var shapes = new System.Collections.Generic.HashSet<string>();
            bool allOk = true;
            for (int seed = 1; seed <= 300; seed++)
            {
                var open = dark.Layout(seed);
                int rows = open.GetLength(0), cols = open.GetLength(1);
                var key = new System.Text.StringBuilder();
                int emptyRun = 0;
                for (int r = 0; r < rows; r++)
                {
                    bool any = false;
                    for (int c = 0; c < cols; c++) { key.Append(open[r, c] ? '1' : '0'); any |= open[r, c]; }
                    emptyRun = any ? 0 : emptyRun + 1;
                    if (emptyRun > 1 || (!any && (r == 0 || r == rows - 1))) allOk = false;
                    // 床のある段は、前の床のある段と同じ列でつながる
                    if (any && r > 0)
                    {
                        int prev = open.GetLength(0) > 0 && Enumerable.Range(0, cols).Any(c => open[r - 1, c]) ? r - 1 : r - 2;
                        if (!Enumerable.Range(0, cols).Any(c => open[r, c] && open[prev, c])) allOk = false;
                    }
                }
                shapes.Add(key.ToString());
            }
            Check(allOk && shapes.Count >= 50, $"くらやみのみち: 床の道筋がパターンで変わり（{shapes.Count} 通り）、どれもつながっている");

            // センサー（協力版・生成）: 帯が出口側から入口側へ迫ってくる
            var hallSensors = FindPiece("SensorHall")?.GetComponentsInChildren<LaserSweep>();
            var genHall = GeneratedSample("66_SensorHall_");
            var genSweeps = genHall != null ? genHall.GetComponentsInChildren<LaserSweep>() : null;
            if (hallSensors == null || hallSensors.Length == 0 || genSweeps == null || genSweeps.Length == 0) { Check(false, "センサーのつうろの見本が無い"); yield break; }
            var probes = new[] { hallSensors[0], genSweeps[0] };
            var z0 = probes.Select(p => p.transform.localPosition.z).ToArray();
            var pr0 = probes.Select(p => p.Progress).ToArray();
            yield return new WaitForSeconds(0.3f);
            bool approaching = probes.Select((p, i) => p.Progress < pr0[i] || p.transform.localPosition.z < z0[i] - 0.1f).All(x => x);
            Check(approaching && probes.All(p => p.travel.z < 0f), "センサーの帯は出口側から入口側へ迫ってきて、繰り返し出てくる");

            // うそのみち: 低い天井の下では、走って跳んでも段を飛ばせない（実際に跳んで測る）
            var fake = FindPiece("FakePath");
            if (fake == null) { Check(false, "うそのみちが無い"); yield break; }
            yield return TeleportAndSettle(fake.TransformPoint(new Vector3(-0.6f, 0.55f, -4.5f)), fake.eulerAngles.y);
            PC.debugForceRun = true;
            PC.SetMoveInput(new Vector2(0, 1));
            float takeoff = 0f, land = 0f;
            bool jumped = false;
            for (float t = 0; t < 3f; t += Time.deltaTime)
            {
                var local = fake.InverseTransformPoint(PC.transform.position);
                if (!jumped && local.z > -3.8f) { PC.Jump(); jumped = true; takeoff = local.z; }
                if (jumped && local.y <= 0.52f) { land = local.z; break; }
                yield return null;
            }
            PC.SetMoveInput(Vector2.zero);
            PC.debugForceRun = false;
            Check(jumped && land - takeoff < 1.8f, $"うそのみち: 低い天井で、走って跳んでも {land - takeoff:0.0}m しか進めない（段を飛ばすには 1.8m 要る）");
            yield return BackToSpawn();
        }
    }
}
