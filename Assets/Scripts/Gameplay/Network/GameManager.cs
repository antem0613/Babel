using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Babel.Gameplay
{
    public enum GameState : byte
    {
        /// <summary>PC と VR がそろうのを待っている</summary>
        Waiting,
        Playing,
        /// <summary>詰み。通常はしばらくしてリトライ、エンドレスは Ended へ</summary>
        GameOver,
        /// <summary>通常モードをクリアした</summary>
        Cleared,
        /// <summary>エンドレスが終わって結果を出している</summary>
        Ended,
    }

    public enum DebugCommand : byte
    {
        ForceStart,
        Refill,
        GiveUp,
        NextCheckpoint,
        Restart,
        ClearInventory,
        GiveDestroyer,
        RaiseFloor,
    }

    /// <summary>
    /// ゲームの進行を管理する。値はすべて NetworkVariable で、書き込むのは権限者
    /// （DA ではセッションオーナー、ホスト型ではサーバー）だけ。権限者が交代しても値から続きを再開できる。
    /// PC / VR からは Report*/Request* で要求を送る。
    /// </summary>
    public class GameManager : NetworkBehaviour
    {
        public static GameManager Instance { get; private set; }

        const NetworkVariableReadPermission k_Read = NetworkVariableReadPermission.Everyone;
        const NetworkVariableWritePermission k_Write = NetworkVariableWritePermission.Owner;

        [SerializeField] ItemCatalog m_Catalog;
        [Tooltip("このシーンのルールと数値")]
        [SerializeField] GameRules m_Rules = new();
        [SerializeField] CourseTrack m_Track;
        [SerializeField] VisualSettings m_Visuals = new();

        [Tooltip("PC と VR の両方がそろうまで開始しない。テストで 1 人で遊ぶときは false。")]
        [SerializeField] bool m_RequireBothRoles = true;
        [SerializeField] float m_StartDelay = 1.5f;

        readonly NetworkVariable<GameState> m_State = new(GameState.Waiting, k_Read, k_Write);
        readonly NetworkVariable<int> m_CurrentCheckpoint = new(-1, k_Read, k_Write);
        readonly NetworkVariable<float> m_MaxHeight = new(0f, k_Read, k_Write);
        readonly NetworkVariable<int> m_Seed = new(0, k_Read, k_Write);
        readonly NetworkVariable<int> m_DrawCount = new(0, k_Read, k_Write);
        readonly NetworkVariable<double> m_StartTime = new(0, k_Read, k_Write);
        readonly NetworkVariable<double> m_EndTime = new(0, k_Read, k_Write);
        readonly NetworkVariable<double> m_LastProgressTime = new(0, k_Read, k_Write);
        readonly NetworkVariable<double> m_GameOverTime = new(0, k_Read, k_Write);
        readonly NetworkVariable<int> m_Attempt = new(0, k_Read, k_Write);
        readonly NetworkVariable<int> m_PlacedTotal = new(0, k_Read, k_Write);
        /// <summary>ゲーム中に相手の接続が切れて、戻ってくるのを待っている（その間は進行を止める）</summary>
        readonly NetworkVariable<bool> m_PartnerAway = new(false, k_Read, k_Write);
        readonly NetworkVariable<double> m_AwaySince = new(0, k_Read, k_Write);
        readonly NetworkVariable<PlayerRole> m_AwayRole = new(PlayerRole.PC, k_Read, k_Write);
        /// <summary>接続が切れた人の ID（<see cref="PlayerIdentity"/>）。待っている間は、この人しか入れない</summary>
        readonly NetworkVariable<FixedString64Bytes> m_AwayKey = new("", k_Read, k_Write);
        /// <summary>今いるプレイヤーのロールごとの ID（全員の端末で覚える。権限者が交代しても、抜けた人を見分けられるように）</summary>
        readonly string[] m_KeyByRole = new string[2];

        float m_ReadyTimer;
        bool m_VRWasPresent;
        float m_PruneTimer;
        const float k_PruneInterval = 0.5f;
        float m_PartnerMissingTimer;
        float m_ReturnAt = -1f;
        /// <summary>この端末で、相手を待ちながら「待ち続ける」を選んだときの、次に聞くまでの待ち時間（秒）</summary>
        double m_AskAgainAt;
        bool m_LocalPCPlaced;

        [Tooltip("相手が自分で部屋を出たときに、待機画面へ戻すまでの秒数（本番のみ。PC と VR の両方が必要な設定のとき）")]
        [SerializeField] float m_PartnerLeftReturnDelay = 3f;
        [Tooltip("ゲーム中に相手の接続が切れてから、残った人に「待機画面へ戻るか」を聞くまでの秒数。「待ち続ける」を選ぶと、またこの秒数たってから聞く")]
        [SerializeField] float m_PartnerAskDelay = 60f;
        float m_LastReportedHeight = float.MinValue;
        float m_NextHeightReport;
        bool m_RecordPending;

        public ItemCatalog Catalog => m_Catalog;
        public GameRules Rules => m_Rules;
        public VisualSettings Visuals => m_Visuals;
        public CourseTrack Track => m_Track != null ? m_Track : CourseTrack.Instance;
        public bool RequireBothRoles { get => m_RequireBothRoles; set => m_RequireBothRoles = value; }

        public GameState State => m_State.Value;
        public int CurrentCheckpoint => m_CurrentCheckpoint.Value;
        /// <summary>今の区間。チェックポイント n を通過したら n+1。</summary>
        public int Section => m_CurrentCheckpoint.Value + 1;
        public float MaxHeight => m_MaxHeight.Value;
        public int Attempt => m_Attempt.Value;
        public int PlacedTotal => m_PlacedTotal.Value;
        public GameMode Mode => m_Rules.mode;
        public int CheckpointsToClear => Track != null ? Track.CheckpointsToClear(m_Rules) : 0;

        public bool IsGoalActive => Mode == GameMode.Normal && m_CurrentCheckpoint.Value >= CheckpointsToClear - 1;


        public double Now => NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

        /// <summary>
        /// ゲームの進行に使う時刻。相手を待っている間は止まる（待ち始めた時刻のまま）。
        /// 再開したときに、待った分だけ基準の時刻を後ろへずらす。
        /// </summary>
        public double GameNow => m_PartnerAway.Value ? m_AwaySince.Value : Now;

        public double ElapsedSeconds
        {
            get
            {
                if (m_State.Value == GameState.Waiting) return 0;
                double end = m_State.Value is GameState.Cleared or GameState.Ended ? m_EndTime.Value : GameNow;
                return Math.Max(0, end - m_StartTime.Value);
            }
        }

        /// <summary>詰み判定までの残り秒数（インベントリが空のときだけ意味がある）。</summary>
        public double StuckRemaining => m_Rules.stuckTimeout - (GameNow - m_LastProgressTime.Value);

        /// <summary>ゲーム中に相手の接続が切れて、戻ってくるのを待っている。この間は進行が止まり、操作もできない。</summary>
        public bool IsPartnerAway => m_PartnerAway.Value;

        /// <summary>接続が切れているロール。</summary>
        public PlayerRole AwayRole => m_AwayRole.Value;

        /// <summary>相手を待ち始めてからの秒数。</summary>
        public double PartnerAwaySeconds => m_PartnerAway.Value ? Math.Max(0, Now - m_AwaySince.Value) : 0;

        /// <summary>残った人に「待機画面へ戻るか」を聞いているか（この端末だけの状態）。</summary>
        public bool IsAskingToLeave => m_PartnerAway.Value && PartnerAwaySeconds >= Math.Max(m_PartnerAskDelay, m_AskAgainAt);

        /// <summary>「待ち続ける」。しばらくたったらまた聞く。</summary>
        public void KeepWaiting() => m_AskAgainAt = PartnerAwaySeconds + m_PartnerAskDelay;

        /// <summary>入ろうとした人を断るときの理由。</summary>
        public const string ReservedReason = "この部屋は、接続が切れたプレイヤーが戻るのを待っています";

        /// <summary>
        /// この人（ID とロール）が今この部屋に入れるか。相手の戻りを待っている間は、抜けた本人（同じ ID・同じロール）だけ。
        /// 抜けた人の ID が分からないとき（古い版の相手など）はロールだけで判断する。
        /// </summary>
        public bool IsReservedFor(string key, PlayerRole role)
        {
            if (!m_PartnerAway.Value) return true;
            if (role != m_AwayRole.Value) return false;
            var away = m_AwayKey.Value.ToString();
            return string.IsNullOrEmpty(away) || away == key;
        }

        /// <summary>部屋の一覧に知らせる「入れる人」の印。抜けた人の ID、分からなければ "*"（誰にも見せない）。</summary>
        public static string ReservationOf(string awayKey) => string.IsNullOrEmpty(awayKey) ? "*" : awayKey;

        /// <summary>接続が切れた人の ID（待っていなければ空）。</summary>
        public string AwayKey => m_PartnerAway.Value ? m_AwayKey.Value.ToString() : "";

        /// <summary>テスト用。聞くまでの秒数を変える。</summary>
        public float PartnerAskDelay { get => m_PartnerAskDelay; set => m_PartnerAskDelay = value; }

        public event Action<GameState> StateChanged;
        public event Action<int> CheckpointChanged;
        /// <summary>全員へのお知らせ（チェックポイント通過、ゲームオーバー等）。</summary>
        public event Action<string> Announced;

        void Awake()
        {
            Instance = this;
        }

        public override void OnNetworkSpawn()
        {
            m_State.OnValueChanged += OnStateChanged;
            m_PartnerAway.OnValueChanged += OnPartnerAwayChanged;
            m_CurrentCheckpoint.OnValueChanged += OnCheckpointChanged;
            m_Seed.OnValueChanged += OnSeedChanged;
            OnSeedChanged(0, m_Seed.Value);
            if (m_Catalog == null)
                Debug.LogError("[GameManager] Catalog が未設定です。", this);
        }

        public override void OnNetworkDespawn()
        {
            // ゲームを抜ける（待機画面へ戻るなど）ときは、入れる人の制限を外す
            if (IsOwner && m_PartnerAway.Value) NetworkGameManager.Instance?.sessionManager?.SetReservedFor("");
            m_State.OnValueChanged -= OnStateChanged;
            m_PartnerAway.OnValueChanged -= OnPartnerAwayChanged;
            m_CurrentCheckpoint.OnValueChanged -= OnCheckpointChanged;
            m_Seed.OnValueChanged -= OnSeedChanged;
        }

        /// <summary>ゲームごとの種で、チェックポイントの並びを全員同じにランダムに決め直す。</summary>
        void OnSeedChanged(int previous, int current)
        {
            if (Track != null) Track.SetLayoutSeed(current);
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnStateChanged(GameState previous, GameState current)
        {
            // 終了時刻などほかの値が同じ更新で届き切ってから記録する
            if (current is GameState.Cleared or GameState.Ended && previous != current) m_RecordPending = true;
            StateChanged?.Invoke(current);
        }

        /// <summary>このゲームの結果を自己ベストとして記録する（各クライアントが自分の端末に）。</summary>
        void SubmitRecord()
        {
            m_RecordPending = false;
            if (m_State.Value is not (GameState.Cleared or GameState.Ended)) return;
            PersonalRecords.Submit(Mode, new GameRecord
            {
                time = ElapsedSeconds,
                height = m_MaxHeight.Value,
                checkpoints = m_CurrentCheckpoint.Value + 1,
                placed = m_PlacedTotal.Value,
            });
        }
        void OnCheckpointChanged(int previous, int current) => CheckpointChanged?.Invoke(current);

        void OnPartnerAwayChanged(bool previous, bool current)
        {
            // 次に待つときは、また最初から数えて聞く
            if (!current) m_AskAgainAt = 0;
        }

        /// <summary>
        /// 途中から入った（入り直した）PC を、今の復帰位置に立たせる。最初から入っていた PC は開始前に現れるので何もしない。
        /// </summary>
        void PlaceLateJoinedPC()
        {
            if (m_LocalPCPlaced) return;
            var pc = PCPlayerController.Local;
            if (pc == null) return;
            m_LocalPCPlaced = true;
            if (m_State.Value == GameState.Waiting || Track == null) return;
            var pose = Track.RespawnPose(m_CurrentCheckpoint.Value, m_Rules);
            pc.Teleport(pose.position, pose.rotation);
            m_LastReportedHeight = float.MinValue;
        }

        // ================================================================
        // 権限者側の進行
        // ================================================================

        void Update()
        {
            if (!IsSpawned)
                return;

            PlaceLateJoinedPC();
            RememberPlayerKeys();
            ReportLocalHeight();
            if (m_RecordPending) SubmitRecord();

            if (!IsOwner) return;

            WatchPartner();
            // 相手を待っている間は進行を止める（時間・詰み判定・ゲームオーバー後のリトライ）
            if (m_PartnerAway.Value) return;

            switch (m_State.Value)
            {
                case GameState.Waiting:
                    if (!m_RequireBothRoles || BothRolesPresent())
                    {
                        m_ReadyTimer += Time.deltaTime;
                        if (m_ReadyTimer >= m_StartDelay) AuthorityStartGame(false);
                    }
                    else
                    {
                        m_ReadyTimer = 0f;
                    }
                    break;

                case GameState.Playing:
                    if (VRInventory.Instance != null && VRInventory.Instance.Count == 0 && StuckRemaining <= 0)
                        AuthorityGameOver("インベントリが尽きて進めなくなりました");
                    // VR プレイヤーが抜けたら押しっぱなしの色ボタンを離す（抜けた瞬間だけ。
                    // 毎フレームやると、VR がいないテストでの代わりの入力まで消してしまう）
                    bool vrPresent = AnyRolePresent(PlayerRole.VR);
                    if (m_VRWasPresent && !vrPresent && ColorSignalHub.Instance != null)
                        ColorSignalHub.Instance.AuthorityReleaseAll();
                    m_VRWasPresent = vrPresent;

                    m_PruneTimer += Time.deltaTime;
                    if (m_PruneTimer >= k_PruneInterval)
                    {
                        m_PruneTimer = 0f;
                        AuthorityRemoveOldPieces();
                    }
                    break;

                case GameState.GameOver:
                    if (Now - m_GameOverTime.Value >= m_Rules.gameOverDelay)
                    {
                        if (Mode == GameMode.Normal) AuthorityRetry();
                        else
                        {
                            m_EndTime.Value = m_GameOverTime.Value;
                            m_State.Value = GameState.Ended;
                        }
                    }
                    break;
            }
        }

        /// <summary>
        /// 本番（両ロールが必要な設定）で、ゲーム中に相手がいなくなったときの扱い。
        /// 相手が自分で部屋を出たなら、少ししてから待機画面へ戻す。
        /// 接続が切れたなら、そのままの状態で止めて戻ってくるのを待つ（戻ってきたら続きから）。
        /// 待つかやめるかは、残った人が選ぶ（<see cref="IsAskingToLeave"/>）。
        /// </summary>
        void WatchPartner()
        {
            if (m_ReturnAt >= 0f)
            {
                if (Time.time >= m_ReturnAt)
                {
                    m_ReturnAt = -1f;
                    ReturnToWaitingRoomAsAuthority();
                }
                return;
            }
            if (!m_RequireBothRoles || m_State.Value == GameState.Waiting)
            {
                if (m_PartnerAway.Value) AuthorityResume();
                return;
            }

            if (BothRolesPresent())
            {
                m_PartnerMissingTimer = 0f;
                // 待っている間は、抜けた本人が戻ったときだけ再開する（別の人が入っても待ち続ける）
                if (m_PartnerAway.Value && ReturnedPlayerIsTheOneAway()) AuthorityResume();
                return;
            }
            if (m_PartnerAway.Value) return;

            // 接続のゆらぎで一瞬見えなくなることがあるので少し待つ
            m_PartnerMissingTimer += Time.deltaTime;
            if (m_PartnerMissingTimer < 1f) return;
            m_PartnerMissingTimer = 0f;

            var missing = AnyRolePresent(PlayerRole.PC) ? PlayerRole.VR : PlayerRole.PC;
            if (s_LeftByChoice.HasValue && s_LeftByChoice.Value == missing && Time.unscaledTime - s_LeftByChoiceAt < 30f)
            {
                s_LeftByChoice = null;
                AnnounceRpc("相手が部屋を出ました。待機画面へ戻ります");
                m_ReturnAt = Time.time + m_PartnerLeftReturnDelay;
                return;
            }
            AuthorityPause(missing);
        }

        void AuthorityPause(PlayerRole missing)
        {
            m_AwaySince.Value = Now;
            m_AwayRole.Value = missing;
            m_AwayKey.Value = new FixedString64Bytes(m_KeyByRole[(int)missing] ?? "");
            m_PartnerAway.Value = true;
            NetworkGameManager.Instance?.sessionManager?.SetReservedFor(ReservationOf(m_AwayKey.Value.ToString()));
            ColorSignalHub.Instance?.AuthorityReleaseAll();
            Debug.Log($"[Game] {missing} の接続が切れたので、戻るまで止めます");
        }

        void AuthorityResume()
        {
            double paused = Math.Max(0, Now - m_AwaySince.Value);
            // 待った分だけ基準の時刻を後ろへずらし、止まる前の続きから進める
            m_StartTime.Value += paused;
            m_LastProgressTime.Value += paused;
            m_GameOverTime.Value += paused;
            RisingFloor.Instance?.AuthorityShiftTime(paused);
            m_PartnerAway.Value = false;
            m_AwayKey.Value = default;
            NetworkGameManager.Instance?.sessionManager?.SetReservedFor("");
            AnnounceRpc("相手が戻りました");
            Debug.Log($"[Game] {m_AwayRole.Value} が戻ったので再開します（{paused:0} 秒止めていました）");
        }

        /// <summary>自分から部屋を出たロール（全員の端末に覚えておき、権限者が交代しても区別できるようにする）</summary>
        static PlayerRole? s_LeftByChoice;
        static float s_LeftByChoiceAt;

        /// <summary>自分から部屋を出る直前に呼ぶ。残った人は待たずに待機画面へ戻る。</summary>
        public void NotifyLeavingByChoice()
        {
            if (IsSpawned) LeavingByChoiceRpc(RoleResolver.Current);
        }

        [Rpc(SendTo.Everyone)]
        void LeavingByChoiceRpc(PlayerRole role)
        {
            s_LeftByChoice = role;
            s_LeftByChoiceAt = Time.unscaledTime;
        }

        void ReturnToWaitingRoomAsAuthority()
        {
            if (!IsOwner) return;
            if (NetworkGameManager.Instance == null)
            {
                // テスト用シーンにはロビーが無い
                AnnounceRpc("（テスト環境のため待機画面へは戻りません）");
                return;
            }
            NetworkGameManager.Instance.ReturnToWaitingRoom();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_LeftByChoice = null;

        /// <summary>今いるプレイヤーの ID をロールごとに覚える（抜けたあとも残す）。</summary>
        void RememberPlayerKeys()
        {
            foreach (var p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
            {
                if (!p.IsSpawned) continue;
                var key = p.playerKey;
                if (!string.IsNullOrEmpty(key)) m_KeyByRole[(int)p.playerRole] = key;
            }
        }

        /// <summary>待っているロールに今いるプレイヤーが、抜けた本人か（ID が分からなければロールだけで判断）。</summary>
        bool ReturnedPlayerIsTheOneAway()
        {
            var away = m_AwayKey.Value.ToString();
            if (string.IsNullOrEmpty(away)) return true;
            foreach (var p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned && p.playerRole == m_AwayRole.Value && p.playerKey == away) return true;
            return false;
        }

        static bool BothRolesPresent() => AnyRolePresent(PlayerRole.PC) && AnyRolePresent(PlayerRole.VR);

        static bool AnyRolePresent(PlayerRole role)
        {
            foreach (var p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned && p.playerRole == role) return true;
            return false;
        }

        void AuthorityStartGame(bool respawnPC)
        {
            if (!IsOwner) return;
            m_ReadyTimer = 0f;
            if (m_PartnerAway.Value) NetworkGameManager.Instance?.sessionManager?.SetReservedFor("");
            m_PartnerAway.Value = false;

            PlacedPieceRegistry.Instance?.AuthorityClear();
            PuzzleStateStore.Instance?.AuthorityClear();
            RisingFloor.Instance?.AuthorityReset();
            ColorSignalHub.Instance?.AuthorityReleaseAll();
            VRInventory.Instance?.AuthorityClear();

            m_Seed.Value = UnityEngine.Random.Range(1, int.MaxValue);
            m_DrawCount.Value = 0;
            m_CurrentCheckpoint.Value = -1;
            m_MaxHeight.Value = 0f;
            m_PlacedTotal.Value = 0;
            m_Attempt.Value = 1;
            m_StartTime.Value = Now;
            m_EndTime.Value = 0;
            m_LastProgressTime.Value = Now;

            AuthorityRefill(m_Rules.initialFill);
            VRInventory.Instance?.AuthorityTakeSnapshot();

            m_State.Value = GameState.Playing;
            if (respawnPC && Track != null) RespawnPCRpc(Track.SpawnPose.position, Track.SpawnPose.rotation);
            AnnounceRpc("ゲーム開始！");
        }

        void AuthorityRefill(int count)
        {
            if (count <= 0 || VRInventory.Instance == null) return;
            var ids = m_Catalog.PickRefill(m_Seed.Value, m_DrawCount.Value, m_MaxHeight.Value, count, m_Rules);
            m_DrawCount.Value++;
            VRInventory.Instance.AuthorityAdd(ids);
        }

        /// <summary>権限者用。補給の箱などから、種類を指定してアイテムを足す。</summary>
        public void AuthorityGrantItems(int count, SupplyKind kind)
        {
            if (!IsOwner || count <= 0 || VRInventory.Instance == null) return;
            var ids = m_Catalog.PickSupply(m_Seed.Value, m_DrawCount.Value, m_MaxHeight.Value, count, m_Rules, kind);
            m_DrawCount.Value++;
            VRInventory.Instance.AuthorityAdd(ids);
            m_LastProgressTime.Value = Now;
        }

        void AuthorityReachCheckpoint(int index)
        {
            if (m_State.Value != GameState.Playing || m_PartnerAway.Value || index != m_CurrentCheckpoint.Value + 1) return;
            if (Mode == GameMode.Normal && index >= CheckpointsToClear) return;

            m_CurrentCheckpoint.Value = index;
            m_LastProgressTime.Value = Now;
            AuthorityRefill(m_Rules.refillPerCheckpoint);
            VRInventory.Instance?.AuthorityTakeSnapshot();

            // チェックポイント通過のお知らせは出さない
        }

        void AuthorityReachGoal()
        {
            if (m_State.Value != GameState.Playing || m_PartnerAway.Value || !IsGoalActive) return;
            m_EndTime.Value = Now;
            m_State.Value = GameState.Cleared;
            AnnounceRpc("ゴール！クリアおめでとう！");
        }

        /// <summary>
        /// 下の階層の道を消す。今のチェックポイントより下（PC が立つと復帰させる高さ）の道のうち、
        /// せり上がる床に沈んだもの、または keepPieceSections より前の区間のものが対象。
        /// 同期する一覧と各端末の実体が登るほど増え続けないようにする。
        /// </summary>
        void AuthorityRemoveOldPieces()
        {
            var registry = PlacedPieceRegistry.Instance;
            if (registry == null || registry.Count == 0 || Track == null || m_Catalog == null) return;
            int cp = m_CurrentCheckpoint.Value;
            if (cp < 0) return;

            float belowY = Track.RespawnPose(cp, m_Rules).position.y - Mathf.Max(0f, m_Rules.belowCheckpointRespawnDepth);
            var floor = RisingFloor.Instance;
            float swallowY = floor != null && floor.IsActive ? floor.Height - m_Rules.pieceSwallowMargin : float.NegativeInfinity;
            int keepFrom = m_Rules.keepPieceSections > 0 ? Section - m_Rules.keepPieceSections : int.MinValue;

            registry.AuthorityRemoveWhere(p =>
            {
                var def = m_Catalog.Get<PathPieceDefinition>(p.itemId);
                if (def == null) return false;
                var bounds = def.GetBounds(p.variant);
                float top = p.position.y + bounds.max.y; // 回転は Y 軸だけなので上端は変わらない
                if (top >= belowY) return false;
                if (top >= swallowY && p.section >= keepFrom) return false;
                // 乗っている PC を落とさない（下の階層に立てば復帰するので、普通は当てはまらない）
                bounds.Encapsulate(bounds.max + Vector3.up * 0.5f);
                return !PlacementRules.OverlapsAnyPlayer(bounds, p.position, p.Rotation, 0.05f);
            });
        }

        void AuthorityGameOver(string reason)
        {
            if (m_State.Value != GameState.Playing) return;
            m_GameOverTime.Value = Now;
            m_State.Value = GameState.GameOver;
            // お知らせは出さない（画面中央の GAME OVER だけ）。理由はログにだけ残す
            Debug.Log($"[Game] ゲームオーバー: {reason}");
        }

        /// <summary>通常モードのリトライ: 今の区間に置いた道を消し、インベントリをチェックポイント時点に戻す。</summary>
        void AuthorityRetry()
        {
            PlacedPieceRegistry.Instance?.AuthorityRemoveFromSection(Section);
            VRInventory.Instance?.AuthorityRestoreSnapshot();
            m_Attempt.Value++;
            m_LastProgressTime.Value = Now;
            m_State.Value = GameState.Playing;
            if (Track != null)
            {
                var pose = Track.RespawnPose(m_CurrentCheckpoint.Value, m_Rules);
                RisingFloor.Instance?.AuthorityOnRetry(pose.position.y);
                RespawnPCRpc(pose.position, pose.rotation);
            }
            // チェックポイントからの復帰ではお知らせを出さない
        }

        /// <summary>権限者用。他のシステム（せり上がる床など）からゲームオーバーにする。</summary>
        public void AuthorityTriggerGameOver(string reason)
        {
            if (IsOwner) AuthorityGameOver(reason);
        }

        /// <summary>権限者用。全員にお知らせを出す。</summary>
        public void AuthorityAnnounce(string message)
        {
            if (IsOwner) AnnounceRpc(message);
        }

        /// <summary>インベントリを使った（配置・破壊）。詰み判定のタイマーを戻す。</summary>
        public void AuthorityOnInventoryUsed()
        {
            if (!IsOwner) return;
            m_LastProgressTime.Value = Now;
            m_PlacedTotal.Value++;
        }

        // ================================================================
        // 要求（クライアント → 権限者）
        // ================================================================

        public void ReportCheckpoint(int index)
        {
            if (IsSpawned) ReportCheckpointRpc(index);
        }

        public void ReportGoal()
        {
            if (IsSpawned) ReportGoalRpc();
        }

        public void GiveUp()
        {
            if (IsSpawned) GiveUpRpc();
        }

        /// <summary>クリア後・エンドレス終了後にもう一度遊ぶ。</summary>
        public void RequestRestart()
        {
            if (IsSpawned) RestartRpc();
        }

        /// <summary>部屋はそのままで、2 人とも待機画面へ戻る（誰が押してもよい。ゲームの途中でも戻れる）。</summary>
        public void RequestReturnToWaitingRoom()
        {
            if (IsSpawned) ReturnToWaitingRoomRpc();
        }

        [Rpc(SendTo.Owner)]
        void ReturnToWaitingRoomRpc()
        {
            if (m_State.Value != GameState.Waiting || DebugFlags.Enabled)
                ReturnToWaitingRoomAsAuthority();
        }

        public void SendDebugCommand(DebugCommand command)
        {
            if (IsSpawned && DebugFlags.Enabled) DebugCommandRpc(command);
        }

        /// <summary>テスト用。指定したアイテムを VR のインベントリに入れる。</summary>
        public void SendDebugGive(int itemId)
        {
            if (IsSpawned && DebugFlags.Enabled) DebugGiveRpc(itemId);
        }

        [Rpc(SendTo.Owner)]
        void DebugGiveRpc(int itemId)
        {
            if (!DebugFlags.Enabled || m_Catalog.Get(itemId) == null || VRInventory.Instance == null) return;
            VRInventory.Instance.AuthorityAdd(new[] { itemId });
            AnnounceRpc($"テスト: {m_Catalog.Get(itemId).displayName} を渡しました");
        }

        /// <summary>PC クライアントで、接地中の高さが伸びたら報告する。</summary>
        void ReportLocalHeight()
        {
            var pc = PCPlayerController.Local;
            if (pc == null || !pc.IsGrounded || m_State.Value != GameState.Playing || Time.time < m_NextHeightReport) return;
            float h = pc.transform.position.y - (Track != null ? Track.SpawnHeight : 0f);
            if (h <= m_MaxHeight.Value + 0.25f || h <= m_LastReportedHeight + 0.25f) return;
            m_LastReportedHeight = h;
            m_NextHeightReport = Time.time + 0.25f;
            ReportHeightRpc(h);
        }

        [Rpc(SendTo.Owner)]
        void ReportCheckpointRpc(int index, RpcParams rpcParams = default)
        {
            if (!DebugFlags.Enabled && !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.PC)) return;
            AuthorityReachCheckpoint(index);
        }

        [Rpc(SendTo.Owner)]
        void ReportGoalRpc(RpcParams rpcParams = default)
        {
            if (!DebugFlags.Enabled && !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.PC)) return;
            AuthorityReachGoal();
        }

        [Rpc(SendTo.Owner)]
        void ReportHeightRpc(float height, RpcParams rpcParams = default)
        {
            if (!DebugFlags.Enabled && !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.PC)) return;
            if (m_State.Value != GameState.Playing || m_PartnerAway.Value || height <= m_MaxHeight.Value) return;
            m_MaxHeight.Value = height;
            m_LastProgressTime.Value = Now;
        }

        [Rpc(SendTo.Owner)]
        void GiveUpRpc()
        {
            if (m_PartnerAway.Value) return;
            AuthorityGameOver("ギブアップ");
        }

        [Rpc(SendTo.Owner)]
        void RestartRpc()
        {
            if (m_PartnerAway.Value) return;
            if (m_State.Value is GameState.Cleared or GameState.Ended || DebugFlags.Enabled)
                AuthorityStartGame(true);
        }

        [Rpc(SendTo.Owner)]
        void DebugCommandRpc(DebugCommand command)
        {
            if (!DebugFlags.Enabled) return;
            switch (command)
            {
                case DebugCommand.ForceStart:
                    if (m_State.Value == GameState.Waiting) AuthorityStartGame(false);
                    break;
                case DebugCommand.Refill:
                    AuthorityRefill(m_Rules.refillPerCheckpoint);
                    break;
                case DebugCommand.GiveUp:
                    AuthorityGameOver("デバッグ");
                    break;
                case DebugCommand.NextCheckpoint:
                    {
                        int next = m_CurrentCheckpoint.Value + 1;
                        if (Mode == GameMode.Normal && next >= CheckpointsToClear)
                        {
                            AuthorityReachGoal();
                            break;
                        }
                        AuthorityReachCheckpoint(next);
                        if (Track != null)
                        {
                            var pose = Track.RespawnPose(m_CurrentCheckpoint.Value, m_Rules);
                            RespawnPCRpc(pose.position, pose.rotation);
                        }
                        break;
                    }
                case DebugCommand.Restart:
                    AuthorityStartGame(true);
                    break;
                case DebugCommand.RaiseFloor:
                    RisingFloor.Instance?.AuthorityDebugRaiseToPC();
                    break;
                case DebugCommand.GiveDestroyer:
                    {
                        var destroyer = m_Catalog.FindDestroyer();
                        if (destroyer != null) VRInventory.Instance?.AuthorityAdd(new[] { destroyer.id });
                        break;
                    }
                case DebugCommand.ClearInventory:
                    VRInventory.Instance?.AuthorityClear();
                    m_LastProgressTime.Value = Now;
                    break;
            }
        }

        // ================================================================
        // 全員への通知
        // ================================================================

        [Rpc(SendTo.Everyone)]
        void AnnounceRpc(FixedString512Bytes message)
        {
            Announced?.Invoke(message.ToString());
        }

        [Rpc(SendTo.Everyone)]
        void RespawnPCRpc(Vector3 position, Quaternion rotation)
        {
            var pc = PCPlayerController.Local;
            if (pc != null) pc.Teleport(position, rotation);
            m_LastReportedHeight = float.MinValue;
            PCRespawned?.Invoke();
        }

        /// <summary>PC がリスポーンした（落ちて戻った・リトライ・開始）。全クライアントで呼ばれる（崩れた床を戻すなど）。</summary>
        public static event System.Action PCRespawned;

        /// <summary>PC クライアントで、落ちてリスポーンしたことを全員に知らせる（自分の画面ではすぐに呼ぶ）。</summary>
        public static void NotifyPCRespawned()
        {
            PCRespawned?.Invoke();
            var game = Instance;
            if (game != null && game.IsSpawned) game.PCRespawnedOwnerRpc();
        }

        // 全員に配る（PC の画面では 2 回呼ばれるが、元に戻すだけなので害は無い）
        [Rpc(SendTo.Owner)]
        void PCRespawnedOwnerRpc() => PCRespawnedEveryoneRpc();

        [Rpc(SendTo.Everyone)]
        void PCRespawnedEveryoneRpc() => PCRespawned?.Invoke();
    }
}
