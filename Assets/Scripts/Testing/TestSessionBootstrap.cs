using System;
using Babel.Gameplay;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
#if UNITY_EDITOR
using Unity.Multiplayer.Playmode;
#endif

namespace Babel.Testing
{
    /// <summary>
    /// テスト用シーンを、ロビーを通さずに 1 台の PC で起動するためのブートストラップ。
    ///
    /// <list type="bullet">
    /// <item>ロール: MPPM タグ "PC"/"VR" → コマンドライン -babelRole → (MPPM の追加プレイヤーなら) defaultRole の反対 → defaultRole</item>
    /// <item>接続: メインエディタ（またはビルドの -babelHost）がホスト、それ以外はクライアントとして 127.0.0.1 に接続</item>
    /// <item>UGS 認証やボイスチャットは使わない（オフラインで完結）</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class TestSessionBootstrap : MonoBehaviour
    {
        public enum NetRole { Auto, Host, Client, Offline }

        [Tooltip("このシーンを開いて再生したとき（明示指定が無いとき）のロール")]
        public PlayerRole defaultRole = PlayerRole.PC;
        public NetRole netRole = NetRole.Auto;
        public string address = "127.0.0.1";
        public ushort port = 7777;

        [Tooltip("PC と VR の両方がそろうまで開始しない（2 人での通しテスト用）")]
        public bool requireBothRoles = false;

        [Header("Player prefabs")]
        public GameObject pcNetworkPlayerPrefab;
        public GameObject vrNetworkPlayerPrefab;

        public static TestSessionBootstrap Instance { get; private set; }
        public NetRole ResolvedNetRole { get; private set; }
        public string ConnectionStatus { get; private set; } = "";

        float m_ClientRetryAt;
        int m_ClientAttempts;

        void Awake()
        {
            Instance = this;
            BabelDebug.Enabled = true;

            if (!RoleResolver.TryGetExplicitRole(out var role))
                role = IsPlaymodeClone() ? Opposite(defaultRole) : defaultRole;
            RoleResolver.SetOverride(role);

            ResolvedNetRole = netRole != NetRole.Auto ? netRole : DetectNetRole();

            var game = FindFirstObjectByType<BabelGameManager>();
            if (game != null) game.RequireBothRoles = requireBothRoles;

            Debug.Log($"[TestSession] role={role} net={ResolvedNetRole} scene={gameObject.scene.name}");
        }

        void Start()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null)
            {
                Debug.LogError("[TestSession] NetworkManager がシーンにありません。");
                return;
            }
            if (nm.IsListening) return;

            var transport = nm.GetComponent<UnityTransport>();
            if (transport != null) transport.SetConnectionData(address, port, "0.0.0.0");
            RolePrefabApproval.Configure(nm, pcNetworkPlayerPrefab, vrNetworkPlayerPrefab);

            switch (ResolvedNetRole)
            {
                case NetRole.Host:
                case NetRole.Offline:
                    ConnectionStatus = nm.StartHost() ? "Host" : "Host の開始に失敗（ポート使用中？）";
                    break;
                case NetRole.Client:
                    StartClient(nm);
                    break;
            }
        }

        void StartClient(NetworkManager nm)
        {
            m_ClientAttempts++;
            ConnectionStatus = nm.StartClient() ? $"Client 接続中…（{m_ClientAttempts} 回目）" : "Client の開始に失敗";
            m_ClientRetryAt = Time.unscaledTime + 4f;
        }

        void Update()
        {
            var nm = NetworkManager.Singleton;
            if (nm == null || ResolvedNetRole != NetRole.Client) return;

            if (nm.IsConnectedClient)
            {
                ConnectionStatus = "Client 接続済み";
                return;
            }

            // ホスト側の再生が遅れることがあるので、つながるまで再試行する
            if (Time.unscaledTime >= m_ClientRetryAt && m_ClientAttempts < 30)
            {
                if (nm.IsListening) nm.Shutdown();
                else StartClient(nm);
                m_ClientRetryAt = Time.unscaledTime + 1f;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        static PlayerRole Opposite(PlayerRole r) => r == PlayerRole.PC ? PlayerRole.VR : PlayerRole.PC;

        static bool IsPlaymodeClone()
        {
#if UNITY_EDITOR
            try { return !CurrentPlayer.IsMainEditor; } catch (Exception) { return false; }
#else
            return false;
#endif
        }

        static NetRole DetectNetRole()
        {
            foreach (var arg in Environment.GetCommandLineArgs())
            {
                if (arg.Equals("-babelHost", StringComparison.OrdinalIgnoreCase)) return NetRole.Host;
                if (arg.Equals("-babelClient", StringComparison.OrdinalIgnoreCase)) return NetRole.Client;
            }
#if UNITY_EDITOR
            return IsPlaymodeClone() ? NetRole.Client : NetRole.Host;
#else
            return NetRole.Host;
#endif
        }
    }
}
