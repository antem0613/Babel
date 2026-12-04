using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>走り・補給・片方にしか見えない道・ワープのシナリオ。T06 で実行する。</summary>
    public partial class ScenarioRunner
    {
        /// <summary>piece の手前から奥へ、歩く（run=false）か走ってジャンプする。向こう側に着いたかを返す。</summary>
        IEnumerator JumpAcross(Transform piece, float takeoffZ, float landZ, bool run, System.Action<bool> landed)
        {
            yield return TeleportAndSettle(piece.TransformPoint(new Vector3(0, 0.55f, takeoffZ - 1.6f)), piece.eulerAngles.y);
            PC.debugForceRun = run;
            PC.SetMoveInput(new Vector2(0, 1));
            for (float t = 0; t < 2f && piece.InverseTransformPoint(PC.transform.position).z < takeoffZ; t += Time.deltaTime) yield return null;
            PC.Jump();
            // 向こうの足場の上まで来たら前進をやめる（走ったままだと足場を飛び越えてしまう）
            for (float t = 0; t < 1.6f; t += Time.deltaTime)
            {
                if (piece.InverseTransformPoint(PC.transform.position).z > landZ + 0.6f) PC.SetMoveInput(Vector2.zero);
                yield return null;
            }
            PC.SetMoveInput(Vector2.zero);
            PC.debugForceRun = false;
            yield return WaitGrounded(2f);
            var local = piece.InverseTransformPoint(PC.transform.position);
            landed(local.z > landZ && local.y > 0.3f);
        }

        IEnumerator RunPieces()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            var gap = FindPiece("LongGap");
            var ice = FindPiece("IceRoad");
            var bridge = FindPiece("SignalBridge");
            if (gap == null || ice == null || bridge == null) { Check(false, "走りの道が無い（T06 で実行）"); yield break; }
            bool ok = false;

            // ながいすきま: 歩いてのジャンプでは届かず、走ってジャンプすると届く
            yield return JumpAcross(gap, -2.1f, 2.0f, false, r => ok = r);
            Check(!ok, "ながいすきまは歩いてのジャンプでは届かない");
            yield return BackToSpawn();
            yield return JumpAcross(gap, -2.1f, 2.0f, true, r => ok = r);
            Check(ok, "走ってジャンプすると、ながいすきまを越えられる");
            yield return BackToSpawn();

            // こおりのみち: 入力をやめても滑り続ける
            yield return TeleportAndSettle(ice.TransformPoint(new Vector3(0, 0.55f, -3.5f)), ice.eulerAngles.y);
            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(0.8f);
            PC.SetMoveInput(Vector2.zero);
            float z0 = ice.InverseTransformPoint(PC.transform.position).z;
            yield return new WaitForSeconds(0.6f);
            float slid = ice.InverseTransformPoint(PC.transform.position).z - z0;
            Check(slid > 0.5f, $"こおりのみちでは止まろうとしても滑る（{slid:0.0}m）");
            yield return BackToSpawn();

            // あいずのはし: ボタンで 2.3 秒だけ橋が出る。歩くと間に合わず、走ると渡れる
            var button = bridge.GetComponentInChildren<PCButton>();
            var start = bridge.TransformPoint(new Vector3(0, 0.55f, -4.4f));
            for (int attempt = 0; attempt < 2; attempt++)
            {
                bool run = attempt == 1;
                yield return TeleportAndSettle(start, bridge.eulerAngles.y);
                PuzzleStateStore.Instance.RequestInteract(button);
                yield return new WaitForSeconds(0.15f);
                PC.debugForceRun = run;
                PC.SetMoveInput(new Vector2(0, 1));
                for (float t = 0; t < 3.5f && bridge.InverseTransformPoint(PC.transform.position).z < 3.3f && PC.transform.position.y > bridge.position.y + 0.2f; t += Time.deltaTime) yield return null;
                PC.SetMoveInput(Vector2.zero);
                PC.debugForceRun = false;
                yield return WaitGrounded(2f);
                var local = bridge.InverseTransformPoint(PC.transform.position);
                bool across = local.z > 3f && local.y > 0.3f;
                Check(run ? across : !across, run ? "走れば、橋が消える前にあいずのはしを渡れる" : "歩くと、あいずのはしは渡り切る前に消える");
                yield return BackToSpawn();
                yield return new WaitForSeconds(2.5f);
            }
        }

        IEnumerator SupplyPieces()
        {
            var supply = FindPiece("SupplyBox");
            var choice = FindPiece("ChoiceBox");
            if (supply == null || choice == null || PC == null) { Check(false, "補給の道が無い（T06 で実行）"); yield break; }
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.3f);
            var inv = VRInventory.Instance;

            // ほきゅうばこ: 使うと VR のアイテムが 2 つ増える。1 回だけ
            var chest = supply.GetComponentInChildren<SupplyChest>();
            yield return TeleportAndSettle(supply.TransformPoint(new Vector3(0, 0.55f, -0.6f)), supply.eulerAngles.y);
            var interactor = PC.GetComponent<PCInteractor>();
            PC.POV.SetPitch(45f);
            yield return null;
            Check(ReferenceEquals(interactor.Current, chest), $"ほきゅうばこの前では「使う」の対象が箱になる（{interactor.Current?.Prompt}）");
            interactor.TryInteract();
            yield return new WaitForSeconds(0.4f);
            Check(inv.Count == 2 && chest.IsOn, $"ほきゅうばこを開けると VR のアイテムが 2 つ増える（{inv.Count}）");
            Check(!chest.CanInteract, "開けた箱はもう開けられない");
            PuzzleStateStore.Instance.RequestInteract(chest);
            yield return new WaitForSeconds(0.3f);
            Check(inv.Count == 2, "開けた箱をもう一度使っても増えない");
            PC.POV.SetPitch(0f);

            // えらぶばこ: 1 つだけ開けられ、選んだ種類のアイテムが増える
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.3f);
            var chests = choice.GetComponentsInChildren<SupplyChest>();
            var climb = chests.First(c => c.kind == SupplyKind.Climbable);
            PuzzleStateStore.Instance.RequestInteract(climb);
            yield return new WaitForSeconds(0.4f);
            bool allClimb = inv.Count == 2 && Enumerable.Range(0, inv.Count).All(i => Game.Catalog.Get(inv[i]) is PathPieceDefinition p && p.IsClimbable(inv.VariantAt(i)) && p is not AttachmentDefinition);
            Check(allClimb, $"「のぼるみちのはこ」を開けると、登れる道が 2 つ増える（{inv.Count}）");
            Check(chests.Where(c => c != climb).All(c => !c.CanInteract), "1 つ開けると、ほかの箱は開けられない");
            var flat = chests.First(c => c.kind == SupplyKind.Flat);
            PuzzleStateStore.Instance.RequestInteract(flat);
            yield return new WaitForSeconds(0.3f);
            Check(inv.Count == 2 && !flat.IsOn, "ほかの箱を使っても増えない");

            // 種類ごとの抽選
            var rules = Game.Rules;
            Check(Game.Catalog.PickSupply(1, 1, 1000f, 30, rules, SupplyKind.Attachment).All(it => Game.Catalog.Get(it.itemId) is AttachmentDefinition), "「とくべつなはこ」からは追加オブジェクトだけが出る");
            Check(Game.Catalog.PickSupply(2, 1, 1000f, 30, rules, SupplyKind.Flat).All(it => Game.Catalog.Get(it.itemId) is PathPieceDefinition p && !p.IsClimbable(it.variant) && p is not AttachmentDefinition), "「つなぐみちのはこ」からは登れない道だけが出る");
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            yield return BackToSpawn();
        }

        IEnumerator VisibilityPieces()
        {
            var invisible = FindPiece("InvisibleFloor");
            var dark = FindPiece("DarkPath");
            var fake = FindPiece("FakePath");
            if (invisible == null || dark == null || fake == null || PC == null) { Check(false, "片方にしか見えない道が無い（T06 で実行）"); yield break; }
            yield return ReleaseColors();

            // みえないゆか: PC には見えないが乗れる。VR には見える
            var tiles = invisible.GetComponentsInChildren<RoleVisibility>();
            Check(tiles.Length == 7 && tiles.All(t => !t.IsVisible), "みえないゆかの足場は PC の画面には見えない");
            foreach (var t in tiles) t.Apply(PlayerRole.VR);
            Check(tiles.All(t => t.IsVisible), "VR の画面では足場が見える");
            foreach (var t in tiles) t.Apply(RoleResolver.Current);
            var tile3 = invisible.Find("Tile3");
            yield return TeleportAndSettle(tile3.position + Vector3.up * 0.2f, invisible.eulerAngles.y);
            Check(PC.IsGrounded && PC.transform.position.y > invisible.position.y + 0.4f, "見えなくても足場には乗れる");
            PC.Teleport(invisible.TransformPoint(new Vector3(-1f, 0.6f, 0f)), Quaternion.identity); // ここ（x=-1, z=0）には足場が無い
            yield return new WaitForSeconds(0.6f);
            Check(PC.transform.position.y < invisible.position.y + 0.3f, "足場の無い所では落ちる");
            yield return BackToSpawn();

            // くらやみのみち: 中では PC の画面が暗い。黄を押している間は照らされる。屋根は VR には見えない
            var hud = PC.GetComponent<PCHud>();
            yield return TeleportAndSettle(dark.TransformPoint(new Vector3(0, 0.55f, 0f)), dark.eulerAngles.y);
            yield return null;
            Check(hud.CurrentDarkness > 0.9f, $"くらやみのみちの中では PC の画面が真っ暗（{hud.CurrentDarkness:0.00}）");
            Hub.DebugSetHeld(C(dark, ColorId.Yellow), true);
            yield return new WaitForSeconds(0.3f);
            Check(hud.CurrentDarkness < 0.01f && dark.Find("Light0").gameObject.activeSelf, "黄を押している間は照らされて見える");
            yield return ReleaseColors();
            var roof = dark.Find("Roof").GetComponent<RoleVisibility>();
            Check(roof.IsVisible, "屋根は PC には見える");
            roof.Apply(PlayerRole.VR);
            Check(!roof.IsVisible, "屋根は VR には見えない（上から中が見える）");
            roof.Apply(RoleResolver.Current);
            yield return BackToSpawn();

            // 色付きで半透明の見た目（スイッチわたりの次の床）は PC にだけ見え、VR には見えない
            var crossing = FindPiece("SwitchCrossing");
            if (crossing != null)
            {
                var hint = crossing.Find("TileGhost0").GetComponent<RoleVisibility>();
                bool pcSees = hint != null && hint.IsVisible;
                hint?.Apply(PlayerRole.VR);
                bool vrSees = hint != null && hint.IsVisible;
                hint?.Apply(RoleResolver.Current);
                Check(pcSees && !vrSees, "色付きで半透明の床は PC にだけ見える");
            }

            // うそのみち: 各段のどちらか 1 枚がにせもの。印は VR にだけ見える。にせものは乗るとすぐ消える
            var ft = fake.GetComponent<FakeTiles>();
            int fakes = Enumerable.Range(0, ft.tiles.Length).Count(ft.IsFake);
            Check(fakes == 5 && Enumerable.Range(0, 5).All(row => ft.IsFake(row * 2) != ft.IsFake(row * 2 + 1)), $"各段のどちらか 1 枚がにせもの（{fakes} 枚）");
            var markVis = ft.marks.Where(m => m.activeSelf).Select(m => m.GetComponent<RoleVisibility>()).ToList();
            Check(markVis.Count == 5 && markVis.All(v => !v.IsVisible), "にせものの印は PC には見えない");
            int fi = Enumerable.Range(0, ft.tiles.Length).First(ft.IsFake);
            int ri = fi % 2 == 0 ? fi + 1 : fi - 1;
            PC.Teleport(ft.tiles[ri].transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return new WaitForSeconds(1f);
            Check(!ft.tiles[ri].IsGone && PC.IsGrounded, "本物の床には乗っていられる");
            PC.Teleport(ft.tiles[fi].transform.position + Vector3.up * 0.2f, Quaternion.identity);
            yield return new WaitForSeconds(0.6f);
            Check(ft.tiles[fi].IsGone && PC.transform.position.y < fake.position.y + 0.3f, "にせものに乗るとすぐ消えて落ちる");
            yield return BackToSpawn();
        }

        IEnumerator WarpScenario()
        {
            var warp = Game.Catalog.Get<WarpDefinition>(57);
            var registry = PlacedPieceRegistry.Instance;
            if (warp == null || registry == null || PC == null) { Check(false, "ワープの定義が無い（T06 で実行）"); yield break; }

            // 見本（T06 に置いたもの）: 片方に乗るともう片方へ、離れるまでは戻らない
            var demo = FindPiece("Warp")?.GetComponent<PCWarp>();
            if (demo != null)
            {
                PC.Teleport(demo.WorldA + Vector3.up * 0.1f, Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                Check(Vector3.Distance(PC.transform.position, demo.WorldB) < 0.8f, "ワープのあなに乗ると、もう片方の穴へ移る");
                yield return new WaitForSeconds(1f);
                Check(Vector3.Distance(PC.transform.position, demo.WorldB) < 0.8f, "移った先の穴の上にいる間は戻らない");
                PC.Teleport(demo.WorldB + new Vector3(0, 0.1f, 1.5f), Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                PC.Teleport(demo.WorldB + Vector3.up * 0.1f, Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                Check(Vector3.Distance(PC.transform.position, demo.WorldA) < 0.8f, "いったん離れてから乗ると、反対向きにも移れる");
                yield return BackToSpawn();
            }

            // 置く: ジップラインと同じくソケット 2 か所。傾きの制限は無く、長さだけ（{warp.maxLength}m まで）
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            var uids = new List<int>();
            yield return PlaceStraights(new[] { new Vector3(-34, 2, -12), new Vector3(-34, 2, 4), new Vector3(-34, 8, 38) }, uids);
            int p1 = uids[0], p2 = uids[1], p3 = uids[2];
            Check(ZiplineRules.Candidates(Socket(p1, 1), warp).Any(c => c.uid == p2), "同じ高さのソケットどうしもワープならつなげる");
            Check(!ZiplineRules.Candidates(Socket(p2, 1), warp).Any(c => c.uid == p3), $"{warp.maxLength}m より遠いソケットにはつなげない");

            PlacementResult result = PlacementResult.NotAllowed;
            yield return Give(57);
            yield return Ask(() => VRInventory.Instance.DebugRequestPlaceZipline(SlotOf(57), 57, Socket(p1, 1), Socket(p2, 0)), r => result = r);
            yield return new WaitForSeconds(0.3f);
            var placed = registry.Pieces.FirstOrDefault(p => p.IsZipline && p.itemId == 57 && p.IsLinked);
            Check(result == PlacementResult.Ok && placed.IsLinked, $"ワープのあなを 2 つのソケットに置ける（{result}）");
            var pw = registry.Instances.TryGetValue(placed.uid, out var inst) ? inst.GetComponent<PCWarp>() : null;
            Check(pw != null && inst.GetComponent<PCCable>() == null, "ワープにはケーブルが無く、移る仕組みだけがある");
            if (pw != null)
            {
                PC.Teleport(Socket(p1, 1).position + Vector3.up * 0.1f, Quaternion.identity);
                yield return new WaitForSeconds(0.3f);
                Check(Vector3.Distance(PC.transform.position, Socket(p2, 0).position) < 0.8f, "置いたワープでも、乗るともう片方へ移る");
            }

            // つなげる先が無ければ片方だけ（移らない）
            yield return Give(57);
            yield return Ask(() => VRInventory.Instance.DebugRequestPlaceZipline(SlotOf(57), 57, Socket(p3, 0), default), r => result = r);
            yield return new WaitForSeconds(0.3f);
            var lone = registry.Pieces.FirstOrDefault(p => p.IsZipline && p.itemId == 57 && !p.IsLinked);
            Check(result == PlacementResult.Ok && lone.IsZipline && registry.Instances[lone.uid].GetComponent<PCWarp>() == null, "つなげる先が無ければ穴が 1 つだけ残り、移らない");
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            yield return BackToSpawn();
        }
    }
}
