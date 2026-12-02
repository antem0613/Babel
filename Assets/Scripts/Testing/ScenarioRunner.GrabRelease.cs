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
            var station = Game.CurrentStation;
            if (origin == null || station == null || station.placementVolume == null) { Check(false, "VR ロールで配置範囲のあるシーン（T02）で実行"); yield break; }
            yield return EnsureItems();
            yield return new WaitForSeconds(0.5f);

            var inv = VRInventory.Instance;
            var registry = PlacedPieceRegistry.Instance;
            var placer = origin.GetComponent<VRPathPlacer>();
            var interactor = origin.GetComponentsInChildren<NearFarInteractor>().FirstOrDefault(n => n.transform.parent.name.Contains("Right"));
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

            IEnumerator Grab()
            {
                hand.position = capsule.position;
                yield return new WaitForSeconds(0.2f);
                select.QueueManualState(true, 1f);
                yield return new WaitForSeconds(0.2f);
            }
            IEnumerator Release()
            {
                select.QueueManualState(false, 0f);
                yield return new WaitForSeconds(0.5f);
            }
            void AimAt(Vector3 point)
            {
                // 頭の前・上から狙う（カプセルから離れた位置）
                var head = origin.Camera.transform;
                hand.position = head.position + head.forward * 0.4f + Vector3.up * 0.1f;
                var ray = interactor.curveOrigin != null ? interactor.curveOrigin : hand;
                hand.rotation = Quaternion.FromToRotation(ray.forward, point - ray.position) * hand.rotation;
            }

            // --- 戻す ---
            int countBefore = inv.Count, piecesBefore = registry.Count;
            yield return Grab();
            Check(placer.IsActive && placer.ActiveSlot == slot, "手を当ててグリップするとカプセルを掴める");
            Check(Miniature() != null && !Miniature().activeSelf, "掴んだ直後からカプセルの中身が見えない");
            AimAt(station.placementVolume.bounds.center);
            yield return new WaitForSeconds(0.2f);
            Check(!Miniature().activeSelf, "手を動かしている間もカプセルの中身が見えない");
            Check(Ghost() != null && Ghost().activeSelf && !placer.IsReturning, "手をカプセルから離すとプレビューが出る");
            hand.position = capsule.position;
            yield return new WaitForSeconds(0.2f);
            Check(placer.IsReturning && Miniature().activeSelf && !Ghost().activeSelf, "手をカプセルに戻すと中身が見え、プレビューが消える");
            yield return Release();
            Check(!placer.IsActive && inv.Count == countBefore && registry.Count == piecesBefore, $"カプセルで離すと置かずに戻る（{inv.Count}/{countBefore}, {registry.Count}/{piecesBefore}）");
            Check(Miniature() != null && Miniature().activeSelf, "戻したあとカプセルの中身が見える");

            // --- 置く ---
            yield return Grab();
            var center = station.placementVolume.bounds.center;
            AimAt(center);
            yield return new WaitForSeconds(0.3f);
            Debug.Log($"[Scenario] info: 離す直前 判定 {placer.LastResult} プレビュー {(Ghost() != null ? Ghost().transform.position.ToString() : "-")}");
            var result = placer.LastResult;
            yield return Release();
            if (result == PlacementResult.Ok)
                Check(!placer.IsActive && registry.Count == piecesBefore + 1 && inv.Count == countBefore - 1, $"配置範囲で離すと道が置かれる（{registry.Count}/{piecesBefore + 1}）");
            else
                Check(false, $"狙った場所に置けない判定だった（{result}）");

            select.inputSourceMode = mode;
            foreach (var mb in hand.GetComponents<MonoBehaviour>())
                if (mb.GetType().Name.Contains("TrackedPoseDriver")) mb.enabled = true;
        }
    }
}
