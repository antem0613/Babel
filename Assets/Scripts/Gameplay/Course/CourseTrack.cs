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
    /// <see cref="spiralLayout"/> がオンなら、スポーン・チェックポイント・ゴールをらせん上に並べ直す
    /// （大きさや半径を調整してもコースが合う）。チェックポイントの間隔（角度）と中心からの距離は、ゲームごとの乱数の種
    /// （<see cref="SetLayoutSeed"/>、GameManager が全員に配る）からランダムに決まる。高さは角度で決まるので、
    /// 1 周で目線の高さだけ登るのは変わらない。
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
        readonly List<float> m_Angles = new();
        int m_LayoutSeed;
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

        /// <summary>スポーンから angle 度回った位置のらせん上の点（PC の足元）。radiusRatio は半径に対する中心からの距離。</summary>
        public Vector3 SpiralPoint(float angle, GameRules rules, float radiusRatio = 1f)
        {
            rules ??= Rules;
            float a = (startAngle + angle) * Mathf.Deg2Rad;
            var offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (rules.SpiralRadius * radiusRatio);
            return Center + offset + Vector3.up * (angle / 360f * rules.SpiralRisePerTurn);
        }

        /// <summary>らせんの進む向き（その点での接線）。</summary>
        public Vector3 SpiralForward(float angle)
        {
            float a = (startAngle + angle) * Mathf.Deg2Rad;
            // 角度が増える向き（上から見て反時計回り）
            return new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        /// <summary>
        /// コースの並びを決める乱数の種を変え、チェックポイントとゴールを並べ直す（エンドレスで生成したものは作り直す）。
        /// GameManager がゲーム開始ごとに全員へ配る。
        /// </summary>
        public void SetLayoutSeed(int seed)
        {
            if (seed == m_LayoutSeed) return;
            m_LayoutSeed = seed;
            m_Angles.Clear();
            foreach (var cp in m_GeneratedCheckpoints.Values) if (cp != null) Destroy(cp.gameObject);
            m_GeneratedCheckpoints.Clear();
            if (spiralLayout) ApplySpiralLayout(Rules);
        }

        public int LayoutSeed => m_LayoutSeed;

        /// <summary>チェックポイント index（-1 = スポーン）の、らせん上の角度。間隔は種から決まる乱数。</summary>
        public float CheckpointAngle(int index, GameRules rules)
        {
            if (index < 0) return 0f;
            rules ??= Rules;
            var range = rules.checkpointAngleRange;
            while (m_Angles.Count <= index)
            {
                int k = m_Angles.Count;
                float step = Mathf.Lerp(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y), Hash01(m_LayoutSeed, k, 0));
                m_Angles.Add((k == 0 ? 0f : m_Angles[k - 1]) + step);
            }
            return m_Angles[index];
        }

        /// <summary>チェックポイント index（-1 = スポーン）の、半径に対する中心からの距離。</summary>
        public float CheckpointRadiusRatio(int index, GameRules rules)
        {
            if (index < 0) return 1f;
            rules ??= Rules;
            var range = rules.checkpointRadiusRange;
            return Mathf.Lerp(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y), Hash01(m_LayoutSeed, index, 1));
        }

        /// <summary>チェックポイント index（-1 = スポーン）の位置（PC の足元）。</summary>
        public Vector3 CheckpointPoint(int index, GameRules rules) =>
            SpiralPoint(CheckpointAngle(index, rules), rules, CheckpointRadiusRatio(index, rules));

        /// <summary>区間 section の途中（t = 0 で始点、1 で終点）のコース上の点。</summary>
        public Vector3 SectionPoint(int section, float t, GameRules rules)
        {
            rules ??= Rules;
            float angle = Mathf.Lerp(CheckpointAngle(section - 1, rules), CheckpointAngle(section, rules), t);
            float ratio = Mathf.Lerp(CheckpointRadiusRatio(section - 1, rules), CheckpointRadiusRatio(section, rules), t);
            return SpiralPoint(angle, rules, ratio);
        }

        /// <summary>種と番号から決まる 0〜1 の値（全クライアントで同じになるよう、自前のハッシュで作る）。</summary>
        static float Hash01(int seed, int index, int salt)
        {
            unchecked
            {
                uint h = (uint)seed * 0x9E3779B1u ^ (uint)index * 0x85EBCA77u ^ (uint)salt * 0xC2B2AE3Du;
                h ^= h >> 16; h *= 0x7FEB352Du;
                h ^= h >> 15; h *= 0x846CA68Bu;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>スポーン・チェックポイント・ゴールをらせん上に並べる（起動時。エディタでコースを作るときにも使う）。</summary>
        public void ApplySpiralLayout(GameRules rules)
        {
            if (pcSpawn != null)
                pcSpawn.SetPositionAndRotation(SpiralPoint(0f, rules), Quaternion.LookRotation(SpiralForward(0f), Vector3.up));
            for (int i = 0; i < checkpoints.Count; i++)
                if (checkpoints[i] != null) Place(checkpoints[i].transform, i, rules);
            if (goal != null) Place(goal.transform, checkpoints.Count, rules);
        }

        void Place(Transform t, int index, GameRules rules) =>
            t.SetPositionAndRotation(CheckpointPoint(index, rules), Quaternion.LookRotation(SpiralForward(CheckpointAngle(index, rules)), Vector3.up));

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
            cp = Instantiate(template, CheckpointPoint(index, rules), Quaternion.LookRotation(SpiralForward(angle), Vector3.up), transform);
            cp.name = $"Checkpoint (generated {index})";
            cp.Index = index;
            m_GeneratedCheckpoints[index] = cp;
            return cp;
        }
    }
}
