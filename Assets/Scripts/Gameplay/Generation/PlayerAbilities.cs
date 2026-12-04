using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 道を作るときに前提にする PC の能力。形の生成と「渡れるか」の確認に使う。
    /// どの端末でも同じ形になるよう、実行中の PC の設定ではなくこのアセットの値を使う
    /// （ビルダーが PC Game Rig の設定から写す）。
    /// </summary>
    [CreateAssetMenu(menuName = "Babel/Player Abilities", fileName = "PlayerAbilities")]
    public class PlayerAbilities : ScriptableObject
    {
        public float walkSpeed = 3f;
        public float runSpeed = 5.5f;
        public float jumpSpeed = 7f;
        public float gravity = 15f;
        [Tooltip("歩いて上れる段差（m）")]
        public float stepOffset = 0.3f;
        public float standHeight = 1.8f;
        [Tooltip("しゃがんだときの高さ（m）")]
        public float crouchHeight = 0.9f;
        [Tooltip("判定に持たせる余裕（割合）。ぎりぎり届く形は作らない")]
        [Range(0f, 0.5f)] public float margin = 0.15f;

        /// <summary>ジャンプで上がる高さ（m）。</summary>
        public float JumpHeight => jumpSpeed * jumpSpeed / (2f * gravity);
        /// <summary>同じ高さに着地するまでの空中の時間（秒）。</summary>
        public float AirTime => 2f * jumpSpeed / gravity;
        /// <summary>歩いてジャンプで越えられる隙間（m）。</summary>
        public float WalkJumpDistance => walkSpeed * AirTime;
        /// <summary>走ってジャンプで越えられる隙間（m）。</summary>
        public float RunJumpDistance => runSpeed * AirTime;

        /// <summary>
        /// 1 か所の移り方を確かめる。渡れなければ false。走り・ジャンプ・しゃがみが要るかを metrics に足す。
        /// </summary>
        public bool Check(Transition t, ref PieceMetrics metrics, out string reason)
        {
            reason = null;
            float keep = 1f - margin;
            if (t.headroom < crouchHeight + 0.1f) { reason = $"天井が低すぎる（{t.headroom:0.00}m）"; return false; }
            if (t.headroom < standHeight + 0.1f) metrics.needsCrouch = true;

            bool jump = false;
            if (t.rise > stepOffset)
            {
                if (t.rise > JumpHeight * keep) { reason = $"段差が高すぎる（{t.rise:0.00}m）"; return false; }
                jump = true;
            }
            if (t.gap > 0.05f)
            {
                jump = true;
                if (t.gap > RunJumpDistance * keep) { reason = $"隙間が広すぎる（{t.gap:0.00}m）"; return false; }
                if (t.gap > WalkJumpDistance * keep) metrics.needsRun = true;
            }
            if (jump && t.headroom < standHeight + JumpHeight) { reason = "ジャンプが要るのに天井が低い"; return false; }
            metrics.needsJump |= jump;
            metrics.maxGap = Mathf.Max(metrics.maxGap, t.gap);
            metrics.maxStep = Mathf.Max(metrics.maxStep, t.rise);
            return true;
        }
    }
}
