using System.Collections;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Babel.Testing
{
    public partial class ScenarioRunner
    {
        /// <summary>
        /// 腰のカプセルを実際の手のインタラクターで掴んで離す。
        /// 掴んでいる間はカプセルの中身が消え、手をカプセルに戻して離すと何も置かずに戻り、
        /// 配置範囲を狙って離すと道が置かれることを確かめる。手の位置はトラッキングを止めて直接動かす。
        /// </summary>
        IEnumerator VRGrabRelease()
        {
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null || Game.Track == null) { Check(false, "VR ロールでコースのあるシーン（T02）で実行"); yield break; }
            yield return EnsureItems();
            yield return new WaitForSeconds(0.5f);

            var inv = VRInventory.Instance;
            var registry = PlacedPieceRegistry.Instance;
            var placer = origin.GetComponent<VRPathPlacer>();
            // シミュレーターのコントローラーが有効になるまで、手のインタラクターは無効なことがある
            NearFarInteractor interactor = null;
            for (float t = 0; t < 5f && interactor == null; t += 0.2f)
            {
                interactor = origin.GetComponentsInChildren<NearFarInteractor>().FirstOrDefault(n => n.transform.parent.name.Contains("Right"));
                if (interactor == null) yield return new WaitForSeconds(0.2f);
            }
            int slot = FirstPathSlot();
            var capsules = origin.transform.Find("Inventory Capsules");
            if (placer == null || interactor == null || slot < 0 || capsules == null) { Check(false, "配置の部品・右手・道のアイテムがそろわない"); yield break; }
            var capsule = capsules.GetChild(slot);
            var hand = interactor.transform.parent;
            foreach (var mb in hand.GetComponents<MonoBehaviour>())
                if (mb.GetType().Name.Contains("TrackedPoseDriver")) mb.enabled = false;
            var select = interactor.selectInput;
            var mode = select.inputSourceMode;
            select.inputSourceMode = XRInputButtonReader.InputSourceMode.ManualValue;

            GameObject Miniature() => capsule.Find("Miniature")?.gameObject;
            GameObject Ghost() => FindObjectsByType<PlacementIgnore>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(p => p.name.StartsWith("Ghost"))?.gameObject;
            var view = origin.GetComponent<VRInventoryView>();
            float scale = VRPlayerScale.Of(origin.transform);

            // 手を腰へ伸ばす（広げたときのカプセルの位置へ）。広がり切ってから、カプセルにぴったり合わせる
            IEnumerator HandToCapsule()
            {
                hand.position += view.ExpandedSlotPosition(slot) - interactor.transform.position;
                yield return new WaitForSeconds(0.4f);
                hand.position += capsule.position - interactor.transform.position;
                yield return new WaitForSeconds(0.1f);
            }

            // --- 腰で縮小 → 手を伸ばすと展開。2 段で、奥の段は外側で少し高い ---
            var head = origin.Camera.transform;
            hand.position += head.position + head.forward * 1.2f * scale - interactor.transform.position;
            yield return new WaitForSeconds(0.5f);
            Check(view.Expansion < 0.05f && capsule.localScale.x < 0.6f, $"手が離れているとインベントリは腰に縮小（展開 {view.Expansion:0.00} / 大きさ {capsule.localScale.x:0.00}）");
            hand.position += view.ExpandedSlotPosition(slot) - interactor.transform.position;
            yield return new WaitForSeconds(0.5f);
            Check(view.Expansion > 0.95f && capsule.localScale.x > 0.95f, $"手を腰へ伸ばすと展開（展開 {view.Expansion:0.00} / 大きさ {capsule.localScale.x:0.00}）");
            int cap = capsules.childCount;
            Check(cap == Game.Rules.inventoryCapacity, $"カプセルは上限数（{cap}）");
            if (cap >= 2)
            {
                var front = capsules.GetChild(0).position;
                var back = capsules.GetChild(cap - 1).position;
                Vector2 Flat(Vector3 v) => new Vector2(v.x - head.position.x, v.z - head.position.z);
                Check(back.y > front.y + 0.01f * scale && Flat(back).magnitude > Flat(front).magnitude + 0.05f * scale,
                    $"奥の段は手前より外側で少し高い（高さ差 {(back.y - front.y) / scale:0.00} / 半径差 {(Flat(back).magnitude - Flat(front).magnitude) / scale:0.00}、等倍 m）");
            }

            IEnumerator Grab()
            {
                yield return HandToCapsule();
                select.QueueManualState(true, 1f);
                yield return new WaitForSeconds(0.2f);
            }
            IEnumerator Release()
            {
                select.QueueManualState(false, 0f);
                yield return new WaitForSeconds(0.5f);
            }
            // 掴んでいる手（インタラクター）をその位置へ動かす。道は手元に出る
            void AimAt(Vector3 point) => hand.position += point - interactor.transform.position;

            // --- 戻す ---
            int countBefore = inv.Count, piecesBefore = registry.Count;
            yield return Grab();
            Check(placer.IsActive && placer.ActiveSlot == slot, "手を当ててグリップするとカプセルを掴める");
            Check(Miniature() != null && !Miniature().activeSelf, "掴んだ直後からカプセルの中身が見えない");
            AimAt(FreeSpot());
            yield return new WaitForSeconds(0.2f);
            Check(!Miniature().activeSelf, "手を動かしている間もカプセルの中身が見えない");
            Check(Ghost() != null && Ghost().activeSelf && !placer.IsReturning, "手をカプセルから離すとプレビューが出る");
            if (Ghost() != null)
            {
                var gb0 = PieceVisualFactory.RendererBounds(Ghost());
                var handPos = interactor.transform.position;
                float g = Game.Rules.gridSize;
                Check(Mathf.Abs(gb0.min.y - handPos.y) <= g * 0.51f && Vector2.Distance(new Vector2(gb0.center.x, gb0.center.z), new Vector2(handPos.x, handPos.z)) <= g * 0.75f,
                    $"道は手元に出て、底面が手の高さ（底 {gb0.min.y:0.00} / 手 {handPos.y:0.00}）");
            }
            var grid = FindObjectsByType<PlacementGrid>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            var gridMesh = grid != null ? grid.GetComponent<MeshFilter>().sharedMesh : null;
            Check(grid != null && grid.gameObject.activeSelf && gridMesh != null && gridMesh.vertexCount > 0, $"配置中は補助のマス目が出る（頂点 {(gridMesh != null ? gridMesh.vertexCount : 0)}）");
            if (grid != null && Ghost() != null)
            {
                var gb = PieceVisualFactory.RendererBounds(Ghost());
                Debug.Log($"[Scenario] info: マス目の範囲 {gridMesh.bounds.min} - {gridMesh.bounds.max} / 道 {gb.min} - {gb.max}");
                var verts = gridMesh.vertices;
                float lift = 0.05f * VRPlayerScale.Of(origin.transform);
                Check(verts.Count(v => Mathf.Abs(v.y - gb.min.y) < lift) >= 4, "道の底面の高さに水平なマス目が出る");
                Check(gridMesh.bounds.max.y > gb.max.y + 0.01f, $"高さ方向にもマス目が出る（上端 {gridMesh.bounds.max.y:0.00} / 道の上 {gb.max.y:0.00}）");
                var ghostMat = Ghost().GetComponentInChildren<Renderer>().sharedMaterial;
                var gridMat = grid.GetComponent<MeshRenderer>().sharedMaterial;
                Check(gridMat != null && gridMat.shader.name == "Babel/PlacementGrid", $"マス目は専用のシェーダーで描く（重なりが濃くならない・端が薄くなる）（{(gridMat != null ? gridMat.shader.name : "-")}）");
                Check(ghostMat.renderQueue < gridMat.renderQueue && ghostMat.GetFloat("_ZWrite") > 0.5f,
                    $"プレビューはマス目より手前に描く（順番 {ghostMat.renderQueue} < {gridMat.renderQueue}、プレビューは奥行きを書く）");
            }
            yield return HandToCapsule();
            Check(placer.IsReturning && Miniature().activeSelf && !Ghost().activeSelf, "手をカプセルに戻すと中身が見え、プレビューが消える");
            Check(grid == null || !grid.gameObject.activeSelf, "戻す位置ではマス目も消える");

            // コースから離れた場所でも（高さが今と次のチェックポイントの間なら）置けて、マス目も出る
            PlacementRules.TryGetHeightRange(out float low, out _);
            AimAt(Game.Track.Center + new Vector3(20f, 0f, 20f) + Vector3.up * (low + 0.5f - Game.Track.Center.y));
            yield return new WaitForSeconds(0.2f);
            Check(grid != null && grid.gameObject.activeSelf && gridMesh.bounds.size.x > 0.1f && gridMesh.bounds.size.y > 0.1f,
                $"離れた場所でもマス目が出る（大きさ {(gridMesh != null ? gridMesh.bounds.size : Vector3.zero)}）");
            Check(placer.LastResult == PlacementResult.Ok, $"離れた場所でも置ける判定（{placer.LastResult}）");

            // 掴んでいる間もカプセルは体についてくる
            var before = capsule.position;
            origin.transform.position += new Vector3(3f, 0f, 0f);
            yield return new WaitForSeconds(0.2f);
            Check(Vector3.Distance(capsule.position, before + new Vector3(3f, 0f, 0f)) < 0.3f, $"掴んでいる間もカプセルが体についてくる（{Vector3.Distance(capsule.position, before):0.00} m 動いた）");
            origin.transform.position -= new Vector3(3f, 0f, 0f);
            yield return new WaitForSeconds(0.2f);
            yield return HandToCapsule();
            yield return Release();
            Check(!placer.IsActive && inv.Count == countBefore && registry.Count == piecesBefore, $"カプセルで離すと置かずに戻る（{inv.Count}/{countBefore}, {registry.Count}/{piecesBefore}）");
            Check(Miniature() != null && Miniature().activeSelf, "戻したあとカプセルの中身が見える");

            // --- 左スティックは持ち替え専用で、向きを変えるのは右スティックだけ ---
            var snap = origin.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider>(true);
            var smooth = origin.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.ContinuousTurnProvider>(true);
            const XRInputValueReader.InputSourceMode unused = XRInputValueReader.InputSourceMode.Unused;
            if (snap != null && smooth != null)
            {
                Check(snap.leftHandTurnInput.inputSourceMode == unused && smooth.leftHandTurnInput.inputSourceMode == unused, "左スティックでは向きを変えない");
                Check((snap.rightHandTurnInput.inputSourceMode != unused) != (smooth.rightHandTurnInput.inputSourceMode != unused),
                    $"右スティックはスナップターンとなめらかな回転のどちらか一方だけ（スナップ {snap.rightHandTurnInput.inputSourceMode} / なめらか {smooth.rightHandTurnInput.inputSourceMode}）");
            }

            // --- 持ち替え（左スティックと同じ処理を直接呼ぶ。左右 = 同じ段の隣、前後 = 段の変更） ---
            if (inv.Count >= 2)
            {
                float RowY(int i) => view.ExpandedSlotPosition(i).y;
                bool SameRow(int i, int j) => Mathf.Abs(RowY(i) - RowY(j)) < 0.01f * scale;
                yield return Grab();
                AimAt(FreeSpot());
                yield return new WaitForSeconds(0.2f);
                Check(placer.CanSwitch, "ほかに物があれば持ち替えられる");

                if (placer.Switch(1, 0))
                {
                    yield return new WaitForSeconds(0.2f);
                    int side = placer.ActiveSlot;
                    Check(placer.IsActive && side != slot && SameRow(side, slot) && placer.GrabbedSlot == slot && placer.CurrentItemName == Game.Catalog.Get(inv[side]).displayName,
                        $"左右で同じ段の隣の物に持ち替わる（持っている {side} / 掴んでいるカプセル {placer.GrabbedSlot}）");
                    Check(Miniature().activeSelf && !capsules.GetChild(side).Find("Miniature").gameObject.activeSelf, "持ち替えると、持っている物のカプセルの中身が隠れ、元のカプセルの中身は見える");
                    placer.Switch(-1, 0);
                    yield return new WaitForSeconds(0.2f);
                    Check(placer.ActiveSlot == slot, "反対に倒すと元の物に戻る");
                }
                else Debug.Log("[Scenario] SKIP 同じ段にほかの物が無い");

                if (placer.Switch(0, 1))
                {
                    yield return new WaitForSeconds(0.2f);
                    int back = placer.ActiveSlot;
                    Check(RowY(back) > RowY(slot) + 0.01f * scale, $"前に倒すと奥の段の物に持ち替わる（{slot} → {back}）");
                    Check(!placer.Switch(0, 1), "奥の段より先には行かない");
                    placer.Switch(0, -1);
                    yield return new WaitForSeconds(0.2f);
                    Check(SameRow(placer.ActiveSlot, slot), $"後ろに倒すと手前の段に戻る（{placer.ActiveSlot}）");
                }
                else Debug.Log("[Scenario] SKIP 奥の段に物が無い");

                // 持ち替えた物のカプセルに手を戻して離すと、置かずに戻る（掴んでいるのは元のカプセル）
                placer.Switch(1, 0);
                yield return new WaitForSeconds(0.2f);
                int held = placer.ActiveSlot;
                hand.position += view.ExpandedSlotPosition(held) - interactor.transform.position;
                yield return new WaitForSeconds(0.4f);
                hand.position += capsules.GetChild(held).position - interactor.transform.position;
                yield return new WaitForSeconds(0.1f);
                Check(placer.IsReturning, $"持っている物のカプセル（{held}）に手を戻すと、戻す扱いになる");
                yield return Release();
                Check(!placer.IsActive && inv.Count == countBefore && registry.Count == piecesBefore, "持ち替えた物をカプセルで離すと置かずに戻る");
            }

            // --- 置く ---
            yield return Grab();
            var center = FreeSpot();
            AimAt(center);
            yield return new WaitForSeconds(0.3f);
            Debug.Log($"[Scenario] info: 離す直前 判定 {placer.LastResult} プレビュー {(Ghost() != null ? Ghost().transform.position.ToString() : "-")}");
            var result = placer.LastResult;
            yield return Release();
            if (result == PlacementResult.Ok)
                Check(!placer.IsActive && registry.Count == piecesBefore + 1 && inv.Count == countBefore - 1, $"配置範囲で離すと道が置かれる（{registry.Count}/{piecesBefore + 1}）");
            else
                Check(false, $"狙った場所に置けない判定だった（{result}）");

            Check(grid == null || !grid.gameObject.activeSelf, "置いたらマス目が消える");
            var shell = capsule.Find("Shell");
            Check(shell != null && shell.GetComponent<MeshFilter>().sharedMesh.name.Contains("Sphere"), "カプセルの見た目は球");

            select.inputSourceMode = mode;
            foreach (var mb in hand.GetComponents<MonoBehaviour>())
                if (mb.GetType().Name.Contains("TrackedPoseDriver")) mb.enabled = true;
        }

        /// <summary>VR の床の高さが、開始時とチェックポイント更新時に PC プレイヤーの足元に合う。</summary>
        IEnumerator VRFootHeight()
        {
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null || Game.Track == null) { Check(false, "VR ロールでコースのあるシーンで実行"); yield break; }
            yield return new WaitForSeconds(0.3f);
            float scale = Game.Rules.vrPlayerScale;
            Check(Mathf.Abs(origin.transform.lossyScale.y - scale) < 0.001f, $"VR プレイヤーの大きさが設定の倍率（{origin.transform.lossyScale.y:0.#} / {scale:0.#}）");
            var player = VRNetworkPlayer.LocalPlayer;
            if (player != null) Check(Mathf.Abs(player.transform.lossyScale.y - scale) < 0.001f, $"ネットワーク上のアバターも同じ倍率（{player.transform.lossyScale.y:0.#}）");
            if (player != null)
            {
                int hidden = LayerMask.NameToLayer("Mirror");
                bool allHidden = player.GetComponentsInChildren<Renderer>(true).All(r => r.gameObject.layer == hidden);
                Check(allHidden && (origin.Camera.cullingMask & (1 << hidden)) == 0, "自分のアバター（頭・手）は自分のカメラに映らない");
            }
            Debug.Log($"[Scenario] info: 目の高さ（床から） {origin.Camera.transform.position.y - origin.transform.position.y:0.00} m");
            var flat = Vector3.ProjectOnPlane(origin.Camera.transform.position - Game.Track.Center, Vector3.up);
            Check(flat.magnitude < 0.5f, $"VR はコースの中心に立つ（中心から {flat.magnitude:0.00} m）");
            float foot = Game.Track.FootHeight(Game.CurrentCheckpoint, Game.Rules);
            Check(Mathf.Abs(origin.transform.position.y - foot) < 0.01f, $"今の床の高さが PC の足元に合う（床 {origin.transform.position.y:0.00} / 足元 {foot:0.00} / cp {Game.CurrentCheckpoint}）");

            int before = Game.CurrentCheckpoint;
            Game.SendDebugCommand(DebugCommand.NextCheckpoint);
            yield return new WaitForSeconds(0.5f);
            if (Game.CurrentCheckpoint == before) { Debug.Log("[Scenario] SKIP チェックポイントを進められない（このシーンにチェックポイントが無い）"); yield break; }
            foot = Game.Track.FootHeight(Game.CurrentCheckpoint, Game.Rules);
            Check(Mathf.Abs(origin.transform.position.y - foot) < 0.01f, $"チェックポイント更新後も床が PC の足元に合う（床 {origin.transform.position.y:0.00} / 足元 {foot:0.00} / cp {Game.CurrentCheckpoint}）");
        }
    }
}
