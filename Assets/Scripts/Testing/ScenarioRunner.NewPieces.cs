using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>追加した道（ID 18〜37）と追加オブジェクト（50〜53）のシナリオ。T06 で実行する。</summary>
    public partial class ScenarioRunner
    {
        static readonly int[] k_NewPieceIds = Enumerable.Range(18, 40).Where(id => id != 24 && id != 37 && (id < 50 || id > 53)).ToArray(); // 18〜49, 54〜57（24・37・50〜53 は追加オブジェクト）
        static readonly int[] k_AttachmentIds = { 24, 37, 50, 51, 52, 53 };
        static readonly HashSet<int> k_ExpectClimbable = new() { 3, 5, 9, 12, 15, 21, 22, 26, 29, 31, 32, 34, 35, 43, 65 };

        /// <summary>T06 の展示場に置いた道（名前で探す）。</summary>
        static Transform FindPiece(string name)
        {
            var course = GameObject.Find("Course");
            if (course == null) return null;
            foreach (Transform t in course.transform)
                if (t.name == name) return t;
            return null;
        }

        static ColorSignalHub Hub => ColorSignalHub.Instance;

        /// <summary>置いた道の色の入れ替え（ColorShuffle）を当てはめた色。original はビルダーで決めた元の色。</summary>
        static ColorId C(Transform piece, ColorId original)
        {
            var shuffle = piece != null ? piece.GetComponent<ColorShuffle>() : null;
            return shuffle != null ? shuffle.Mapping[(int)original] : original;
        }

        IEnumerator ReleaseColors()
        {
            foreach (ColorId c in System.Enum.GetValues(typeof(ColorId))) Hub.DebugSetHeld(c, false);
            yield return new WaitForSeconds(0.25f);
        }

        IEnumerator PressColor(ColorId color)
        {
            Hub.DebugSetHeld(color, true);
            yield return new WaitForSeconds(0.2f);
            Hub.DebugSetHeld(color, false);
            yield return new WaitForSeconds(0.2f);
        }

        IEnumerator BackToSpawn()
        {
            PC.SetMoveInput(Vector2.zero);
            yield return TeleportAndSettle(Game.Track.SpawnPose.position);
        }

        // ---------------- データ ----------------

        IEnumerator PiecesData()
        {
            var catalog = Game.Catalog;
            var missing = k_NewPieceIds.Concat(k_AttachmentIds).Where(id => catalog.Get<PathPieceDefinition>(id) == null || catalog.Get<PathPieceDefinition>(id).prefab == null).ToList();
            Check(missing.Count == 0, $"新しい道 {k_NewPieceIds.Length} 種と追加オブジェクト {k_AttachmentIds.Length} 種がカタログにある（足りない: {string.Join(",", missing)}）");

            var wrongClimb = new List<string>();
            foreach (var item in catalog.items)
                if (item is PathPieceDefinition p && !(p is AttachmentDefinition) && p.climbable != k_ExpectClimbable.Contains(p.id))
                    wrongClimb.Add($"{p.id}{p.displayName}");
            Check(wrongClimb.Count == 0, $"「登れる」の設定が想定どおり（違う: {string.Join(",", wrongClimb)}）");

            Check(k_AttachmentIds.All(id => catalog.Get(id) is AttachmentDefinition a && a.anchors.Length > 0), "追加オブジェクトは支え点を持つ");

            // 色付きで半透明の見た目（色ボタンで出る床の「まだ出ていない」姿など）は PC にだけ見せる
            int ghosts = 0;
            var notPCOnly = new List<string>();
            foreach (var item in catalog.items)
            {
                if (item is not PathPieceDefinition p || p.prefab == null) continue;
                foreach (var r in p.prefab.GetComponentsInChildren<Renderer>(true))
                {
                    var m = r.sharedMaterial;
                    if (m == null || !m.name.StartsWith("Color_") || !(m.name.EndsWith("_Ghost") || m.name.EndsWith("_Locked"))) continue;
                    ghosts++;
                    var rv = r.GetComponent<RoleVisibility>();
                    if (rv == null || rv.visibleTo != PlayerRole.PC) notPCOnly.Add($"{p.displayName}/{r.name}");
                }
            }
            Check(ghosts > 0 && notPCOnly.Count == 0, $"色付きで半透明の見た目 {ghosts} 個はすべて PC にだけ見える（違う: {string.Join(", ", notPCOnly)}）");

            // 見た目が配置判定の外形（水平方向）からはみ出していない
            var outside = new List<string>();
            foreach (var id in k_NewPieceIds.Concat(k_AttachmentIds))
            {
                var def = catalog.Get<PathPieceDefinition>(id);
                if (def == null || def.prefab == null) continue;
                var copy = PieceVisualFactory.CreateStripped(def.prefab, null, "BoundsCheck");
                copy.transform.SetPositionAndRotation(new Vector3(0, -200, 0), Quaternion.identity);
                var rb = PieceVisualFactory.RendererBounds(copy);
                Object.Destroy(copy);
                var lb = def.LocalBounds;
                lb.center += new Vector3(0, -200, 0);
                const float m = 0.25f;
                if (rb.min.x < lb.min.x - m || rb.max.x > lb.max.x + m || rb.min.z < lb.min.z - m || rb.max.z > lb.max.z + m || rb.min.y < lb.min.y - 0.05f)
                    outside.Add($"{def.displayName}({rb.min - lb.min:0.0}/{rb.max - lb.max:0.0})");
            }
            Check(outside.Count == 0, $"見た目が配置の外形に収まる（はみ出し: {string.Join(", ", outside)}）");

            var pool = catalog.BuildPathPool(1000f, Game.Rules);
            int climbTypes = pool.Count(p => p.def.climbable);
            Debug.Log($"[Scenario] info: 道 {pool.Count} 種のうち登れる道 {climbTypes} 種 / 追加オブジェクト {catalog.BuildAttachmentPool(1000f, Game.Rules).Count} 種");
            Check(Enumerable.Range(1, 5).All(d => pool.Any(p => p.def.difficulty == d && p.def.climbable)), "どの難易度にも登れる道がある");
            yield break;
        }

        IEnumerator DrawWeights()
        {
            var catalog = Game.Catalog;
            var rules = new GameRules();
            int refills = 3000, path = 0, climb = 0, withAttachment = 0, attachments = 0;
            for (int i = 0; i < refills; i++)
            {
                bool had = false;
                foreach (var item in catalog.PickRefill(4242, i, 1000f, 5, rules))
                {
                    var def = catalog.Get(item.itemId);
                    if (def is AttachmentDefinition) { had = true; attachments++; }
                    else if (def is PathPieceDefinition p) { path++; if (p.IsClimbable(item.variant)) climb++; }
                }
                if (had) withAttachment++;
            }
            float share = climb / (float)path;
            float attachRate = withAttachment / (float)refills;
            Check(Mathf.Abs(share - rules.climbableShare) < 0.03f, $"登れる道の割合が設定（{rules.climbableShare:0%}）どおり（{share:0.0%}）");
            Check(Mathf.Abs(attachRate - rules.attachmentChancePerRefill) < 0.04f && attachments == withAttachment,
                $"追加オブジェクトは補充 1 回に最大 1 個、確率 {rules.attachmentChancePerRefill:0%}（{attachRate:0.0%}）");

            // 高さ 0 では難易度 1 しか出ない
            bool onlyEasy = true;
            for (int i = 0; i < 300; i++)
                foreach (var item in catalog.PickRefill(7, i, 0f, 5, rules))
                    if (catalog.Get(item.itemId) is PathPieceDefinition p && p.DifficultyOf(item.variant) > 1) onlyEasy = false;
            Check(onlyEasy, "高さ 0 では難易度 1 の道と追加オブジェクトだけが出る");

            // 生成の道に置き換えた手作りの道は出ない
            int[] retired = { 1, 2, 3, 5, 6, 18, 19, 20, 27, 28, 29, 39, 54 };
            var drawn = Enumerable.Range(0, 1000).SelectMany(i => catalog.PickRefill(99, i, 1000f, 5, rules))
                .Concat(Enumerable.Range(0, 300).SelectMany(i => catalog.PickRefill(5, i, 0f, 5, rules))).Select(it => it.itemId).ToList();
            Check(!drawn.Any(retired.Contains) && retired.All(id => catalog.Get<PathPieceDefinition>(id).weight == 0f && catalog.Get<PathPieceDefinition>(id).displayName.EndsWith("（旧）")),
                "置き換えた古い道（まっすぐ・曲がり角・階段・坂・くずれるゆか・まわるあしば など）は抽選に出ない");
            Check(drawn.Contains(60) && Enumerable.Range(0, 300).SelectMany(i => catalog.PickRefill(5, i, 0f, 5, rules)).Any(it => catalog.Get(it.itemId) is PathPieceDefinition p0 && p0.IsClimbable(it.variant)),
                "高さ 0 でも、みちで登れる道が出る");
            yield break;
        }

        IEnumerator AttachRules()
        {
            var a = FindPiece("AttachTestA");
            var b = FindPiece("AttachTestB");
            var rope = Game.Catalog.Get<AttachmentDefinition>(50);
            var trampoline = Game.Catalog.Get<AttachmentDefinition>(52);
            var straight = Game.Catalog.Get<PathPieceDefinition>(1);
            if (a == null || b == null || rope == null || trampoline == null) { Check(false, "判定用の道か追加オブジェクトが無い（T06 で実行）"); yield break; }
            yield return BackToSpawn();
            var mid = (a.position + b.position) * 0.5f + Vector3.up * 0.5f;
            var r0 = Quaternion.identity;
            Check(PlacementRules.Validate(trampoline, mid + Vector3.up * 6f, r0) == PlacementResult.NoSupport, "宙に浮いた追加オブジェクトは置けない（NoSupport）");
            var aEnd = a.position + new Vector3(0, 0.5f, 1.4f);
            Check(PlacementRules.Validate(rope, aEnd, r0) == PlacementResult.Ok, $"道の端に立てたロープは置ける（{PlacementRules.Validate(rope, aEnd, r0)}）");
            Check(PlacementRules.Validate(rope, aEnd + Vector3.forward * 3f, r0) == PlacementResult.NoSupport, "ロープの柱が道から外れると置けない");
            Check(PlacementRules.Validate(trampoline, a.position + Vector3.up * 0.5f, r0) == PlacementResult.Ok, "道の上のトランポリンは置ける");
            var ladderDef = Game.Catalog.Get(24);
            Check(ladderDef is AttachmentDefinition, "はしごは置いた道の上に付ける追加オブジェクト");
            if (ladderDef is AttachmentDefinition ladderAtt)
            {
                Check(PlacementRules.Validate(ladderAtt, a.position + Vector3.up * 0.5f, r0) == PlacementResult.Ok,
                    $"道の上のはしごは置ける（{PlacementRules.Validate(ladderAtt, a.position + Vector3.up * 0.5f, r0)}）");
                Check(PlacementRules.Validate(ladderAtt, mid + Vector3.up * 6f, r0) == PlacementResult.NoSupport, "宙に浮いたはしごは置けない");
            }
            if (Game.Catalog.Get(37) is AttachmentDefinition cannonAtt)
            {
                Check(PlacementRules.Validate(cannonAtt, a.position + Vector3.up * 0.5f, r0) == PlacementResult.Ok,
                    $"道の上の大砲は置ける（{PlacementRules.Validate(cannonAtt, a.position + Vector3.up * 0.5f, r0)}）");
                Check(PlacementRules.Validate(cannonAtt, mid + Vector3.up * 6f, r0) == PlacementResult.NoSupport, "宙に浮いた大砲は置けない");
            }
            else Check(false, "大砲は置いた道の上に付ける追加オブジェクト");
            Check(Game.Catalog.Get(52).name.Contains("Trampoline") && Game.Catalog.Get(52) is PathPieceDefinition t && t.displayName == "トランポリン", "バネはトランポリンという名前になった");
            Check(PlacementRules.Validate(straight, mid + Vector3.up * 6f, r0) == PlacementResult.Ok, "ふつうの道は今まで通り宙にも置ける");
            Check(PlacementResult.NoSupport.ToJapanese() != PlacementResult.NoSupport.ToString(), "置けない理由が日本語で出る");
        }

        IEnumerator PCRun()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            var spawn = Game.Track.SpawnPose.position;
            yield return TeleportAndSettle(spawn, 0f);
            var p0 = PC.transform.position;
            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(1f);
            float walked = Vector3.Distance(p0, PC.transform.position);
            yield return TeleportAndSettle(spawn, 0f);
            p0 = PC.transform.position;
            PC.debugForceRun = true;
            yield return new WaitForSeconds(1f);
            float ran = Vector3.Distance(p0, PC.transform.position);
            PC.debugForceRun = false;
            PC.SetMoveInput(Vector2.zero);
            Check(walked > 2.5f && walked < 3.5f, $"ふつうは歩く（1 秒で {walked:0.0}m）");
            Check(ran > walked * 1.5f, $"Shift を押している間は走る（1 秒で {ran:0.0}m）");
            yield return BackToSpawn();
        }

        // ---------------- アスレチック ----------------

        /// <summary>pos に立たせて seconds 秒の間の最高点（足元）を返す。</summary>
        IEnumerator MeasurePeak(Vector3 pos, float seconds, System.Action<float> result)
        {
            PC.Teleport(pos, Quaternion.identity);
            float peak = pos.y;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                peak = Mathf.Max(peak, PC.transform.position.y);
                yield return null;
            }
            result(peak);
        }

        IEnumerator PadBounce()
        {
            var pad = FindPiece("JumpPad");
            var colorPad = FindPiece("ColorJumpPad");
            var spring = FindPiece("Trampoline");
            if (pad == null || colorPad == null || spring == null) { Check(false, "ジャンプ台・トランポリンが無い（T06 で実行）"); yield break; }
            yield return ReleaseColors();
            float peak = 0;

            yield return MeasurePeak(pad.position + Vector3.up * 0.55f, 2f, p => peak = p);
            Check(peak - pad.position.y - 0.5f > 4f, $"ジャンプ台で 4m 以上跳ぶ（{peak - pad.position.y - 0.5f:0.0}m）");
            yield return BackToSpawn();

            yield return MeasurePeak(colorPad.position + Vector3.up * 0.55f, 1.2f, p => peak = p);
            Check(peak - colorPad.position.y - 0.5f < 1f, $"赤を押していないと色のジャンプ台は跳ねない（{peak - colorPad.position.y - 0.5f:0.0}m）");
            Hub.DebugSetHeld(C(colorPad, ColorId.Red), true);
            yield return new WaitForSeconds(0.25f);
            PC.Teleport(colorPad.position + Vector3.up * 1.5f, Quaternion.identity); // 一度離れて乗り直す
            yield return MeasurePeak(colorPad.position + Vector3.up * 1.0f, 2.2f, p => peak = p);
            Check(peak - colorPad.position.y - 0.5f > 4.5f, $"赤を押している間は 4.5m 以上跳ぶ（{peak - colorPad.position.y - 0.5f:0.0}m）");
            yield return ReleaseColors();
            yield return BackToSpawn();

            // トランポリン: 落ちてきた高さの 1.3 倍まで跳ね返る
            float mat = spring.position.y + 0.35f;
            foreach (var drop in new[] { 2f, 4f })
            {
                float rebound = 0;
                yield return MeasureRebound(spring.position + Vector3.up * (0.35f + drop), 3f, r => rebound = r);
                float expected = drop * 1.3f;
                Check(Mathf.Abs(rebound - mat - expected) < expected * 0.15f + 0.2f,
                    $"トランポリンに {drop:0}m 上から落ちると {expected:0.0}m 跳ね返る（{rebound - mat:0.0}m）");
                yield return BackToSpawn();
            }
        }

        /// <summary>pos から落として、一番低い所に着いたあとに跳ね上がった最高点（足元）を返す。</summary>
        IEnumerator MeasureRebound(Vector3 pos, float seconds, System.Action<float> result)
        {
            PC.Teleport(pos, Quaternion.identity);
            float low = pos.y, peak = float.MinValue;
            bool rising = false;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float y = PC.transform.position.y;
                if (!rising)
                {
                    if (y < low) low = y;
                    else if (y > low + 0.3f) rising = true;
                }
                if (rising)
                {
                    if (y < peak - 0.2f) break; // 頂点を過ぎた
                    peak = Mathf.Max(peak, y);
                }
                yield return null;
            }
            result(peak);
        }

        IEnumerator ConveyorWind()
        {
            var conveyor = FindPiece("Conveyor");
            var wind = FindPiece("WindPath");
            if (conveyor == null || wind == null) { Check(false, "ベルトコンベア・かぜのみちが無い（T06 で実行）"); yield break; }
            yield return ReleaseColors();
            var reverse = conveyor.GetComponentsInChildren<ColorReceiver>().First();
            if (reverse.IsOn) yield return PressColor(C(conveyor, ColorId.Yellow));

            // ベルトは速い（走るより速い）ので、流れる先の反対側の端から 0.5 秒だけ測る
            var beltFar = conveyor.TransformPoint(new Vector3(0, 0.45f, 2.8f));
            var beltNear = conveyor.TransformPoint(new Vector3(0, 0.45f, -2.8f));
            PC.Teleport(beltFar, Quaternion.identity);
            yield return WaitGrounded(1f);
            float z0 = PC.transform.position.z;
            yield return new WaitForSeconds(0.5f);
            float dz = PC.transform.position.z - z0;
            Check(dz < -1.2f, $"ベルトコンベアで手前へ流される（{dz:0.0}m）");

            yield return PressColor(C(conveyor, ColorId.Yellow));
            Check(reverse.IsOn, "黄色で流れの向きが切り替わる");
            PC.Teleport(beltNear, Quaternion.identity);
            yield return WaitGrounded(1f);
            z0 = PC.transform.position.z;
            yield return new WaitForSeconds(0.5f);
            dz = PC.transform.position.z - z0;
            Check(dz > 1.2f, $"切り替えると奥へ流れる（{dz:0.0}m）");
            yield return PressColor(C(conveyor, ColorId.Yellow));

            // 風よけの板がない所では押し流される
            var shield = wind.Find("Shield");
            float startZ = shield.localPosition.z;
            var spot = wind.TransformPoint(new Vector3(0, 0.55f, 1.5f));
            PC.Teleport(spot, Quaternion.identity);
            yield return new WaitForSeconds(0.8f);
            float dx = PC.transform.position.x - spot.x;
            Check(dx < -0.9f, $"風よけのない所では横へ押し流される（{dx:0.0}m）");

            // 青を押している間だけ板が奥へ動く。離すと少しずつ始点へ戻る
            yield return new WaitForSeconds(0.5f);
            Check(Mathf.Abs(shield.localPosition.z - startZ) < 0.01f, "押していない間は板は始点にある");
            Hub.DebugSetHeld(C(wind, ColorId.Blue), true);
            float target = 1.5f;
            // 板の陰に PC を置いておき、板が来るまで押し続ける
            for (float t = 0; t < 4f && shield.localPosition.z < target; t += Time.deltaTime) yield return null;
            var shade = wind.TransformPoint(new Vector3(0, 0.55f, shield.localPosition.z));
            PC.Teleport(shade, Quaternion.identity);
            yield return new WaitForSeconds(0.4f);
            dx = PC.transform.position.x - shade.x;
            Check(shield.localPosition.z > target - 0.6f, $"青を押している間に板が奥へ動く（{shield.localPosition.z - startZ:0.0}m 動いた）");
            Hub.DebugSetHeld(C(wind, ColorId.Blue), false);
            Check(Mathf.Abs(dx) < 0.1f, $"板の陰では風が当たらない（{dx:0.00}m）");

            yield return new WaitForSeconds(0.3f);
            float before = shield.localPosition.z;
            yield return new WaitForSeconds(0.5f);
            float back = before - shield.localPosition.z;
            Check(back > 0.3f && back < 0.8f, $"離すと少しずつ始点へ戻る（0.5 秒で {back:0.0}m）");
            yield return new WaitForSeconds(5f);
            Check(Mathf.Abs(shield.localPosition.z - startZ) < 0.05f, "そのまま待つと始点まで戻る");
            yield return ReleaseColors();
            yield return BackToSpawn();
        }

        IEnumerator Crumble()
        {
            var floor = FindPiece("CrumbleFloor");
            var stairs = FindPiece("CrumbleStairs");
            if (floor == null || stairs == null) { Check(false, "くずれるゆか・かいだんが無い（T06 で実行）"); yield break; }
            var tile = floor.Find("Tile1");
            var block = tile.GetComponent<CrumblingBlock>();
            var col = tile.GetComponent<Collider>();

            PC.Teleport(tile.position + Vector3.up * 0.3f, Quaternion.identity);
            yield return new WaitForSeconds(0.25f);
            Check(block.IsCrumbling && !block.IsGone, "乗るとくずれ始める（すぐには消えない）");
            yield return new WaitForSeconds(0.6f);
            Check(block.IsGone && !col.enabled, $"{block.delay:0.0} 秒で消える");
            yield return new WaitForSeconds(0.4f);
            Check(PC.transform.position.y < tile.position.y, $"消えると下に落ちる（足元 {PC.transform.position.y:0.0}）");
            yield return BackToSpawn();
            yield return new WaitForSeconds(5f);
            Check(block.IsGone && !col.enabled, "時間がたっても、崩れた床は戻らない");
            PC.GetComponent<PCRespawner>().Respawn();
            yield return new WaitForSeconds(0.3f);
            Check(!block.IsGone && col.enabled, "PC がリスポーンすると、崩れた床が元に戻る");

            var step = stairs.Find("Step0").GetComponent<CrumblingBlock>();
            PC.Teleport(step.transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return new WaitForSeconds(1.0f);
            Check(step.IsGone, "くずれるかいだんは 1 秒もたずに消える");
            yield return BackToSpawn();
        }

        IEnumerator LadderCable()
        {
            var ladder = FindPiece("Ladder");
            var rope = FindPiece("Rope");
            var zip = FindPiece("Zipline");
            if (ladder == null || rope == null || zip == null) { Check(false, "はしご・ロープ・ジップラインが無い（T06 で実行）"); yield break; }

            // はしご: 壁は無く、前後どちらからでも前へ進む入力を続けると先端まで登り、はしごの上に立てる
            var ladderPiece = ladder.GetComponent<PCLadder>();
            Check(ladder.GetComponentsInChildren<Collider>().All(c => c.transform == ladder),
                "はしごには壁も天板も無い（当たり判定ははしごの面だけ）");
            foreach (float side in new[] { -1f, 1f })
            {
                string name = side < 0 ? "前" : "後ろ";
                var ladderStart = ladder.TransformPoint(new Vector3(0, 0.05f, 0.95f * side));
                yield return TeleportAndSettle(ladderStart, ladder.eulerAngles.y + (side < 0 ? 0f : 180f));
                PC.SetMoveInput(new Vector2(0, 1));
                bool climbed = false;
                for (float t = 0; t < 3f; t += Time.deltaTime)
                {
                    climbed |= PC.IsClimbing;
                    if (climbed && !PC.IsClimbing && PC.transform.position.y - ladder.position.y > 3.9f) break;
                    yield return null;
                }
                PC.SetMoveInput(Vector2.zero);
                yield return WaitGrounded();
                yield return new WaitForSeconds(0.3f);
                var local = ladder.InverseTransformPoint(PC.transform.position);
                Check(climbed, $"はしごの{name}から前へ進むと登り始める");
                Check(Mathf.Abs(local.y - ladderPiece.topHeight) < 0.15f && Mathf.Abs(local.z) < 0.3f,
                    $"はしごの{name}から登り切ると、まわりに足場が無くても先端の上に立てる（高さ {local.y:0.00} / 面からのずれ {local.z:0.00}）");
            }
            // 先端から降りられる（前へ歩くと落ちる）
            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(0.8f);
            PC.SetMoveInput(Vector2.zero);
            Check(PC.transform.position.y - ladder.position.y < 3.5f, $"先端で前へ歩くと降りられる（高さ {PC.transform.position.y - ladder.position.y:0.0}m）");
            yield return BackToSpawn();

            // ロープ（振り子）: つかまって前後にこぐと振れ幅が大きくなり、前へ振れたときに離すと遠くへ飛ぶ
            var swing = rope.GetComponent<PCSwingRope>();
            var interactor = PC.GetComponent<PCInteractor>();
            // 空中で手が触れても、勝手にはつかまらない
            var hand = swing.WorldPivot - Vector3.up * (swing.length - 0.1f);
            PC.Teleport(hand - Vector3.up * 1.9f, Quaternion.LookRotation(swing.SwingDirection));
            yield return new WaitForSeconds(0.2f);
            Check(!PC.IsSwinging, "ジャンプで触れただけではロープにつかまらない");
            yield return BackToSpawn();
            // 道の端に立って「使う」とつかまる
            yield return TeleportAndSettle(rope.TransformPoint(new Vector3(0, 0, 0.5f)), rope.eulerAngles.y);
            Check(ReferenceEquals(interactor.Current, swing), $"ロープの近くでは「使う」の対象がロープになる（{interactor.Current?.Prompt}）");
            interactor.TryInteract();
            yield return new WaitForSeconds(0.1f);
            Check(PC.IsSwinging, "「使う」でロープにつかまる");
            float maxAngle = 0f;
            float last = PC.SwingAngle;
            for (float t = 0; t < 4f; t += Time.deltaTime)
            {
                // 揺れている向きにこぐ（振り子が前へ動いていれば前、後ろへなら後ろ）
                float a = PC.SwingAngle;
                PC.SetMoveInput(new Vector2(0, a >= last ? 1f : -1f));
                last = a;
                maxAngle = Mathf.Max(maxAngle, Mathf.Abs(a));
                yield return null;
            }
            // 前へ振れていく途中（前に 25° を越えたところ）で離す
            float prev = PC.SwingAngle;
            PC.SetMoveInput(new Vector2(0, 1));
            for (float t = 0; t < 6f; t += Time.deltaTime)
            {
                float a = PC.SwingAngle;
                if (a > 25f && a > prev) break;
                prev = a;
                yield return null;
            }
            PC.SetMoveInput(Vector2.zero);
            Check(maxAngle > 35f, $"こぐと大きく揺れる（最大 {maxAngle:0}°）");
            float releaseZ = PC.transform.position.z;
            PC.Jump();
            yield return null;
            Check(!PC.IsSwinging, "ジャンプで手を離す");
            yield return WaitGrounded(4f);
            float flew = PC.transform.position.z - releaseZ;
            Check(flew > 2f, $"振った勢いで前へ飛んでいく（{flew:0.0}m）");
            yield return BackToSpawn();

            // ジップライン: 加速しながら滑り、端で勢いのまま放り出される
            var zc = zip.GetComponent<PCCable>();
            var start = zc.PointAt(0.08f) - Vector3.up * 1.9f;
            PC.Teleport(start, Quaternion.identity);
            yield return new WaitForSeconds(0.2f);
            Check(!PC.IsOnCable, "ジャンプで触れただけではジップラインにつかまらない");
            yield return BackToSpawn();
            // 高い方のゲートに立って「使う」とつかまる
            yield return TeleportAndSettle(zip.position + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.ProjectOnPlane(zc.WorldEnd - zc.WorldStart, Vector3.up)).eulerAngles.y);
            Check(ReferenceEquals(interactor.Current, zc), $"ジップラインの下では「使う」の対象がジップラインになる（{interactor.Current?.Prompt}）");
            interactor.TryInteract();
            yield return new WaitForSeconds(0.2f);
            Check(PC.IsOnCable, "「使う」でジップラインにつかまる");
            float endZ = zc.WorldEnd.z;
            for (float t = 0; t < 3f && PC.IsOnCable; t += Time.deltaTime) yield return null;
            Check(!PC.IsOnCable, "端に着くと手を離す");
            float releasedAt = PC.transform.position.z;
            yield return new WaitForSeconds(0.4f);
            float carried = PC.transform.position.z - releasedAt;
            Check(carried > 2f, $"離したあとも滑った勢いで前へ飛ぶ（0.4 秒で {carried:0.0}m）");
            yield return BackToSpawn();
        }

        IEnumerator CannonScenario()
        {
            var piece = FindPiece("Cannon");
            if (piece == null || PC == null) { Check(false, "大砲が無い（T06 で実行）"); yield break; }
            var cannon = piece.GetComponent<Cannon>();
            yield return TeleportAndSettle(piece.TransformPoint(new Vector3(0, 0.05f, -2f)), 0f);
            Check(cannon.CanInteract && cannon.Prompt.Length > 0, "大砲は「使う」で入れる");
            cannon.Interact();
            yield return null;
            Check(PC.IsInCannon, "使うと大砲に入る");
            yield return new WaitForSeconds(cannon.delay * 0.5f);
            Check(PC.IsInCannon && Vector3.Distance(PC.transform.position + Vector3.up * PC.CharacterController.center.y, cannon.LoadPoint) < 0.3f, "入っている間は砲身の中で待つ");
            var muzzle = cannon.MuzzlePoint - Vector3.up * PC.CharacterController.center.y;
            for (float w = 0; w < cannon.delay && PC.IsInCannon; w += Time.deltaTime) yield return null;
            Check(!PC.IsInCannon, "少し待つと撃ち出される");
            // 飛んでいる間は横に動こうとしてもジャンプしても軌道は変わらない
            Check(PC.IsFlightLocked, "撃ち出されると、着地するまで操作できない");
            PC.SetMoveInput(new Vector2(1, 0));
            float peak = muzzle.y;
            float t = 0;
            bool jumped = false;
            while (t < 0.3f || !PC.IsGrounded)
            {
                peak = Mathf.Max(peak, PC.transform.position.y);
                if (!jumped && t > 0.2f) { PC.Jump(); jumped = true; }
                t += Time.deltaTime;
                if (t > 6f) break;
                yield return null;
            }
            PC.SetMoveInput(Vector2.zero);
            var sideways = Vector3.Dot(PC.transform.position - muzzle, piece.right);
            Check(Mathf.Abs(sideways) < 0.2f, $"飛んでいる間の横移動の入力は効かない（横に {sideways:0.00}m）");
            yield return null;
            yield return null;
            Check(!PC.IsFlightLocked, "着地すると操作できるようになる");
            var landed = PC.transform.position;
            float horizontal = Vector3.Distance(new Vector3(muzzle.x, 0, muzzle.z), new Vector3(landed.x, 0, landed.z));
            float expectedPeak = Mathf.Pow(cannon.launchSpeed * Mathf.Sin(cannon.angle * Mathf.Deg2Rad), 2) / (2f * 15f);
            Check(Mathf.Abs(peak - muzzle.y - expectedPeak) < 0.6f, $"放物線を描いて上がる（砲口から {peak - muzzle.y:0.0}m / 計算 {expectedPeak:0.0}m）");
            Check(horizontal > 9f, $"遠くまで飛ぶ（{horizontal:0.0}m 先に着地）");
            yield return BackToSpawn();
        }

        IEnumerator MovingPieces()
        {
            var rotating = FindPiece("Rotating");
            var bobbing = FindPiece("BobbingStairs");
            var seesawPiece = FindPiece("Seesaw");
            if (rotating == null || bobbing == null || seesawPiece == null) { Check(false, "まわるあしば・うごくかいだん・シーソーが無い（T06 で実行）"); yield break; }
            yield return ReleaseColors();

            // まわるあしば: 回り続け、上に乗った PC も一緒に回る
            var rotor = rotating.Find("Rotor");
            var spin = rotating.GetComponent<RotatingPlatform>();
            Check(spin != null && spin.rotor == rotor, "回る速さは道のルートの RotatingPlatform で変えられる");
            PC.Teleport(rotor.TransformPoint(new Vector3(0, 0.55f, 1.5f)), Quaternion.identity);
            yield return new WaitForSeconds(0.3f);
            float a0 = rotor.eulerAngles.y;
            var p0 = PC.transform.position;
            yield return new WaitForSeconds(1f);
            float turned = Mathf.Abs(Mathf.DeltaAngle(a0, rotor.eulerAngles.y));
            Check(Mathf.Abs(turned - Mathf.Abs(spin.degreesPerSecond)) < 8f, $"設定どおりの速さで回る（1 秒で {turned:0}° / 設定 {spin.degreesPerSecond:0}°）");
            Check(Vector3.Distance(p0, PC.transform.position) > 0.4f && PC.transform.position.y > rotating.position.y + 0.3f,
                $"乗った PC も一緒に運ばれる（{Vector3.Distance(p0, PC.transform.position):0.0}m）");
            yield return BackToSpawn();

            // うごくかいだん: 段が上下する
            var step0 = bobbing.Find("Step0");
            var step1 = bobbing.Find("Step1");
            float lo = float.MaxValue, hi = float.MinValue, minGap = float.MaxValue, maxGap = float.MinValue;
            for (float t = 0; t < 4.2f; t += Time.deltaTime)
            {
                lo = Mathf.Min(lo, step1.position.y);
                hi = Mathf.Max(hi, step1.position.y);
                float gap = step1.position.y - step0.position.y;
                minGap = Mathf.Min(minGap, gap);
                maxGap = Mathf.Max(maxGap, gap);
                yield return null;
            }
            Check(hi - lo > 2.2f, $"うごくかいだんの段が大きく上下する（{hi - lo:0.0}m）");
            Check(maxGap > 2.5f && minGap < 0.5f, $"隣の段との高さの差が大きく変わる（{minGap:0.0}〜{maxGap:0.0}m）。いつでもジャンプで届くわけではない");

            // シーソー: 乗った側へ傾く。緑を押している間は止まり、そのまま高い方の端まで歩ける
            var seesaw = seesawPiece.GetComponentInChildren<Seesaw>();
            Check(seesaw.Angle < -15f, $"誰も乗っていなければ手前が下がっている（{seesaw.Angle:0}°）");
            PC.Teleport(seesaw.transform.TransformPoint(new Vector3(0, 0.3f, 2f)), Quaternion.identity);
            yield return new WaitForSeconds(1.8f);
            Check(seesaw.Angle > 15f, $"奥に乗ると奥が下がる（{seesaw.Angle:0}°）");
            yield return BackToSpawn();
            yield return new WaitForSeconds(2f);
            Check(seesaw.Angle < -15f, $"降りると元に戻る（{seesaw.Angle:0}°）");

            Hub.DebugSetHeld(C(seesawPiece, ColorId.Green), true);
            yield return new WaitForSeconds(0.25f);
            PC.Teleport(seesaw.transform.TransformPoint(new Vector3(0, 0.3f, 2.5f)), Quaternion.identity);
            yield return new WaitForSeconds(1.2f);
            float high = PC.transform.position.y - seesawPiece.position.y;
            Check(seesaw.Angle < -15f && high > 1.9f, $"緑を押している間は傾かず、奥の高い端に立てる（{seesaw.Angle:0}° / 高さ {high:0.0}m）");
            yield return ReleaseColors();
            yield return BackToSpawn();
        }

        IEnumerator ColorPieces()
        {
            var stairs = FindPiece("ColorStairs");
            var crossing = FindPiece("SwitchCrossing");
            if (stairs == null || crossing == null) { Check(false, "いろのかいだん・スイッチわたりが無い（T06 で実行）"); yield break; }
            yield return ReleaseColors();
            GameObject S(int i) => stairs.Find($"Step{i}").gameObject;

            Hub.DebugSetHeld(C(stairs, ColorId.Red), true);
            yield return new WaitForSeconds(0.25f);
            Check(S(0).activeSelf && !S(1).activeSelf && !S(2).activeSelf, "赤だけ押すと赤の段だけ出る");
            Hub.DebugSetHeld(C(stairs, ColorId.Blue), true);
            yield return new WaitForSeconds(0.25f);
            Check(!S(0).activeSelf && !S(1).activeSelf, "2 色同時に押すとどちらも消える");
            Hub.DebugSetHeld(C(stairs, ColorId.Red), false);
            yield return new WaitForSeconds(0.25f);
            Check(S(1).activeSelf && !S(0).activeSelf, "青だけにすると青の段が出る");
            yield return ReleaseColors();

            // 色の組み合わせは置いた道ごと（uid ごと）に入れ替わる。並べ替えなので関係は保たれる
            var sh = stairs.GetComponent<ColorShuffle>();
            var hostUid = stairs.GetComponent<PuzzleHost>().Uid;
            var seen = new HashSet<string>();
            bool consistent = true;
            for (int seed = 1; seed <= 12; seed++)
            {
                sh.Apply(seed);
                seen.Add(string.Join(",", sh.Mapping));
                var step0 = stairs.Find("Step0").GetComponent<Renderer>();
                var recv0 = stairs.GetComponentsInChildren<ColorReceiver>()[0];
                consistent &= recv0.color == sh.Mapping[(int)ColorId.Red] && step0.sharedMaterial == sh.solid[(int)sh.Mapping[(int)ColorId.Red]]
                    && sh.Mapping.Distinct().Count() == 4;
            }
            sh.Apply(hostUid);
            Check(seen.Count >= 6, $"置くたびに色の組み合わせが変わる（12 通りの uid で {seen.Count} 種類）");
            Check(consistent, "入れ替えても、反応する色と見た目の色はそろっている（4 色の並べ替え）");

            GameObject T(int i) => crossing.Find($"Tile{i}").gameObject;
            GameObject G(int i) => crossing.Find($"TileGhost{i}").gameObject;
            var startPad = crossing.TransformPoint(new Vector3(0, 0.55f, -3.5f));

            // 実際に歩いて渡る: スタートから赤の床へ歩き、青で 2 枚目が出る
            yield return TeleportAndSettle(startPad, crossing.eulerAngles.y);
            Hub.DebugSetHeld(C(crossing, ColorId.Red), true);
            yield return new WaitForSeconds(0.3f);
            PC.SetMoveInput(new Vector2(0, 1));
            for (float t = 0; t < 2f && crossing.InverseTransformPoint(PC.transform.position).z < -2.3f; t += Time.deltaTime) yield return null;
            PC.SetMoveInput(Vector2.zero);
            yield return new WaitForSeconds(0.6f);
            var plate0 = crossing.Find("Plate0").GetComponent<PressurePlate>();
            Check(PC.IsGrounded && plate0.IsOn, $"歩いて赤の床に乗ると、乗ったことが記録される（足元 z {crossing.InverseTransformPoint(PC.transform.position).z:0.0} / 記録 {plate0.IsOn}）");
            Hub.DebugSetHeld(C(crossing, ColorId.Blue), true);
            yield return new WaitForSeconds(0.3f);
            Check(T(1).activeSelf, "歩いて乗ったあと、青で 2 枚目が出る");
            yield return ReleaseColors();

            // スタートの床に乗ってやり直しの状態から
            PC.Teleport(startPad, Quaternion.identity);
            yield return new WaitForSeconds(0.6f);
            Check(!T(0).activeSelf && G(0).activeSelf, "最初は 1 枚目が半透明で見える（赤を押せば出る）");
            GameObject L(int i) => crossing.Find($"TileLocked{i}").gameObject;
            Check(!T(1).activeSelf && !G(1).activeSelf && L(1).activeSelf && L(2).activeSelf && L(3).activeSelf, "2 枚目から先は、まだ乗れない床としてごく薄く見える");
            Hub.DebugSetHeld(C(crossing, ColorId.Red), true);
            Hub.DebugSetHeld(C(crossing, ColorId.Blue), true);
            yield return new WaitForSeconds(0.3f);
            Check(T(0).activeSelf && !G(0).activeSelf, "赤で 1 枚目が出る");
            Check(!T(1).activeSelf, "前の床に乗るまでは青を押しても 2 枚目は出ない");

            PC.Teleport(T(0).transform.position + Vector3.up * 0.25f, Quaternion.identity);
            yield return new WaitForSeconds(0.6f);
            Check(T(1).activeSelf && !L(1).activeSelf, "1 枚目に乗ると、青で 2 枚目が出る");
            Hub.DebugSetHeld(C(crossing, ColorId.Blue), false);
            yield return new WaitForSeconds(0.3f);
            Check(!T(1).activeSelf && G(1).activeSelf, "青を離すと 2 枚目は消え、半透明で次の色を示す");
            Hub.DebugSetHeld(C(crossing, ColorId.Blue), true);
            yield return new WaitForSeconds(0.3f);
            Check(T(1).activeSelf, "もう一度青を押すと 2 枚目が出る（何度でも切り替わる）");

            // 2 枚目へ移る。赤を離して 1 枚目が消えても 2 枚目は残る
            PC.Teleport(T(1).transform.position + Vector3.up * 0.25f, Quaternion.identity);
            Hub.DebugSetHeld(C(crossing, ColorId.Red), false);
            yield return new WaitForSeconds(3.5f);
            Check(T(1).activeSelf && !T(0).activeSelf, "乗ったことは覚えているので、時間がたっても 2 枚目は消えない");
            Hub.DebugSetHeld(C(crossing, ColorId.Yellow), true);
            yield return new WaitForSeconds(0.6f);
            Check(T(2).activeSelf, "2 枚目に乗っていれば黄で 3 枚目が出る");

            // スタートに戻るとやり直し
            yield return ReleaseColors();
            PC.Teleport(startPad, Quaternion.identity);
            yield return new WaitForSeconds(0.8f);
            Hub.DebugSetHeld(C(crossing, ColorId.Blue), true);
            yield return new WaitForSeconds(0.3f);
            Check(!T(1).activeSelf && !G(1).activeSelf && L(1).activeSelf, "スタートの床に戻るとやり直しになる");
            yield return ReleaseColors();
            yield return BackToSpawn();
        }
    }
}
