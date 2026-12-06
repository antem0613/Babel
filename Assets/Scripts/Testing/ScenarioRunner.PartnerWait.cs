using System.Collections;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    public partial class ScenarioRunner
    {
        /// <summary>
        /// ゲーム中に相手の接続が切れたときの待ち方（1 人のシーンで、相手がいない状態を作って確かめる）。
        /// 止まっている間は時間・せり上がる床・配置が進まず、しばらくすると残った人に戻るか聞き、
        /// 相手がそろったら止まる前の続きから再開する。
        /// </summary>
        IEnumerator PartnerWait()
        {
            if (Game.Mode != GameMode.Normal || RisingFloor.Instance == null) { Check(false, "通常モードでせり上がる床のあるシーン（T04）で実行"); yield break; }
            bool required = Game.RequireBothRoles;
            float askDelay = Game.PartnerAskDelay;
            try
            {
                Game.SendDebugCommand(DebugCommand.Restart);
                yield return new WaitForSeconds(0.5f);
                Game.SendDebugCommand(DebugCommand.RaiseFloor);
                yield return new WaitForSeconds(0.5f);
                Check(Game.State == GameState.Playing && !Game.IsPartnerAway, "ふだんは止まっていない");

                // 相手（VR）がいない状態にする
                Game.PartnerAskDelay = 2f;
                Game.RequireBothRoles = true;
                yield return WaitUntil(() => Game.IsPartnerAway, 3f);
                Check(Game.IsPartnerAway && Game.AwayRole == PlayerRole.VR, $"相手がいなくなると止まって待つ（待っているロール: {Game.AwayRole}）");
                Check(Game.State == GameState.Playing, "待機画面へは戻らない（そのままの状態で待つ）");

                // 入れるのは、待っているロールの人だけ（抜けた人の ID が分かっていれば、その本人だけ）
                Check(!Game.IsReservedFor(PlayerIdentity.Current, PlayerRole.PC), "待っている間、待っていないロールの人は入れない");
                Check(Game.IsReservedFor("someone", PlayerRole.VR) == string.IsNullOrEmpty(Game.AwayKey),
                    $"抜けた人の ID が分からなければロールだけで判断する（ID: '{Game.AwayKey}'）");

                double elapsed = Game.ElapsedSeconds;
                float floor = RisingFloor.Instance.Height;
                Check(PCInputRouter.ActionsBlocked, "待っている間は PC を動かせない");
                Check(!Game.IsAskingToLeave, "すぐには戻るかを聞かない");

                int answered = -1;
                System.Action<PlacementResult> onAnswer = r => answered = (int)r;
                VRInventory.Instance.RequestAnswered += onAnswer;
                yield return EnsureItems();
                int before = PlacedPieceRegistry.Instance.Count;
                RequestPlace(FirstPathSlot(), FreeSpot(), 0);
                yield return new WaitForSeconds(0.4f);
                VRInventory.Instance.RequestAnswered -= onAnswer;
                Check(PlacedPieceRegistry.Instance.Count == before && answered == (int)PlacementResult.NotPlaying,
                    $"待っている間は道を置けない（{(PlacementResult)answered}）");

                yield return WaitUntil(() => Game.IsAskingToLeave, 4f);
                Check(Game.IsAskingToLeave, $"しばらくすると、残った人に待機画面へ戻るかを聞く（{Game.PartnerAwaySeconds:0.0} 秒）");
                Check(System.Math.Abs(Game.ElapsedSeconds - elapsed) < 0.01 && Mathf.Abs(RisingFloor.Instance.Height - floor) < 0.01f,
                    $"待っている間は時間もせり上がる床も止まる（{elapsed:0.00}→{Game.ElapsedSeconds:0.00} 秒 / 床 {floor:0.00}→{RisingFloor.Instance.Height:0.00}）");
                Game.KeepWaiting();
                Check(!Game.IsAskingToLeave, "「待ち続ける」で聞くのをやめる");
                yield return WaitUntil(() => Game.IsAskingToLeave, 4f);
                Check(Game.IsAskingToLeave, "しばらくたつと、また聞く");
                Check(Game.State == GameState.Playing, "聞かれても、選ぶまでは待ち続ける");

                // 相手がそろった（ここでは両方そろわなくてよい設定に戻す）ら、止まる前の続きから
                Game.RequireBothRoles = false;
                yield return WaitUntil(() => !Game.IsPartnerAway, 2f);
                Check(!Game.IsPartnerAway && !PCInputRouter.ActionsBlocked && !Game.IsAskingToLeave, "相手がそろうと再開し、また動ける");
                Check(Game.ElapsedSeconds - elapsed < 1.0, $"止まっていた時間はタイムに入らない（{elapsed:0.0}→{Game.ElapsedSeconds:0.0} 秒）");
                Check(RisingFloor.Instance.Height - floor < 1.0f, $"せり上がる床は止まる前の高さから続ける（{floor:0.0}→{RisingFloor.Instance.Height:0.0}）");
            }
            finally
            {
                Game.RequireBothRoles = required;
                Game.PartnerAskDelay = askDelay;
            }
            yield return new WaitForSeconds(0.3f);
        }
    }
}
