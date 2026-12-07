using System;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>
    /// 下からせり上がる平面（タイムリミット）。PC がある程度登ると上昇を始め、PC が触れたらゲームオーバー。
    ///
    /// 高さは「基準高さ + 速度 × (今 - 基準時刻)」で全クライアントが同じ値を計算する。
    /// 基準を書き換えるのは権限者だけ（開始・追い上げ・一時停止・リトライ）。
    /// </summary>
    public class RisingFloor : NetworkBehaviour
    {
        public static RisingFloor Instance { get; private set; }

        /// <summary>プレイ中に上昇が始まった瞬間（全クライアント）。画面に警告を出すのに使う。</summary>
        public static event Action RiseStarted;

        const NetworkVariableReadPermission k_Read = NetworkVariableReadPermission.Everyone;
        const NetworkVariableWritePermission k_Write = NetworkVariableWritePermission.Owner;

        readonly NetworkVariable<bool> m_Active = new(false, k_Read, k_Write);
        readonly NetworkVariable<float> m_BaseY = new(0f, k_Read, k_Write);
        readonly NetworkVariable<double> m_BaseTime = new(0, k_Read, k_Write);
        readonly NetworkVariable<float> m_Speed = new(0f, k_Read, k_Write);
        /// <summary>追い上げの基準。開始・リトライ以降に PC が到達した一番高い位置（ワールド Y）。
        /// 最高到達高さそのものを使うと、リトライ後に床が元の高さまで戻ってしまう。</summary>
        readonly NetworkVariable<float> m_LagReference = new(0f, k_Read, k_Write);

        [Tooltip("見た目の平面の大きさ (m)")]
        [SerializeField] float m_VisualSize = 300f;
        [SerializeField] Color m_Color = new Color(1f, 0.35f, 0.1f, 0.55f);

        Transform m_Visual;
        GameState m_LastState;
        /// <summary>開始・リトライ直後は判定しない（PC の瞬間移動が同期されるまでの猶予）</summary>
        float m_GraceUntil;
        const float k_Grace = 2f;

        GameManager Game => GameManager.Instance;
        GameRules Config => Game != null ? Game.Rules : null;

        /// <summary>上昇が始まっているか。</summary>
        public bool IsActive => IsSpawned && m_Active.Value;

        /// <summary>今の平面の高さ（ワールド Y）。</summary>
        public float Height => m_BaseY.Value + m_Speed.Value * (float)(Now - m_BaseTime.Value);

        // 相手を待っている間は止まる時刻（GameManager.GameNow）で動かす
        double Now => Game != null ? Game.GameNow : Time.timeAsDouble;

        float SpawnHeight => Game != null && Game.Track != null ? Game.Track.SpawnHeight : 0f;

        /// <summary>PC（ローカル）の足元から平面までの距離。負なら飲み込まれている。</summary>
        public float DistanceBelowLocalPC =>
            PCPlayerController.Local != null ? PCPlayerController.Local.transform.position.y - Height : float.PositiveInfinity;

        void Awake() => Instance = this;

        public override void OnNetworkSpawn() => m_Active.OnValueChanged += OnActiveChanged;

        public override void OnNetworkDespawn() => m_Active.OnValueChanged -= OnActiveChanged;

        void OnActiveChanged(bool previous, bool current)
        {
            if (!previous && current && Game != null && Game.State == GameState.Playing) RiseStarted?.Invoke();
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (m_Visual != null) Destroy(m_Visual.gameObject);
            base.OnDestroy();
        }

        // ================================================================
        // 権限者
        // ================================================================

        void Update()
        {
            UpdateVisual();
            if (!IsSpawned || !IsOwner || Game == null || !Game.IsSpawned || Config == null) return;

            var state = Game.State;
            if (state != m_LastState)
            {
                // プレイ中以外は止める。プレイに戻ったら動かす
                if (m_Active.Value) SetBase(Height, state == GameState.Playing ? Config.risingSpeed : 0f);
                if (state == GameState.Playing) m_GraceUntil = Time.time + k_Grace;
                m_LastState = state;
            }

            if (!Config.risingFloorEnabled || state != GameState.Playing || Game.IsPartnerAway) return;

            float maxHeightWorld = SpawnHeight + Game.MaxHeight;
            float highestPC = HighestPC();
            if (highestPC > m_LagReference.Value) m_LagReference.Value = highestPC;

            if (!m_Active.Value)
            {
                if (Game.MaxHeight >= Config.risingStartHeight)
                {
                    m_Active.Value = true;
                    SetBase(maxHeightWorld - Config.risingStartDepth, Config.risingSpeed);
                }
                return;
            }

            // 引き離しすぎない
            float floor = m_LagReference.Value - Config.risingMaxLag;
            if (Height < floor) SetBase(floor, Config.risingSpeed);

            // PC が触れたらゲームオーバー
            if (Time.time >= m_GraceUntil && AnyPCBelow(Height))
                Game.AuthorityTriggerGameOver("せり上がる床に飲み込まれた");
        }

        /// <summary>権限者用。相手を待って止めていた秒数だけ基準の時刻をずらし、止まる前の高さから続ける。</summary>
        public void AuthorityShiftTime(double seconds)
        {
            if (!IsOwner) return;
            m_BaseTime.Value += seconds;
            m_GraceUntil = Time.time + k_Grace;
        }

        void SetBase(float y, float speed)
        {
            m_BaseY.Value = y;
            m_BaseTime.Value = Now;
            m_Speed.Value = speed;
        }

        static float HighestPC()
        {
            float y = float.NegativeInfinity;
            if (PCPlayerController.Local != null && PCPlayerController.Local.IsGrounded) y = PCPlayerController.Local.transform.position.y;
            foreach (var p in FindObjectsByType<PCNetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned && !p.IsOwner) y = Mathf.Max(y, p.transform.position.y);
            return y;
        }

        static bool AnyPCBelow(float height)
        {
            // 足元（ルート位置）が平面より下なら触れたとみなす
            if (PCPlayerController.Local != null && PCPlayerController.Local.transform.position.y < height) return true;
            foreach (var p in FindObjectsByType<PCNetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned && !p.IsOwner && p.transform.position.y < height) return true;
            return false;
        }

        /// <summary>新しいゲームの開始時。</summary>
        public void AuthorityReset()
        {
            if (!IsOwner) return;
            m_Active.Value = false;
            m_LagReference.Value = SpawnHeight;
            SetBase(SpawnHeight - 50f, 0f);
            m_GraceUntil = Time.time + k_Grace;
        }

        /// <summary>通常モードのリトライ時。復帰位置の下まで平面を戻す。</summary>
        public void AuthorityOnRetry(float respawnY)
        {
            if (!IsOwner || !m_Active.Value || Config == null) return;
            m_LagReference.Value = respawnY;
            float y = Mathf.Min(Height, respawnY - Config.risingRetryMargin);
            SetBase(y, Config.risingSpeed);
            m_GraceUntil = Time.time + k_Grace;
        }

        /// <summary>テスト用。PC の足元の少し上まで平面を上げる。</summary>
        public void AuthorityDebugRaiseToPC()
        {
            if (!IsOwner) return;
            float lowest = float.PositiveInfinity;
            if (PCPlayerController.Local != null) lowest = PCPlayerController.Local.transform.position.y;
            foreach (var p in FindObjectsByType<PCNetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned) lowest = Mathf.Min(lowest, p.transform.position.y);
            if (float.IsInfinity(lowest)) return;
            m_Active.Value = true;
            SetBase(lowest + 0.5f, Config != null ? Config.risingSpeed : 0.1f);
        }

        // ================================================================
        // 見た目（全クライアント）
        // ================================================================

        void UpdateVisual()
        {
            bool show = IsActive;
            if (m_Visual == null)
            {
                if (!show) return;
                m_Visual = CreateVisual();
            }
            m_Visual.gameObject.SetActive(show);
            if (!show) return;

            // 平面は見ている人の真下に置く（どこまで行っても端が見えないように）
            var cam = Camera.main;
            var center = cam != null ? cam.transform.position : Vector3.zero;
            m_Visual.position = new Vector3(center.x, Height, center.z);
        }

        Transform CreateVisual()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "Rising Floor";
            Destroy(go.GetComponent<Collider>());
            go.AddComponent<PlacementIgnore>();
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(m_VisualSize, m_VisualSize, 1f);
            var visuals = VisualSettings.Current;
            PieceVisualFactory.ApplyMaterial(go, visuals.Transparent, m_Color);
            // 裏からも見えるように、もう 1 枚裏返しで重ねる
            var back = Instantiate(go, go.transform);
            back.name = "Back";
            back.transform.localPosition = Vector3.zero;
            back.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
            back.transform.localScale = Vector3.one;
            PieceVisualFactory.SetColor(back, m_Color);
            return go.transform;
        }
    }
}
