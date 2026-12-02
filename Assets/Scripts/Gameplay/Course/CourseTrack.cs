using System.Collections.Generic;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// コース全体の配置（スポーン、チェックポイント、ゴール）。
    ///
    /// VR プレイヤーはコースの中心（この Transform の位置）に立ち、PC プレイヤーはそのまわりをらせん状に回りながら登る。
    /// らせんの半径は VR プレイヤーが腕を伸ばした長さ、1 周で登る高さは VR プレイヤーの目線の高さ
    /// （<see cref="GameRules.SpiralRadius"/> / <see cref="GameRules.SpiralRisePerTurn"/>）。
    /// <see cref="spiralLayout"/> がオンなら、起動時にスポーン・チェックポイント・ゴールをらせん上に並べ直す
    /// （大きさや半径を調整してもコースが合う）。
    ///
    /// 区間 s は「チェックポイント s-1（s=0 はスポーン）からチェックポイント s まで」。
    /// エンドレスで事前配置を使い切ったら、同じらせんの続きに全クライアントが同じ位置で次を生成する。
    /// </summary>
    public class CourseTrack : MonoBehaviour
    {
        public static CourseTrack Instance { get; private set; }

        public Transform pcSpawn;
        public List<Checkpoint> checkpoints = new();
        public Goal goal;

        [Tooltip("起動時にスポーン・チェックポイント・ゴールを、中心（この位置）のまわりのらせん上に並べ直す。" +
                 "オフならシーンに置いた位置のまま（機能テスト用の展示場など）")]
        public bool spiralLayout = true;
        [Tooltip("スポーンの向き（中心から見た角度、度）。0 で +X 方向")]
        public float startAngle = 0f;

        [Header("Endless generation")]
        [Tooltip("生成するチェックポイントの見た目の元。未設定なら最後のチェックポイントを複製する。")]
        public Checkpoint endlessCheckpointTemplate;

        readonly Dictionary<int, Checkpoint> m_GeneratedCheckpoints = new();
        static GameRules s_DefaultRules;

        void Awake()
        {
            Instance = this;
            for (int i = 0; i < checkpoints.Count; i++)
                if (checkpoints[i] != null) checkpoints[i].Index = i;
            if (goal != null) goal.Index = -1;
            if (spiralLayout) ApplySpiralLayout(Rules);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>このコースのルール。GameManager の Awake より先に呼ばれてもよいよう、シーンから探す。</summary>
        GameRules Rules
        {
            get
            {
                var gm = GameManager.Instance != null ? GameManager.Instance : FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
                return gm != null && gm.Rules != null ? gm.Rules : s_DefaultRules ??= new GameRules();
            }
        }

        // ---- らせん ----

        /// <summary>VR プレイヤーが立つ中心（水平位置）。高さはスポーンの高さ。</summary>
        public Vector3 Center => transform.position;

        /// <summary>スポーンから angle 度回った位置のらせん上の点（PC の足元）。</summary>
        public Vector3 SpiralPoint(float angle, GameRules rules)
        {
            rules ??= Rules;
            float a = (startAngle + angle) * Mathf.Deg2Rad;
            var offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rules.SpiralRadius;
            return Center + offset + Vector3.up * (angle / 360f * rules.SpiralRisePerTurn);
        }

        /// <summary>らせんの進む向き（その点での接線）。</summary>
        public Vector3 SpiralForward(float angle)
        {
            float a = (startAngle + angle) * Mathf.Deg2Rad;
            // 角度が増える向き（上から見て反時計回り）
            return new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        /// <summary>チェックポイント index（-1 = スポーン）の、らせん上の角度。</summary>
        static float CheckpointAngle(int index, GameRules rules) => (index + 1) * rules.checkpointAngle;

        /// <summary>区間 section の途中（t = 0 で始点、1 で終点）のらせん上の点。</summary>
        public Vector3 SectionPoint(int section, float t, GameRules rules)
        {
            rules ??= Rules;
            return SpiralPoint(Mathf.Lerp(CheckpointAngle(section - 1, rules), CheckpointAngle(section, rules), t), rules);
        }

        /// <summary>スポーン・チェックポイント・ゴールをらせん上に並べる（起動時。エディタでコースを作るときにも使う）。</summary>
        public void ApplySpiralLayout(GameRules rules)
        {
            if (pcSpawn != null)
                pcSpawn.SetPositionAndRotation(SpiralPoint(0f, rules), Quaternion.LookRotation(SpiralForward(0f), Vector3.up));
            for (int i = 0; i < checkpoints.Count; i++)
                if (checkpoints[i] != null) Place(checkpoints[i].transform, CheckpointAngle(i, rules), rules);
            if (goal != null) Place(goal.transform, CheckpointAngle(checkpoints.Count, rules), rules);
        }

        void Place(Transform t, float angle, GameRules rules) =>
            t.SetPositionAndRotation(SpiralPoint(angle, rules), Quaternion.LookRotation(SpiralForward(angle), Vector3.up));

        // ---- 位置 ----

        /// <summary>
        /// PC プレイヤーが立つ足元の高さ。lastCheckpoint = -1 ならスポーン地点、それ以外はそのチェックポイントの復帰位置。
        /// </summary>
        public float FootHeight(int lastCheckpoint, GameRules rules) => RespawnPoint(lastCheckpoint, rules).y;

        /// <summary>PC プレイヤーの復帰地点（足元）。lastCheckpoint = -1 ならスポーン地点。</summary>
        public Vector3 RespawnPoint(int lastCheckpoint, GameRules rules)
        {
            if (lastCheckpoint >= 0)
            {
                var cp = GetCheckpoint(lastCheckpoint, rules);
                if (cp != null) return (cp.respawnPoint != null ? cp.respawnPoint : cp.transform).position;
            }
            return pcSpawn != null ? pcSpawn.position : Center;
        }

        public float SpawnHeight => pcSpawn != null ? pcSpawn.position.y : 0f;

        public Pose SpawnPose => pcSpawn != null
            ? new Pose(pcSpawn.position + Vector3.up * 0.1f, Quaternion.Euler(0f, pcSpawn.eulerAngles.y, 0f))
            : new Pose(Vector3.up, Quaternion.identity);

        /// <summary>通常モードでクリアに必要なチェックポイント数。</summary>
        public int CheckpointsToClear(GameRules rules)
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

        // ---- エンドレス用の生成（決定的） ----

        Checkpoint GetOrGenerateCheckpoint(int index, GameRules rules)
        {
            if (m_GeneratedCheckpoints.TryGetValue(index, out var cp) && cp != null) return cp;

            var template = endlessCheckpointTemplate != null ? endlessCheckpointTemplate
                : checkpoints.Count > 0 ? checkpoints[checkpoints.Count - 1] : null;
            if (template == null) return null;

            float angle = CheckpointAngle(index, rules);
            cp = Instantiate(template, SpiralPoint(angle, rules), Quaternion.LookRotation(SpiralForward(angle), Vector3.up), transform);
            cp.name = $"Checkpoint (generated {index})";
            cp.Index = index;
            m_GeneratedCheckpoints[index] = cp;
            return cp;
        }
    }
}
