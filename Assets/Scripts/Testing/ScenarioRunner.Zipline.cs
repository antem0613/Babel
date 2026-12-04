using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Babel.Testing
{
    /// <summary>ジップライン（道のソケット 2 か所に VR が張る）のシナリオ。zipline-sockets は T06、vr-zipline は T02 で実行する。</summary>
    public partial class ScenarioRunner
    {
        const int k_StraightId = 1;
        const int k_ZiplineId = 51;

        /// <summary>要求を送って、権限者からの返事を待つ。</summary>
        IEnumerator Ask(Action send, Action<PlacementResult> result)
        {
            var inv = VRInventory.Instance;
            int answered = -1;
            Action<PlacementResult> onAnswer = r => answered = (int)r;
            inv.RequestAnswered += onAnswer;
            send();
            for (float t = 0; t < 2f && answered < 0; t += Time.deltaTime) yield return null;
            inv.RequestAnswered -= onAnswer;
            result(answered < 0 ? PlacementResult.NotAllowed : (PlacementResult)answered);
        }

        int SlotOf(int itemId)
        {
            var inv = VRInventory.Instance;
            for (int i = 0; i < inv.Count; i++) if (inv[i] == itemId) return i;
            return -1;
        }

        IEnumerator Give(int itemId, int count = 1)
        {
            for (int i = 0; i < count; i++) Game.SendDebugGive(itemId);
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>まっすぐの道を spots に置き、それぞれの uid を返す（デバッグ配置。重なりの判定は省く）。</summary>
        IEnumerator PlaceStraights(Vector3[] spots, List<int> uids)
        {
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.2f);
            yield return Give(k_StraightId, spots.Length);
            var registry = PlacedPieceRegistry.Instance;
            foreach (var spot in spots)
            {
                var before = registry.Instances.Keys.ToList();
                VRInventory.Instance.DebugPlaceFirst(spot, 0);
                yield return new WaitForSeconds(0.25f);
                int uid = registry.Instances.Keys.FirstOrDefault(k => !before.Contains(k));
                uids.Add(uid);
            }
        }

        static SocketRef Socket(int uid, int index)
        {
            ZiplineRules.TryGetSocket(uid, index, out var s);
            return s;
        }

        static IEnumerable<PlacedPiece> Ziplines() => PlacedPieceRegistry.Instance.Pieces.Where(p => p.IsZipline);

        IEnumerator ZiplineSockets()
        {
            var zip = Game.Catalog.Get<ZiplineDefinition>(k_ZiplineId);
            var registry = PlacedPieceRegistry.Instance;
            if (zip == null || registry == null || PC == null) { Check(false, "ジップラインの定義が無い（T06 で実行）"); yield break; }
            yield return BackToSpawn();
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);

            // 高い道 P1、低い道 P2、遠すぎる道 P3、同じ高さの道 P4、どこからも届かない道 P5
            var spots = new[]
            {
                new Vector3(28, 6, -10), new Vector3(28, 3, 0), new Vector3(28, 6, 25), new Vector3(34, 6, -10), new Vector3(-30, 10, 30),
            };
            var uids = new List<int>();
            yield return PlaceStraights(spots, uids);
            Check(uids.All(u => u != 0), $"道を 5 本置いた（{string.Join(",", uids)}）");
            int p1 = uids[0], p2 = uids[1], p3 = uids[2], p4 = uids[3], p5 = uids[4];

            var sockets = ZiplineRules.AllSockets();
            Check(uids.All(u => sockets.Count(s => s.uid == u) == 2), $"まっすぐの道には両端にソケットが 2 つある（全部で {sockets.Count}）");

            var candidates = ZiplineRules.Candidates(Socket(p1, 1), zip);
            Check(candidates.Any(c => c.uid == p2), "高い道から、長さ・傾きが範囲内の低い道へはつなげる");
            Check(!candidates.Any(c => c.uid == p3), $"遠すぎる道（{zip.maxLength}m 超え）へはつなげない");
            Check(!candidates.Any(c => c.uid == p4), $"同じ高さの道（傾き {zip.minSlope}° 未満）へはつなげない");
            Check(!candidates.Any(c => c.uid == p1), "同じ道のソケットどうしはつなげない");

            // 張る
            PlacementResult result = PlacementResult.NotAllowed;
            yield return Give(k_ZiplineId);
            int before = VRInventory.Instance.Count;
            yield return Ask(() => VRInventory.Instance.DebugRequestPlaceZipline(SlotOf(k_ZiplineId), k_ZiplineId, Socket(p1, 1), Socket(p2, 0)), r => result = r);
            yield return new WaitForSeconds(0.2f);
            Check(result == PlacementResult.Ok && VRInventory.Instance.Count == before - 1, $"2 つのソケットの間にジップラインを張れる（{result}）");
            var linked = Ziplines().FirstOrDefault(p => p.IsLinked);
            Check(linked.IsLinked && registry.Instances.TryGetValue(linked.uid, out var inst) && inst.GetComponent<PCCable>() != null
                && inst.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Gate")) == 2, "両方のゲートとケーブルができる");

            // 使ったソケットはもう使えない
            yield return Give(k_ZiplineId);
            yield return Ask(() => VRInventory.Instance.DebugRequestPlaceZipline(SlotOf(k_ZiplineId), k_ZiplineId, Socket(p2, 1), Socket(p1, 1)), r => result = r);
            Check(result == PlacementResult.SocketUsed, $"使ったソケットにはつなげない（{result}）");
            // 範囲外
            yield return Ask(() => VRInventory.Instance.DebugRequestPlaceZipline(SlotOf(k_ZiplineId), k_ZiplineId, Socket(p1, 0), Socket(p4, 0)), r => result = r);
            Check(result == PlacementResult.ZiplineOutOfRange, $"傾きが足りないソケットにはつなげない（{result}）");
            // つなげる先があるのにゲートだけ、は認めない
            yield return Ask(() => VRInventory.Instance.DebugRequestPlaceZipline(SlotOf(k_ZiplineId), k_ZiplineId, Socket(p1, 0), default), r => result = r);
            Check(result == PlacementResult.ZiplineCanConnect, $"つなげる先があるときはゲートだけにはできない（{result}）");

            // つなげる先が無いソケット: ゲートだけ残る
            Check(ZiplineRules.Candidates(Socket(p5, 0), zip).Count == 0, "離れた道のソケットからはつなげる先が無い");
            yield return Ask(() => VRInventory.Instance.DebugRequestPlaceZipline(SlotOf(k_ZiplineId), k_ZiplineId, Socket(p5, 0), default), r => result = r);
            yield return new WaitForSeconds(0.2f);
            var lone = Ziplines().FirstOrDefault(p => !p.IsLinked);
            Check(result == PlacementResult.Ok && lone.IsZipline, $"つなげる先が無ければゲートだけ置ける（{result}）");
            Check(registry.Instances.TryGetValue(lone.uid, out var loneInst) && loneInst.GetComponent<PCCable>() == null
                && loneInst.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Gate")) == 1, "ゲートだけのときはケーブルが無い");
            yield return Give(k_ZiplineId);
            yield return Ask(() => VRInventory.Instance.DebugRequestPlaceZipline(SlotOf(k_ZiplineId), k_ZiplineId, Socket(p5, 0), Socket(p1, 0)), r => result = r);
            Check(result == PlacementResult.SocketUsed, $"ゲートだけのソケットからはつなげない（{result}）");
            Check(!ZiplineRules.FreeSockets().Any(s => s.Same(p5, 0)), "ゲートだけのソケットは空いていない扱い");

            // PC が乗れる
            var cable = registry.Instances[linked.uid].GetComponent<PCCable>();
            var high = cable.WorldStart.y > cable.WorldEnd.y ? Socket(p1, 1).position : Socket(p2, 0).position;
            yield return TeleportAndSettle(high + Vector3.up * 0.05f, Quaternion.LookRotation(Vector3.ProjectOnPlane(cable.WorldEnd - cable.WorldStart, Vector3.up)).eulerAngles.y);
            var interactor = PC.GetComponent<PCInteractor>();
            Check(ReferenceEquals(interactor.Current, cable), $"高い方のゲートで「使う」の対象がジップラインになる（{interactor.Current?.Prompt}）");
            interactor.TryInteract();
            yield return new WaitForSeconds(0.2f);
            Check(PC.IsOnCable, "置いたジップラインにつかまれる");
            for (float t = 0; t < 4f && PC.IsOnCable; t += Time.deltaTime) yield return null;
            Check(!PC.IsOnCable, "端まで滑って手を離す");
            yield return BackToSpawn();

            // 立っている道を壊すとジップラインも消える
            Game.SendDebugCommand(DebugCommand.GiveDestroyer);
            yield return new WaitForSeconds(0.3f);
            var destroyer = Game.Catalog.FindDestroyer();
            yield return Ask(() => VRInventory.Instance.RequestDestroy(SlotOf(destroyer.id), destroyer.id, p2), r => result = r);
            yield return new WaitForSeconds(0.3f);
            Check(result == PlacementResult.Ok && !Ziplines().Any(p => p.IsLinked), $"立っている道を壊すとジップラインも消える（{result}）");
            Check(Ziplines().Any(p => !p.IsLinked), "関係ないゲートは残る");
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>VR の手でジップラインを 2 回に分けて置く（T02、VR ロール）。</summary>
        IEnumerator VRZipline()
        {
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var placer = origin != null ? origin.GetComponent<VRPathPlacer>() : null;
            var registry = PlacedPieceRegistry.Instance;
            if (placer == null || registry == null) { Check(false, "VR の配置部品が無い（T02 で実行）"); yield break; }
            NearFarInteractor interactor = null;
            for (float t = 0; t < 5f && interactor == null; t += 0.2f)
            {
                interactor = origin.GetComponentsInChildren<NearFarInteractor>().FirstOrDefault(n => n.transform.parent.name.Contains("Right"));
                if (interactor == null) yield return new WaitForSeconds(0.2f);
            }
            if (interactor == null) { Check(false, "右手が無い"); yield break; }
            var hand = interactor.transform.parent;
            foreach (var mb in hand.GetComponents<MonoBehaviour>())
                if (mb.GetType().Name.Contains("TrackedPoseDriver")) mb.enabled = false;
            void HandTo(Vector3 p) => hand.position += p - interactor.transform.position;

            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
            var uids = new List<int>();
            yield return PlaceStraights(new[] { new Vector3(25, 6, -6), new Vector3(25, 3, 4), new Vector3(-28, 12, -28) }, uids);
            int p1 = uids[0], p2 = uids[1], p3 = uids[2];

            // 手のグリップを入力で動かす（握る・離す）
            var select = interactor.selectInput;
            var mode = select.inputSourceMode;
            select.inputSourceMode = UnityEngine.XR.Interaction.Toolkit.Inputs.Readers.XRInputButtonReader.InputSourceMode.ManualValue;
            IEnumerator Grip()
            {
                select.QueueManualState(true, 1f);
                yield return new WaitForSeconds(0.15f);
                select.QueueManualState(false, 0f);
                yield return new WaitForSeconds(0.3f);
            }

            // 1 本目: ソケットにかざして離すと場所が決まり、そのまま 2 本目を持った状態になる（掴み直さない）
            yield return Give(k_ZiplineId);
            int slot = SlotOf(k_ZiplineId);
            int count = VRInventory.Instance.Count;
            placer.Begin(slot, k_ZiplineId, interactor);
            HandTo(Socket(p1, 1).position + new Vector3(0.4f, 0.3f, 0));
            yield return new WaitForSeconds(0.2f);
            Check(placer.TryGetZiplineTarget(out var target) && target.Same(p1, 1), $"手の近くのソケットに吸い付く（{target}）");
            placer.Release(slot, false);
            yield return new WaitForSeconds(0.3f);
            Check(placer.HasPendingZipline && placer.IsHoldingZiplineEnd && placer.IsActive && !Ziplines().Any() && VRInventory.Instance.Count == count,
                "1 本目を離すと、カプセルを掴み直さずに 2 本目のゲートを持った状態になる（まだ置かれない）");
            var ghostCable = FindObjectsByType<PlacementIgnore>(FindObjectsSortMode.None).FirstOrDefault(p => p.name == "Ghost Zipline Cable");
            Check(ghostCable != null && ghostCable.gameObject.activeSelf, "1 本目から手の 2 本目までケーブルのプレビューが伸びる");

            // 2 本目: つなげないソケットでは握って離しても置かれない。つなげるソケットで握って離すと張られる
            HandTo(Socket(p1, 0).position);
            yield return new WaitForSeconds(0.2f);
            Check(!placer.TryGetZiplineTarget(out _), "2 本目は、つなげないソケット（同じ道）には吸い付かない");
            yield return Grip();
            Check(placer.IsHoldingZiplineEnd && !Ziplines().Any(), "つなげない所で握って離しても置かれず、持ったまま");
            HandTo(Socket(p2, 0).position + new Vector3(0, 0.5f, 0));
            yield return new WaitForSeconds(0.2f);
            Check(placer.TryGetZiplineTarget(out target) && target.Same(p2, 0), $"つなげるソケットに吸い付く（{target}）");
            yield return Grip();
            yield return new WaitForSeconds(0.3f);
            Check(Ziplines().Any(p => p.IsLinked && p.linkA == p1 && p.linkB == p2) && VRInventory.Instance.Count == count - 1 && !placer.IsActive && !placer.HasPendingZipline,
                "グリップを握って離すと両方のゲートとケーブルが置かれる");

            // つなげる先が無いソケットでは、1 本目でゲートだけ置かれる
            yield return Give(k_ZiplineId);
            slot = SlotOf(k_ZiplineId);
            placer.Begin(slot, k_ZiplineId, interactor);
            HandTo(Socket(p3, 0).position);
            yield return new WaitForSeconds(0.2f);
            placer.Release(slot, false);
            yield return new WaitForSeconds(0.5f);
            Check(Ziplines().Any(p => !p.IsLinked && p.linkA == p3) && !placer.IsActive, "つなげる先が無いと、1 本目でゲートだけ置かれる");

            // 2 本目を持っている間にカプセルで握って離すと取り消し（アイテムは減らない）
            yield return Give(k_ZiplineId);
            slot = SlotOf(k_ZiplineId);
            count = VRInventory.Instance.Count;
            placer.Begin(slot, k_ZiplineId, interactor);
            HandTo(Socket(p2, 1).position);
            yield return new WaitForSeconds(0.2f);
            placer.Release(slot, false);
            yield return new WaitForSeconds(0.2f);
            Check(placer.IsHoldingZiplineEnd, "（取り消しの確認用に）2 本目を持った");
            var view = origin.GetComponent<VRInventoryView>();
            var capsule = origin.transform.Find("Inventory Capsules").GetChild(slot);
            HandTo(view.ExpandedSlotPosition(slot));
            yield return new WaitForSeconds(0.4f);
            HandTo(capsule.position);
            yield return new WaitForSeconds(0.2f);
            yield return Grip();
            Check(!placer.IsActive && !placer.HasPendingZipline && VRInventory.Instance.Count == count && Ziplines().Count() == 2,
                "カプセルで握って離すと取り消し（何も置かれず、アイテムも残る）");
            select.inputSourceMode = mode;
            Game.SendDebugCommand(DebugCommand.Restart);
            yield return new WaitForSeconds(0.5f);
        }
    
        /// <summary>VR が生成の道（ID 60）を掴むと、そのパターンの形でプレビューが出る（T02、VR ロール）。</summary>
        IEnumerator VRGenerated()
        {
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            var placer = origin != null ? origin.GetComponent<VRPathPlacer>() : null;
            var road = Game.Catalog.Get<GeneratedPieceDefinition>(60);
            if (placer == null || road == null) { Check(false, "VR の配置部品か生成の道が無い（T02 で実行）"); yield break; }
            NearFarInteractor interactor = null;
            for (float t = 0; t < 5f && interactor == null; t += 0.2f)
            {
                interactor = origin.GetComponentsInChildren<NearFarInteractor>().FirstOrDefault(n => n.transform.parent.name.Contains("Right"));
                if (interactor == null) yield return new WaitForSeconds(0.2f);
            }
            Game.SendDebugCommand(DebugCommand.ClearInventory);
            yield return new WaitForSeconds(0.3f);
            yield return Give(60);
            int slot = SlotOf(60);
            int variant = slot >= 0 ? VRInventory.Instance.VariantAt(slot) : 0;
            placer.Begin(slot, 60, interactor);
            yield return null;
            yield return null;
            var ghost = FindObjectsByType<PlacementIgnore>(FindObjectsSortMode.None).FirstOrDefault(p => p.name.StartsWith("Ghost"));
            Check(placer.IsActive && ghost != null, $"生成の道（#{variant}）を掴むとプレビューが出る");
            if (ghost != null)
            {
                var rb = PieceVisualFactory.RendererBounds(ghost.gameObject);
                var lb = road.GetBounds(variant);
                Check(Mathf.Abs(rb.size.y - lb.size.y) < 0.15f && Mathf.Abs(Mathf.Max(rb.size.x, rb.size.z) - Mathf.Max(lb.size.x, lb.size.z)) < 0.3f,
                    $"プレビューはインベントリのパターンの形（{rb.size:F1} / {lb.size:F1}）");
            }
            placer.Cancel();
        }
    }
}
