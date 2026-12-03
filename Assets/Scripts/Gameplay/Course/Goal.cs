using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>通常モードのゴール。最後のチェックポイントを通過したあとだけ有効。</summary>
    public class Goal : Checkpoint
    {
        [Tooltip("ゴールが有効になったら表示するもの（任意）")]
        public GameObject activeVisual;

        protected override void Update()
        {
            var gm = GameManager.Instance;
            bool active = gm != null && gm.IsSpawned && gm.IsGoalActive;
            if (activeVisual != null && activeVisual.activeSelf != active) activeVisual.SetActive(active);
            base.Update();
        }

        protected override bool IsNextTarget(GameManager gm) => gm.State == GameState.Playing && gm.IsGoalActive;

        protected override Visibility GetVisibility(GameManager gm) =>
            gm.IsGoalActive || gm.State == GameState.Cleared ? Visibility.Next : Visibility.Ahead;

        protected override void OnReached(GameManager gm) => gm.ReportGoal();
    }
}
