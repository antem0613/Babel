using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>ストーリーモードのゴール。最後のチェックポイントを通過したあとだけ有効。</summary>
    public class Goal : Checkpoint
    {
        [Tooltip("ゴールが有効になったら表示するもの（任意）")]
        public GameObject activeVisual;

        protected override void Update()
        {
            var gm = BabelGameManager.Instance;
            bool active = gm != null && gm.IsSpawned && gm.IsGoalActive;
            if (activeVisual != null && activeVisual.activeSelf != active) activeVisual.SetActive(active);
            base.Update();
        }

        protected override bool IsNextTarget(BabelGameManager gm) => gm.State == GameState.Playing && gm.IsGoalActive;

        protected override void OnReached(BabelGameManager gm) => gm.ReportGoal();
    }
}
