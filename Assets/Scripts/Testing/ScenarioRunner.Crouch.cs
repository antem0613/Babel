using System.Collections;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>PC のしゃがみ。平らな地面があるシーン（T01 / T06）で実行する。</summary>
    public partial class ScenarioRunner
    {
        IEnumerator PCCrouch()
        {
            if (PC == null) { Check(false, "PC がいない"); yield break; }
            var spawn = Game.Track.SpawnPose.position;
            var cc = PC.CharacterController;
            float standHeight = cc.height;

            // 速さ: しゃがむと歩きの 0.8 倍、走れない
            yield return TeleportAndSettle(spawn, 0f);
            PC.debugForceCrouch = true;
            yield return new WaitForSeconds(0.3f);
            Check(PC.IsCrouching && Mathf.Abs(cc.height - standHeight * 0.5f) < 0.05f, $"しゃがむと当たり判定の高さが約半分になる（{cc.height:0.00} / {standHeight:0.00}m）");
            Check(Mathf.Abs(PC.transform.position.y - spawn.y) < 0.1f, "しゃがんでも足元の高さは変わらない");
            var p0 = PC.transform.position;
            PC.SetMoveInput(new Vector2(0, 1));
            PC.debugForceRun = true;
            yield return new WaitForSeconds(1f);
            PC.SetMoveInput(Vector2.zero);
            PC.debugForceRun = false;
            float crouchWalk = Vector3.Distance(p0, PC.transform.position);
            Check(Mathf.Abs(crouchWalk - PC.WalkSpeed * 0.8f) < 0.3f, $"しゃがんでいる間は歩きの 0.8 倍の速さ（Shift を押しても走れない）（1 秒で {crouchWalk:0.0}m）");
            PC.debugForceCrouch = false;
            yield return new WaitForSeconds(0.3f);
            Check(!PC.IsCrouching && Mathf.Abs(cc.height - standHeight) < 0.01f, "離すと立ち上がる");

            // 低い天井（下端 1.1m）: 立ったままではくぐれず、しゃがむとくぐれる。下にいる間は離しても立てない
            yield return TeleportAndSettle(spawn, 0f);
            var start = PC.transform.position;
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = "Test Low Ceiling";
            beam.transform.position = start + new Vector3(0, 1.1f + 0.5f, 2.5f);
            beam.transform.localScale = new Vector3(4f, 1f, 2f);
            yield return null;

            PC.SetMoveInput(new Vector2(0, 1));
            yield return new WaitForSeconds(1.5f);
            PC.SetMoveInput(Vector2.zero);
            float standingReach = PC.transform.position.z - start.z;
            Check(standingReach < 1.5f, $"立ったままでは低い天井の下へ進めない（{standingReach:0.0}m で止まる）");

            PC.debugForceCrouch = true;
            yield return new WaitForSeconds(0.2f);
            PC.SetMoveInput(new Vector2(0, 1));
            for (float t = 0; t < 2f && PC.transform.position.z < start.z + 2.5f; t += Time.deltaTime) yield return null;
            PC.SetMoveInput(Vector2.zero);
            Check(PC.transform.position.z > start.z + 2.2f, $"しゃがむと低い天井の下をくぐれる（{PC.transform.position.z - start.z:0.0}m）");
            PC.debugForceCrouch = false;
            yield return new WaitForSeconds(0.3f);
            Check(PC.IsCrouching, "天井の下では Ctrl を離しても立ち上がれない");
            PC.SetMoveInput(new Vector2(0, 1));
            for (float t = 0; t < 2f && PC.IsCrouching; t += Time.deltaTime) yield return null;
            PC.SetMoveInput(Vector2.zero);
            Check(!PC.IsCrouching && PC.transform.position.z > start.z + 3.5f, "天井の下を抜けると立ち上がる");

            Object.Destroy(beam);
            yield return BackToSpawn();
        }
    }
}
