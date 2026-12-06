using System.Collections;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Babel.Testing
{
    /// <summary>PC のピン（pc-ping、T01 で実行する）。マウスの中ボタンは疑似の入力で押す。</summary>
    public partial class ScenarioRunner
    {
        IEnumerator PCPing()
        {
            var ping = PCPingController.Local;
            if (ping == null || PC == null || PC.TargetCamera == null) { Check(false, "ピンのコンポーネントかカメラが無い"); yield break; }
            var cam = PC.TargetCamera.transform;
            foreach (var p in ping.Pins.ToList()) Destroy(p.gameObject);
            yield return null;

            // レイの先: 下へ向ければ床に当たり、自分の体には当たらない
            bool hitDown = ping.FindTarget(new Ray(cam.position, Vector3.down), out var downPoint, out var downNormal);
            Check(hitDown && downPoint.y < PC.transform.position.y + 0.2f, $"下へ向けると足元の床に当たる（自分の体には当たらない）（{hitDown} {downPoint}）");
            Check(Vector3.Dot(downNormal, Vector3.up) > 0.5f, "床の面の向きが上");

            // 何にも当たらなければ届く限界の点
            bool hitUp = ping.FindTarget(new Ray(cam.position, Vector3.up), out var upPoint, out _);
            Check(!hitUp && Mathf.Abs(Vector3.Distance(cam.position, upPoint) - ping.MaxDistance) < 0.01f,
                $"空へ向けると、レイの限界（{ping.MaxDistance} m）の点になる（{hitUp} {Vector3.Distance(cam.position, upPoint):0.00}）");

            // マウスの中ボタンでカメラの中央の先に立つ
            bool expectedHit = ping.FindTarget(new Ray(cam.position, cam.forward), out var expected, out _);
            Vector3 placedAt = default;
            bool placed = false;
            System.Action<Vector3, bool> onPlaced = (pos, _) => { placedAt = pos; placed = true; };
            ping.PinPlaced += onPlaced;
            var mouse = Mouse.current;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Middle));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return WaitUntil(() => placed, 3f);
            ping.PinPlaced -= onPlaced;
            Check(placed, "中クリックでピンが立つ");
            Check(placed && Vector3.Distance(placedAt, expected) < 0.05f, $"ピンはカメラの中央のレイの先（{(expectedHit ? "当たった点" : "限界の点")}）に立つ（{placedAt} / {expected}）");
            var marker = ping.Pins.LastOrDefault();
            Check(marker != null && marker.GetComponentsInChildren<Collider>().Length == 0, "ピンは当たり判定を持たない");
            Check(marker != null && marker.GetComponentsInChildren<Renderer>().Any(r => r.enabled), "ピンが見える");

            // 立てすぎたら古いものから消える
            yield return new WaitForSeconds(0.1f);
            for (int i = 0; i < 4; i++) ping.PlaceLocal(downPoint + Vector3.right * i, Vector3.up, true);
            yield return null;
            Check(ping.Pins.Count == 3, $"同時に出せるのは 3 本まで（{ping.Pins.Count}）");

            // 時間で消える
            yield return new WaitForSeconds(ping.Lifetime + 0.5f);
            Check(ping.Pins.Count == 0 && !FindObjectsByType<PingMarker>(FindObjectsSortMode.None).Any(), "時間が経つと消える");
        }
    }
}
