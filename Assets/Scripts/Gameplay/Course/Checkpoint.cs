using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// コース上のチェックポイント。PC のローカルキャラクターが範囲に入ったら権限者へ報告する。
    /// 番号は <see cref="CourseTrack"/> の並び順で決まる。
    /// </summary>
    public class Checkpoint : MonoBehaviour
    {
        [Tooltip("復帰位置。未設定ならこのオブジェクトの位置。")]
        public Transform respawnPoint;

        [Tooltip("判定範囲（ローカル）")]
        public Vector3 triggerCenter = new Vector3(0f, 1f, 0f);
        public Vector3 triggerSize = new Vector3(3f, 2f, 3f);

        [Tooltip("状態で色を変える見た目（任意）")]
        public Renderer indicator;

        [Tooltip("次の目標のときだけ見せるもの（目印・旗など）")]
        public GameObject[] markers;
        [Tooltip("通過済みか次の目標のときだけ出す足場。それより先のものは隠す（当たり判定も）")]
        public GameObject platform;

        public Color lockedColor = new Color(0.4f, 0.4f, 0.45f);
        public Color nextColor = new Color(1f, 0.85f, 0.2f);
        public Color passedColor = new Color(0.3f, 0.9f, 0.45f);

        public int Index { get; internal set; } = -1;

        MaterialPropertyBlock m_Block;
        int m_LastVisual = -2;
        float m_NextReportTime;

        public Pose RespawnPose
        {
            get
            {
                var t = respawnPoint != null ? respawnPoint : transform;
                return new Pose(t.position + Vector3.up * 0.1f, Quaternion.Euler(0f, t.eulerAngles.y, 0f));
            }
        }

        /// <summary>見え方の状態。</summary>
        protected enum Visibility { Passed, Next, Ahead }

        protected virtual Visibility GetVisibility(GameManager gm) =>
            gm.CurrentCheckpoint >= Index ? Visibility.Passed : gm.CurrentCheckpoint + 1 == Index ? Visibility.Next : Visibility.Ahead;

        protected virtual void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            UpdateVisibility(gm);
            if (!gm.IsSpawned) return;

            UpdateVisual(gm);

            var pc = PCPlayerController.Local;
            // 報告は結果が返るまで少し時間がかかるので、連打しないよう間隔を空ける
            if (pc != null && Time.time >= m_NextReportTime && IsNextTarget(gm) && Overlaps(pc.transform.position))
            {
                m_NextReportTime = Time.time + 0.5f;
                OnReached(gm);
            }
        }

        protected virtual bool IsNextTarget(GameManager gm) =>
            gm.State == GameState.Playing && gm.CurrentCheckpoint + 1 == Index;

        protected virtual void OnReached(GameManager gm) => gm.ReportCheckpoint(Index);

        public bool Overlaps(Vector3 worldPoint)
        {
            var local = transform.InverseTransformPoint(worldPoint) - triggerCenter;
            var half = triggerSize * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>目印は次の目標だけ、足場は通過済みと次の目標だけに出す（その先は見せない）。</summary>
        void UpdateVisibility(GameManager gm)
        {
            var v = GetVisibility(gm);
            if (markers != null)
                foreach (var m in markers)
                    if (m != null && m.activeSelf != (v == Visibility.Next)) m.SetActive(v == Visibility.Next);
            if (platform != null && platform.activeSelf != (v != Visibility.Ahead)) platform.SetActive(v != Visibility.Ahead);
        }

        void UpdateVisual(GameManager gm)
        {
            if (indicator == null || Index < 0) return;
            int state = gm.CurrentCheckpoint >= Index ? 1 : (gm.CurrentCheckpoint + 1 == Index ? 0 : -1);
            if (state == m_LastVisual) return;
            m_LastVisual = state;
            var c = state == 1 ? passedColor : state == 0 ? nextColor : lockedColor;
            m_Block ??= new MaterialPropertyBlock();
            indicator.GetPropertyBlock(m_Block);
            m_Block.SetColor("_BaseColor", c);
            m_Block.SetColor("_Color", c);
            indicator.SetPropertyBlock(m_Block);
        }

        void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(triggerCenter, triggerSize);
        }
    }
}
