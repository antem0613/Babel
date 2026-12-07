using System.Collections;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>しゃがみが要る道（ID 38〜44）のシナリオ。T06 で実行する。</summary>
    public partial class ScenarioRunner
    {
        /// <summary>pos に置いて seconds 秒待ち、その間に弾かれたか（knock の LastHitTime が変わったか）を返す。</summary>
        IEnumerator StayAndWatch(PCKnockback[] knocks, Vector3 pos, float yaw, bool crouch, float seconds, System.Action<bool> hit)
        {
            PC.debugForceCrouch = crouch;
            // しゃがみ（当たり判定の高さ）が反映されてから置く
            yield return null;
            yield return null;
            var before = new float[knocks.Length];
            for (int i = 0; i < knocks.Length; i++) before[i] = knocks[i].LastHitTime;
            PC.Teleport(pos, Quaternion.Euler(0, yaw, 0));
            bool any = false;
            float minGap = float.MaxValue, minFeet = float.MaxValue;
            for (float t = 0; t < seconds && !any; t += Time.deltaTime)
            {
                for (int i = 0; i < knocks.Length; i++) any |= knocks[i].LastHitTime != before[i];
                var b = PC.CharacterController.bounds;
                foreach (var k in knocks)
                {
                    var kb = new Bounds(k.transform.TransformPoint(k.center), Vector3.Scale(k.size, k.transform.lossyScale));
                    minGap = Mathf.Min(minGap, kb.min.y - b.max.y);
                }
                minFeet = Mathf.Min(minFeet, PC.transform.position.y);
                yield return null;
            }
            Debug.Log($"[Scenario] info: 判定の箱の下端と頭の差 最小 {minGap:0.00}m / 足元 最小 {minFeet:0.00} / しゃがみ {PC.IsCrouching} / 弾かれた {any}");
            PC.debugForceCrouch = false;
            hit(any);
        }

        IEnumerator CrouchPieces()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            var tunnel = FindPiece("LowTunnel");
            var bars = FindPiece("SpinBars");
            var press = FindPiece("PressCeiling");
            var shutter = FindPiece("Shutter");
            var sensors = FindPiece("SensorHall");
            var crawl = FindPiece("Crawlway");
            var wind = FindPiece("WindCrouch");
            if (tunnel == null || bars == null || press == null || shutter == null || sensors == null || crawl == null || wind == null)
            { Check(false, "しゃがみの道が無い（T06 で実行）"); yield break; }
            yield return ReleaseColors();
            bool hit = false;

            // ひくいトンネル: しゃがんで進め、中では立てない
            PC.debugForceCrouch = true;
            yield return TeleportAndSettle(tunnel.TransformPoint(new Vector3(0, 0.55f, -2.5f)), tunnel.eulerAngles.y);
            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(1.2f);
            PC.SetMoveInput(Vector2.zero);
            PC.debugForceCrouch = false;
            yield return new WaitForSeconds(0.3f);
            float inside = tunnel.InverseTransformPoint(PC.transform.position).z;
            Check(inside > -0.5f && PC.IsCrouching, $"ひくいトンネルはしゃがんで進め、中では立てない（{inside + 2.5f:0.0}m 進んだ）");
            yield return BackToSpawn();

            // まわるバー: 低いバーはしゃがんでもかわせない（ジャンプで越える）、高いバーはしゃがめばかわせる
            var low = bars.Find("RotorLow").GetComponent<PCKnockback>();
            var high = bars.Find("RotorHigh").GetComponent<PCKnockback>();
            var lowSpot = bars.TransformPoint(new Vector3(0.7f, 0.55f, -1.75f));
            var highSpot = bars.TransformPoint(new Vector3(0.7f, 0.55f, 1.75f));
            float period = 360f / Mathf.Abs(bars.GetComponent<RotatingPlatform>().degreesPerSecond);
            yield return StayAndWatch(new[] { high }, highSpot, 0, false, period, h => hit = h);
            Check(hit, "立ったままだと高いバーに弾き飛ばされる");
            yield return BackToSpawn();
            yield return StayAndWatch(new[] { high }, highSpot, 0, true, period, h => hit = h);
            Check(!hit, "しゃがめば高いバーの下をかわせる");
            yield return BackToSpawn();
            yield return StayAndWatch(new[] { low }, lowSpot, 0, true, period, h => hit = h);
            Check(hit, "低いバーはしゃがんでもかわせない（ジャンプで越える）");
            yield return BackToSpawn();

            // おりてくるてんじょう: 立ったままだと弾き出され、しゃがめば下で耐えられる
            var plate = press.Find("Ceiling1").GetComponent<PCKnockback>();
            var under = press.TransformPoint(new Vector3(0, 0.55f, 0));
            // 天井が一番上にあるときに入る（毎回同じ条件で確かめる）
            float topY = press.TransformPoint(new Vector3(0, 0.5f + 2.4f + 0.15f, 0)).y;
            for (float t = 0; t < 4f && plate.transform.position.y < topY - 0.05f; t += Time.deltaTime) yield return null;
            yield return StayAndWatch(new[] { plate }, under, press.eulerAngles.y, false, 3.2f, h => hit = h);
            yield return new WaitForSeconds(0.3f);
            yield return WaitGrounded(3f);
            float off = Mathf.Abs(press.InverseTransformPoint(PC.transform.position).x);
            Check(hit && off > 1.2f && PC.transform.position.y > press.position.y - 0.3f, $"立ったままだと下りてくる天井に横へ弾き出されて落ちる（横に {off:0.0}m / 足元 {PC.transform.position.y - press.position.y:0.0}m）");
            yield return BackToSpawn();
            for (float t = 0; t < 4f && plate.transform.position.y < topY - 0.05f; t += Time.deltaTime) yield return null;
            yield return StayAndWatch(new[] { plate }, under, press.eulerAngles.y, true, 3.2f, h => hit = h);
            Check(!hit, "しゃがめば天井が下りてきても耐えられる");
            // （しゃがみの確認も、天井が上にあるときに入る）
            yield return BackToSpawn();

            // シャッター: 閉まっている間は通れない（ぶつかっても弾かない）。赤で半分開き、しゃがんでくぐる。くぐっている途中で閉まると弾き戻される
            var door = shutter.Find("Door").GetComponent<PCKnockback>();
            var front = shutter.TransformPoint(new Vector3(0, 0.55f, -1.2f));
            float hitBefore = door.LastHitTime;
            yield return TeleportAndSettle(front, shutter.eulerAngles.y);
            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(1f);
            PC.SetMoveInput(Vector2.zero);
            Check(shutter.InverseTransformPoint(PC.transform.position).z < 0.3f && door.LastHitTime == hitBefore, "閉まったシャッターは通れず、ぶつかっても弾かれない");
            Hub.DebugSetHeld(C(shutter, ColorId.Red), true);
            yield return new WaitForSeconds(0.9f);
            yield return TeleportAndSettle(front, shutter.eulerAngles.y);
            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(1f);
            PC.SetMoveInput(Vector2.zero);
            Check(shutter.InverseTransformPoint(PC.transform.position).z < 0.3f, "半分開いても、立ったままではくぐれない");
            PC.debugForceCrouch = true;
            yield return TeleportAndSettle(front, shutter.eulerAngles.y);
            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(1.2f);
            PC.SetMoveInput(Vector2.zero);
            Check(shutter.InverseTransformPoint(PC.transform.position).z > 1f, "赤で半分開いたシャッターは、しゃがんでくぐれる");
            PC.Teleport(shutter.TransformPoint(new Vector3(0, 0.55f, 0.5f)), Quaternion.Euler(0, shutter.eulerAngles.y, 0));
            yield return new WaitForSeconds(0.2f);
            hitBefore = door.LastHitTime;
            Hub.DebugSetHeld(C(shutter, ColorId.Red), false);
            for (float t = 0; t < 1.5f && door.LastHitTime == hitBefore; t += Time.deltaTime) yield return null;
            PC.debugForceCrouch = false;
            Check(door.LastHitTime != hitBefore, "くぐっている途中で閉まると弾き戻される");
            yield return ReleaseColors();
            yield return BackToSpawn();

            // センサーのつうろ: 立ったまま高い帯に触れるとスタートへ戻される。しゃがめばくぐれる。青で高い帯が消える
            var beam0 = sensors.GetComponentsInChildren<Transform>(true).First(t => t.name == "HighBeam0");
            float trip = PCSensor.LastTripTime;
            PC.Teleport(beam0.position - Vector3.up * 1.3f + Vector3.up * 0.05f, Quaternion.Euler(0, sensors.eulerAngles.y, 0));
            yield return new WaitForSeconds(0.2f);
            Check(PCSensor.LastTripTime != trip && sensors.InverseTransformPoint(PC.transform.position).z < -3f, "立ったまま高い帯に触れるとスタートへ戻される");
            trip = PCSensor.LastTripTime;
            PC.debugForceCrouch = true;
            yield return new WaitForSeconds(0.2f);
            PC.Teleport(beam0.position - Vector3.up * 1.3f + Vector3.up * 0.05f, Quaternion.Euler(0, sensors.eulerAngles.y, 0));
            yield return new WaitForSeconds(0.3f);
            PC.debugForceCrouch = false;
            Check(PCSensor.LastTripTime == trip, "しゃがめば高い帯の下をくぐれる");
            var lowBeam = sensors.GetComponentsInChildren<Transform>(true).First(t => t.name == "LowBeam1");
            PC.debugForceCrouch = true;
            PC.Teleport(lowBeam.position - Vector3.up * 0.3f + Vector3.up * 0.05f, Quaternion.Euler(0, sensors.eulerAngles.y, 0));
            yield return new WaitForSeconds(0.3f);
            PC.debugForceCrouch = false;
            Check(PCSensor.LastTripTime != trip, "低い帯はしゃがんでも触れる（跳び越える）");
            Hub.DebugSetHeld(C(sensors, ColorId.Blue), true);
            yield return new WaitForSeconds(0.3f);
            Check(!beam0.gameObject.activeSelf && lowBeam.gameObject.activeSelf, "青を押している間は高い帯だけ消える");
            trip = PCSensor.LastTripTime;
            PC.Teleport(beam0.position - Vector3.up * 1.3f + Vector3.up * 0.05f, Quaternion.Euler(0, sensors.eulerAngles.y, 0));
            yield return new WaitForSeconds(0.3f);
            Check(PCSensor.LastTripTime == trip, "高い帯が消えていれば立ったまま通れる");
            yield return ReleaseColors();
            yield return BackToSpawn();

            // ぬけあなのちかみち: しゃがんで穴をくぐり、中のはしごで上へ
            PC.debugForceCrouch = true;
            yield return TeleportAndSettle(crawl.TransformPoint(new Vector3(0, 0.35f, -2.4f)), crawl.eulerAngles.y);
            PC.SetMoveInput(new Vector2(0, 1));
            for (float t = 0; t < 3f && crawl.InverseTransformPoint(PC.transform.position).z < -0.2f; t += Time.deltaTime) yield return null;
            PC.debugForceCrouch = false;
            for (float t = 0; t < 4f && PC.transform.position.y < crawl.position.y + 3.4f; t += Time.deltaTime) yield return null;
            yield return new WaitForSeconds(0.3f);
            PC.SetMoveInput(Vector2.zero);
            yield return WaitGrounded();
            float top = PC.transform.position.y - crawl.position.y;
            Check(top > 3.2f, $"しゃがんで穴をくぐり、はしごで上（3.3m）に出られる（{top:0.0}m）");
            yield return BackToSpawn();

            // ふせるかぜのみち: 立っていると流され、しゃがむと受ける風が半分になる
            var spot = wind.TransformPoint(new Vector3(0, 0.55f, 2f));
            PC.Teleport(spot, Quaternion.identity);
            yield return new WaitForSeconds(0.25f);
            float standDx = PC.transform.position.x - spot.x;
            PC.debugForceCrouch = true;
            yield return new WaitForSeconds(0.2f);
            PC.Teleport(spot, Quaternion.identity);
            yield return new WaitForSeconds(0.25f);
            float crouchDx = PC.transform.position.x - spot.x;
            Check(standDx < -0.8f && crouchDx > standDx * 0.65f && crouchDx < -0.2f, $"しゃがむと受ける風が半分ほどになる（0.25 秒で 立ち {standDx:0.00}m / しゃがみ {crouchDx:0.00}m）");
            // しゃがんで風上へ歩けば踏みとどまれる
            PC.Teleport(spot, Quaternion.LookRotation(wind.right));
            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(0.8f);
            PC.SetMoveInput(Vector2.zero);
            PC.debugForceCrouch = false;
            float holdDx = PC.transform.position.x - spot.x;
            Check(holdDx > -0.5f, $"しゃがんで風上へ歩けば踏みとどまれる（{holdDx:0.0}m）");
            yield return BackToSpawn();
        }
    }
}
