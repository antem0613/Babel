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
        /// <summary>詰み。ストーリーはしばらくしてリトライ、エンドレスは Ended へ</summary>
        GameOver,
        /// <summary>ストーリーをクリアした</summary>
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
    public class BabelGameManager : NetworkBehaviour
    {
        public static BabelGameManager Instance { get; private set; }

        const NetworkVariableReadPermission k_Read = NetworkVariableReadPermission.Everyone;
        const NetworkVariableWritePermission k_Write = NetworkVariableWritePermission.Owner;

        [SerializeField] ItemCatalog m_Catalog;
        [SerializeField] GameModeConfig m_Config;
        [SerializeField] CourseTrack m_Track;
        [SerializeField] BabelVisualSettings m_Visuals;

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

        float m_ReadyTimer;
        bool m_VRWasPresent;
        float m_LastReportedHeight = float.MinValue;
        float m_NextHeightReport;

        public ItemCatalog Catalog => m_Catalog;
        public GameModeConfig Config => m_Config;
        public BabelVisualSettings Visuals => m_Visuals;
        public CourseTrack Track => m_Track != null ? m_Track : CourseTrack.Instance;
        public bool RequireBothRoles { get => m_RequireBothRoles; set => m_RequireBothRoles = value; }

        public GameState State => m_State.Value;
        public int CurrentCheckpoint => m_CurrentCheckpoint.Value;
        /// <summary>今の区間。チェックポイント n を通過したら n+1。</summary>
        public int Section => m_CurrentCheckpoint.Value + 1;
        public float MaxHeight => m_MaxHeight.Value;
        public int Attempt => m_Attempt.Value;
        public int PlacedTotal => m_PlacedTotal.Value;
        public GameMode Mode => m_Config != null ? m_Config.mode : GameMode.Story;
        public int StoryCheckpointCount => Track != null ? Track.StoryCheckpointCount(m_Config) : 0;

        public bool IsGoalActive => Mode == GameMode.Story && m_CurrentCheckpoint.Value >= StoryCheckpointCount - 1;

        public VRStation CurrentStation => Track != null ? Track.GetStation(Section, m_Config) : null;

        public double Now => NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Time : Time.timeAsDouble;

        public double ElapsedSeconds
        {
            get
            {
                if (m_State.Value == GameState.Waiting) return 0;
                double end = m_State.Value is GameState.Cleared or GameState.Ended ? m_EndTime.Value : Now;
                return Math.Max(0, end - m_StartTime.Value);
            }
        }

        /// <summary>詰み判定までの残り秒数（インベントリが空のときだけ意味がある）。</summary>
        public double StuckRemaining => m_Config != null ? m_Config.stuckTimeout - (Now - m_LastProgressTime.Value) : 0;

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
            m_CurrentCheckpoint.OnValueChanged += OnCheckpointChanged;
            if (m_Catalog == null || m_Config == null)
                Debug.LogError("[BabelGameManager] Catalog / Config が未設定です。", this);
        }

        public override void OnNetworkDespawn()
        {
            m_State.OnValueChanged -= OnStateChanged;
            m_CurrentCheckpoint.OnValueChanged -= OnCheckpointChanged;
        }

        public override void OnDestroy()
        {
            if (Instance == this) Instance = null;
            base.OnDestroy();
        }

        void OnStateChanged(GameState previous, GameState current) => StateChanged?.Invoke(current);
        void OnCheckpointChanged(int previous, int current) => CheckpointChanged?.Invoke(current);

        // ================================================================
        // 権限者側の進行
        // ================================================================

        void Update()
        {
            if (!IsSpawned)
                return;

            ReportLocalHeight();

            if (!IsOwner) return;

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
                    break;

                case GameState.GameOver:
                    if (Now - m_GameOverTime.Value >= m_Config.gameOverDelay)
                    {
                        if (Mode == GameMode.Story) AuthorityRetry();
                        else
                        {
                            m_EndTime.Value = m_GameOverTime.Value;
                            m_State.Value = GameState.Ended;
                        }
                    }
                    break;
            }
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

            AuthorityRefill(m_Config.initialFill);
            VRInventory.Instance?.AuthorityTakeSnapshot();

            m_State.Value = GameState.Playing;
            if (respawnPC && Track != null) RespawnPCRpc(Track.SpawnPose.position, Track.SpawnPose.rotation);
            AnnounceRpc("ゲーム開始！");
        }

        void AuthorityRefill(int count)
        {
            if (count <= 0 || VRInventory.Instance == null) return;
            var ids = m_Catalog.PickRefill(m_Seed.Value, m_DrawCount.Value, m_MaxHeight.Value, count);
            m_DrawCount.Value++;
            VRInventory.Instance.AuthorityAdd(ids);
        }

        void AuthorityReachCheckpoint(int index)
        {
            if (m_State.Value != GameState.Playing || index != m_CurrentCheckpoint.Value + 1) return;
            if (Mode == GameMode.Story && index >= StoryCheckpointCount) return;

            m_CurrentCheckpoint.Value = index;
            m_LastProgressTime.Value = Now;
            AuthorityRefill(m_Config.refillPerCheckpoint);
            VRInventory.Instance?.AuthorityTakeSnapshot();

            string msg = Mode == GameMode.Story
                ? (IsGoalActive ? $"チェックポイント {index + 1}/{StoryCheckpointCount} 通過！ゴールが開きました" : $"チェックポイント {index + 1}/{StoryCheckpointCount} 通過！")
                : $"チェックポイント {index + 1} 通過！";
            AnnounceRpc(msg);
        }

        void AuthorityReachGoal()
        {
            if (m_State.Value != GameState.Playing || !IsGoalActive) return;
            m_EndTime.Value = Now;
            m_State.Value = GameState.Cleared;
            AnnounceRpc("ゴール！クリアおめでとう！");
        }

        void AuthorityGameOver(string reason)
        {
            if (m_State.Value != GameState.Playing) return;
            m_GameOverTime.Value = Now;
            m_State.Value = GameState.GameOver;
            AnnounceRpc(Mode == GameMode.Story ? $"ゲームオーバー: {reason}（チェックポイントからやり直します）" : $"ゲームオーバー: {reason}");
        }

        /// <summary>ストーリーのリトライ: 今の区間に置いた道を消し、インベントリをチェックポイント時点に戻す。</summary>
        void AuthorityRetry()
        {
            PlacedPieceRegistry.Instance?.AuthorityRemoveFromSection(Section);
            VRInventory.Instance?.AuthorityRestoreSnapshot();
            m_Attempt.Value++;
            m_LastProgressTime.Value = Now;
            m_State.Value = GameState.Playing;
            if (Track != null)
            {
                var pose = Track.RespawnPose(m_CurrentCheckpoint.Value, m_Config);
                RisingFloor.Instance?.AuthorityOnRetry(pose.position.y);
                RespawnPCRpc(pose.position, pose.rotation);
            }
            AnnounceRpc("リトライ！");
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

        public void SendDebugCommand(DebugCommand command)
        {
            if (IsSpawned && BabelDebug.Enabled) DebugCommandRpc(command);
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
            if (!BabelDebug.Enabled && !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.PC)) return;
            AuthorityReachCheckpoint(index);
        }

        [Rpc(SendTo.Owner)]
        void ReportGoalRpc(RpcParams rpcParams = default)
        {
            if (!BabelDebug.Enabled && !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.PC)) return;
            AuthorityReachGoal();
        }

        [Rpc(SendTo.Owner)]
        void ReportHeightRpc(float height, RpcParams rpcParams = default)
        {
            if (!BabelDebug.Enabled && !GameAuthority.SenderIs(rpcParams.Receive.SenderClientId, PlayerRole.PC)) return;
            if (m_State.Value != GameState.Playing || height <= m_MaxHeight.Value) return;
            m_MaxHeight.Value = height;
            m_LastProgressTime.Value = Now;
        }

        [Rpc(SendTo.Owner)]
        void GiveUpRpc()
        {
            AuthorityGameOver("ギブアップ");
        }

        [Rpc(SendTo.Owner)]
        void RestartRpc()
        {
            if (m_State.Value is GameState.Cleared or GameState.Ended || BabelDebug.Enabled)
                AuthorityStartGame(true);
        }

        [Rpc(SendTo.Owner)]
        void DebugCommandRpc(DebugCommand command)
        {
            if (!BabelDebug.Enabled) return;
            switch (command)
            {
                case DebugCommand.ForceStart:
                    if (m_State.Value == GameState.Waiting) AuthorityStartGame(false);
                    break;
                case DebugCommand.Refill:
                    AuthorityRefill(m_Config.refillPerCheckpoint);
                    break;
                case DebugCommand.GiveUp:
                    AuthorityGameOver("デバッグ");
                    break;
                case DebugCommand.NextCheckpoint:
                    {
                        int next = m_CurrentCheckpoint.Value + 1;
                        if (Mode == GameMode.Story && next >= StoryCheckpointCount)
                        {
                            AuthorityReachGoal();
                            break;
                        }
                        AuthorityReachCheckpoint(next);
                        if (Track != null)
                        {
                            var pose = Track.RespawnPose(m_CurrentCheckpoint.Value, m_Config);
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
        }
    }
}
