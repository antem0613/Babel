using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// コース全体の配置（スポーン、チェックポイント、VR の立ち位置、ゴール）。
    ///
    /// 区間 s は「チェックポイント s-1（s=0 はスポーン）からチェックポイント s まで」。
    /// VR は区間 s の間 <c>stations[s]</c> に立ち、その配置範囲に道を置く。
    /// エンドレスで事前配置を使い切ったら、同じ計算で全クライアントが同じ位置に次を生成する。
    /// </summary>
    public class CourseTrack : MonoBehaviour
    {
        public static CourseTrack Instance { get; private set; }

        public Transform pcSpawn;
        public List<Checkpoint> checkpoints = new();
        [Tooltip("区間ごとの VR の立ち位置。要素数はチェックポイント数 + 1 が基本。足りなければ最後のものを使う。")]
        public List<VRStation> stations = new();
        public Goal goal;

        [Header("Endless generation")]
        [Tooltip("生成するチェックポイントの見た目の元。未設定なら最後のチェックポイントを複製する。")]
        public Checkpoint endlessCheckpointTemplate;
        [Tooltip("生成区間の配置範囲の大きさ（横, 縦の余白, 奥行きの余白）")]
        public Vector3 endlessVolumePadding = new Vector3(16f, 10f, 10f);
        [Tooltip("生成区間で VR が立つ位置の横方向の距離")]
        public float endlessStationSideOffset = 10f;
        public float endlessStationHeightOffset = 4f;

        readonly Dictionary<int, Checkpoint> m_GeneratedCheckpoints = new();
        readonly Dictionary<int, VRStation> m_GeneratedStations = new();

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < checkpoints.Count; i++)
                if (checkpoints[i] != null) checkpoints[i].Index = i;
            if (goal != null) goal.Index = -1;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// PC プレイヤーが立つ足元の高さ。lastCheckpoint = -1 ならスポーン地点、それ以外はそのチェックポイントの復帰位置。
        /// </summary>
        public float FootHeight(int lastCheckpoint, GameRules rules)
        {
            if (lastCheckpoint >= 0)
            {
                var cp = GetCheckpoint(lastCheckpoint, rules);
                if (cp != null) return (cp.respawnPoint != null ? cp.respawnPoint : cp.transform).position.y;
            }
            return SpawnHeight;
        }

        public float SpawnHeight => pcSpawn != null ? pcSpawn.position.y : 0f;

        public Pose SpawnPose => pcSpawn != null
            ? new Pose(pcSpawn.position + Vector3.up * 0.1f, Quaternion.Euler(0f, pcSpawn.eulerAngles.y, 0f))
            : new Pose(Vector3.up, Quaternion.identity);

        /// <summary>ストーリーでクリアに必要なチェックポイント数。</summary>
        public int StoryCheckpointCount(GameRules rules)
        {
            int n = checkpoints.Count;
            return rules != null ? Mathf.Clamp(rules.checkpointsToClear, 0, n) : n;
        }

        /// <summary>復帰位置。lastCheckpoint = -1 ならスポーン。</summary>
        public Pose RespawnPose(int lastCheckpoint, GameRules rules)
        {
            if (lastCheckpoint < 0) return SpawnPose;
            var cp = GetCheckpoint(lastCheckpoint, rules);
            return cp != null ? cp.RespawnPose : SpawnPose;
        }

        public Checkpoint GetCheckpoint(int index, GameRules rules)
        {
            if (index < 0) return null;
            if (index < checkpoints.Count) return checkpoints[index];
            if (rules == null || rules.mode != GameMode.Endless) return null;
            return GetOrGenerateCheckpoint(index, rules);
        }

        public VRStation GetStation(int section, GameRules rules)
        {
            if (section < 0) section = 0;
            if (section < stations.Count) return stations[section];
            if (rules != null && rules.mode == GameMode.Endless && section > checkpoints.Count - 1 && checkpoints.Count > 0)
                return GetOrGenerateStation(section, rules);
            return stations.Count > 0 ? stations[stations.Count - 1] : null;
        }

        // ---- エンドレス用の生成（決定的） ----

        Vector3 CheckpointPosition(int index, GameRules rules)
        {
            if (index < checkpoints.Count) return checkpoints[index].transform.position;
            if (index < 0) return SpawnPose.position;
            var prev = CheckpointPosition(index - 1, rules);
            return prev + Direction(index) * rules.endlessHorizontal + Vector3.up * rules.endlessRise;
        }

        static Vector3 Direction(int index) => Quaternion.Euler(0f, 72f * index, 0f) * Vector3.forward;

        Checkpoint GetOrGenerateCheckpoint(int index, GameRules rules)
        {
            if (m_GeneratedCheckpoints.TryGetValue(index, out var cp) && cp != null) return cp;

            var template = endlessCheckpointTemplate != null ? endlessCheckpointTemplate
                : checkpoints.Count > 0 ? checkpoints[checkpoints.Count - 1] : null;
            if (template == null) return null;

            var pos = CheckpointPosition(index, rules);
            var rot = Quaternion.LookRotation(Direction(index), Vector3.up);
            cp = Instantiate(template, pos, rot, transform);
            cp.name = $"Checkpoint (generated {index})";
            cp.Index = index;
            m_GeneratedCheckpoints[index] = cp;
            return cp;
        }

        VRStation GetOrGenerateStation(int section, GameRules rules)
        {
            if (m_GeneratedStations.TryGetValue(section, out var st) && st != null) return st;

            var from = CheckpointPosition(section - 1, rules);
            var to = CheckpointPosition(section, rules);
            var flat = Vector3.ProjectOnPlane(to - from, Vector3.up);
            var dir = flat.sqrMagnitude > 0.01f ? flat.normalized : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, dir);
            var mid = (from + to) * 0.5f;

            var stationGo = new GameObject($"VRStation (generated {section})");
            stationGo.transform.SetParent(transform, false);
            stationGo.transform.position = mid + side * endlessStationSideOffset + Vector3.up * endlessStationHeightOffset;
            var look = Vector3.ProjectOnPlane(mid - stationGo.transform.position, Vector3.up);
            stationGo.transform.rotation = Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look : dir, Vector3.up);
            st = stationGo.AddComponent<VRStation>();

            var volumeGo = new GameObject("PlacementVolume");
            volumeGo.transform.SetParent(transform, false);
            volumeGo.transform.SetPositionAndRotation(mid, Quaternion.LookRotation(dir, Vector3.up));
            var box = volumeGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            float length = flat.magnitude + endlessVolumePadding.z;
            float height = Mathf.Abs(to.y - from.y) + endlessVolumePadding.y;
            box.size = new Vector3(endlessVolumePadding.x, height, length);
            box.center = Vector3.zero;
            st.placementVolume = box;

            m_GeneratedStations[section] = st;
            return st;
        }
    }
}
