using System;
using System.Collections;
using System.Linq;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Babel.Testing
{
    /// <summary>
    /// 本番のシーン（StartMenu → GameScene）で、ロビーの通しを自動で確かめる。起動引数で動く:
    /// <list type="bullet">
    /// <item><c>-babelLobbyTest host</c>: 部屋を作る → 相手を待つ → 開始 → GameScene → 待機画面へ戻る</item>
    /// <item><c>-babelLobbyTest join</c>: 一覧から "BabelTest-" の部屋を探して入り、相手の進行を確かめる</item>
    /// <item><c>-babelLobbyTest joincode:XXXX</c>: コードで入り、同じロールなら断られることを確かめる</item>
    /// <item><c>-babelLobbyTest leave:host|join|lanhost|lanjoin:IP</c>: 待機画面とゲーム中にログアウトし、戻り先を確かめる</item>
    /// <item><c>-babelLobbyTest stay:host|join|lanhost|lanjoin:IP</c>: 相手がログアウトしたときの残った側を確かめる</item>
    /// <item><c>-babelLobbyTest waitrejoin:host|lanhost</c> / <c>crash:join|lanjoin:IP</c> / <c>rejoin</c>: ゲーム中のクラッシュからの戻り（LobbyTestDriver.Crash.cs）</item>
    /// </list>
    /// 同じ PC で 2 つ動かすときは認証を分けるため <c>-PlayerArg:2</c> を付ける。エディタからは TestHooks.LobbyTest で始める。
    /// 結果は "[LobbyTest] PASS/FAIL" とログに出る。
    /// </summary>
    public partial class LobbyTestDriver : MonoBehaviour
    {
        const string k_RoomPrefix = "BabelTest-";

        string m_Mode;
        bool m_QuitWhenDone;
        int m_Pass, m_Fail;
        string m_LastFailure;

        public static LobbyTestDriver Instance { get; private set; }
        public bool IsRunning { get; private set; }
        public string Summary { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void FromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (!args[i].Equals("-babelLobbyTest", StringComparison.OrdinalIgnoreCase)) continue;
                bool quit = args.Any(a => a.Equals("-babelQuitWhenDone", StringComparison.OrdinalIgnoreCase));
                Begin(args[i + 1], quit);
                return;
            }
        }

        public static string Begin(string mode, bool quitWhenDone = false)
        {
            if (Instance != null && Instance.IsRunning) return "already running";
            var go = new GameObject("Lobby Test Driver");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<LobbyTestDriver>();
            Instance.m_Mode = mode;
            Instance.m_QuitWhenDone = quitWhenDone;
            Instance.StartCoroutine(Instance.Run());
            return $"lobby test started: {mode} (role {RoleResolver.Current})";
        }

        void Check(bool ok, string what)
        {
            if (ok) { m_Pass++; Debug.Log($"[LobbyTest] PASS {what}"); }
            else { m_Fail++; m_LastFailure = what; Debug.LogWarning($"[LobbyTest] FAIL {what}"); }
        }

        static IEnumerator WaitUntil(Func<bool> cond, float timeout)
        {
            float t = 0;
            while (!cond() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
        }

        static LobbyList ActiveLobbyList() =>
            FindObjectsByType<LobbyList>(FindObjectsSortMode.None).FirstOrDefault(l => l.isActiveAndEnabled);

        static bool InScene(string name) => SceneManager.GetActiveScene().name == name;
        static string LobbyScene => NetworkGameManager.Instance != null ? NetworkGameManager.Instance.LobbySceneName : "StartMenu";

        IEnumerator Run()
        {
            IsRunning = true;
            Debug.Log($"[LobbyTest] ---- {m_Mode} / role {RoleResolver.Current} ----");

            // 認証が済むまで
            yield return WaitUntil(() => NetworkGameManager.Instance != null &&
                (int)NetworkGameManager.CurrentConnectionState.Value >= (int)NetworkGameManager.ConnectionState.Authenticated, 60f);
            Check(NetworkGameManager.Instance != null && NetworkGameManager.Instance.IsAuthenticated(), "認証できた");
            if (m_Fail > 0) { Finish(); yield break; }

            if (m_Mode == "host") yield return Host();
            else if (m_Mode == "join") yield return Join();
            else if (m_Mode == "lanhost") yield return LanHost();
            else if (m_Mode == "lancreate") yield return LanCreate();
            else if (m_Mode == "lanlist") yield return LanFromList();
            else if (m_Mode == "lanthenonline") yield return LanThenOnline();
            else if (m_Mode.StartsWith("lanjoin")) yield return LanJoin(m_Mode.Contains(":") ? m_Mode.Substring(m_Mode.IndexOf(':') + 1) : "127.0.0.1");
            else if (m_Mode.StartsWith("joincode:")) yield return JoinByCodeExpectRejected(m_Mode.Substring("joincode:".Length));
            else if (m_Mode.StartsWith("leavegame:")) yield return Leaver(m_Mode.Substring("leavegame:".Length), gameOnly: true);
            else if (m_Mode.StartsWith("staygame:")) yield return Stayer(m_Mode.Substring("staygame:".Length), gameOnly: true);
            else if (m_Mode.StartsWith("crash:")) yield return Crasher(m_Mode.Substring("crash:".Length));
            else if (m_Mode.StartsWith("close:")) yield return Crasher(m_Mode.Substring("close:".Length), closeWindow: true);
            else if (m_Mode == "rejoin") yield return Rejoiner();
            else if (m_Mode.StartsWith("waitrejoin:")) yield return WaitRejoin(m_Mode.Substring("waitrejoin:".Length));
            else if (m_Mode.StartsWith("leave:")) yield return Leaver(m_Mode.Substring("leave:".Length));
            else if (m_Mode.StartsWith("stay:")) yield return Stayer(m_Mode.Substring("stay:".Length));
            else Check(false, $"不明なモード {m_Mode}");

            Finish();
        }

        void Finish()
        {
            Summary = $"[LobbyTest] DONE pass={m_Pass} fail={m_Fail}" + (m_Fail > 0 ? $" last failure: {m_LastFailure}" : "");
            Debug.Log(Summary);
            IsRunning = false;
            Application.logMessageReceived -= OnLog;
            if (m_QuitWhenDone) StartCoroutine(QuitSoon());
        }

        IEnumerator QuitSoon()
        {
            yield return new WaitForSecondsRealtime(3f);
            Application.Quit();
        }

        // ------------------------------------------------------------------

        IEnumerator Host()
        {
            var roomName = k_RoomPrefix + UnityEngine.Random.Range(1000, 9999);
            // 画面の「部屋を作る」と同じ経路
            LobbyController.Instance.CreateRoom(roomName, "");
            yield return WaitUntil(() => NetworkGameManager.Connected.Value, 60f);
            Check(NetworkGameManager.Connected.Value, $"部屋を作って接続できた（{roomName}）");
            if (!NetworkGameManager.Connected.Value) yield break;
            Debug.Log($"[LobbyTest] room={roomName} code={NetworkGameManager.ConnectedRoomCode}");
            yield return HostAfterConnected();
        }

        /// <summary>作成画面の「LAN で作る」と同じ処理で部屋を作る。</summary>
        IEnumerator LanCreate()
        {
            var roomName = k_RoomPrefix + "LAN-" + UnityEngine.Random.Range(1000, 9999);
            Check(LobbyController.Instance.CreateLanRoom(roomName), "LAN で部屋を作れた");
            yield return WaitUntil(() => NetworkGameManager.Connected.Value, 30f);
            Check(NetworkGameManager.Connected.Value, $"LAN の部屋に入った（{roomName}）");
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return HostAfterConnected();
        }

        /// <summary>LAN の部屋を作って抜けたあと、再起動せずにオンラインの部屋を作れる。</summary>
        IEnumerator LanThenOnline()
        {
            Check(LobbyController.Instance.CreateLanRoom(k_RoomPrefix + "LAN-switch"), "LAN で部屋を作れた");
            yield return WaitUntil(() => NetworkGameManager.Connected.Value, 30f);
            Check(NetworkGameManager.Connected.Value && NetworkGameManager.CurrentSessionType == SessionType.LocalOnly, "LAN の部屋に入った");
            LobbyController.Instance.Leave();
            yield return WaitUntil(() => !NetworkGameManager.Connected.Value && LobbyController.Instance.Phase == LobbyPhase.Browsing, 20f);
            yield return new WaitForSecondsRealtime(2f);
            Check(LobbyController.Instance.Phase == LobbyPhase.Browsing, "抜けて一覧に戻った");

            LobbyController.Instance.CreateRoom(k_RoomPrefix + "Online-switch", "");
            yield return WaitUntil(() => NetworkGameManager.Connected.Value || LobbyController.Instance.Phase == LobbyPhase.Failed, 60f);
            Check(NetworkGameManager.Connected.Value && NetworkGameManager.CurrentSessionType == SessionType.DistributedAuthority,
                $"続けてオンラインの部屋を作れた（{NetworkGameManager.CurrentSessionType} / {LobbyController.Instance.FailureText}）");
            yield return new WaitForSecondsRealtime(2f);
            LobbyController.Instance.Leave();
            yield return new WaitForSecondsRealtime(2f);
        }

        /// <summary>一覧に出た LAN の部屋（オンラインの部屋と同じ一覧）から入る。</summary>
        IEnumerator LanFromList()
        {
            LobbyEntry entry = default;
            bool found = false;
            LobbyController.Instance.BeginBrowsing();
            float t = 0;
            while (!found && t < 90f)
            {
                foreach (var e in LobbyController.Instance.Sessions)
                    if (e.IsLan && e.Joinable && e.Name.StartsWith(k_RoomPrefix)) { entry = e; found = true; break; }
                if (!found) { yield return new WaitForSecondsRealtime(1f); t += 1f; }
            }
            LobbyController.Instance.EndBrowsing();
            Check(found, found ? $"一覧に LAN の部屋が出る（{entry.Name} @ {entry.Lan.Address}:{entry.Lan.Port}）" : "一覧に LAN の部屋が出る");
            if (!found) yield break;
            LobbyController.Instance.JoinEntry(entry); // 一覧の「参加」と同じ経路
            yield return WaitUntil(() => NetworkGameManager.Connected.Value, 30f);
            Check(NetworkGameManager.Connected.Value, "一覧から LAN の部屋に入れた");
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return JoinAfterConnected();
        }

        /// <summary>LAN（直接接続）でホストになる。起動画面の「ホストになる」と同じ処理。</summary>
        IEnumerator LanHost()
        {
            Check(LobbyController.Instance.UseLan(), "LAN に切り替えられた");
            Check(LobbyController.Instance.HostLan(), "LAN のホストを開始できた");
            yield return WaitUntil(() => NetworkGameManager.Connected.Value, 30f);
            Check(NetworkGameManager.Connected.Value, "ホストとして接続できた");
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return HostAfterConnected();
        }

        /// <summary>LAN（直接接続）で参加する。起動画面の「このアドレスに参加」と同じ処理。</summary>
        IEnumerator LanJoin(string address)
        {
            Check(LobbyController.Instance.UseLan(), "LAN に切り替えられた");
            var transport = NetworkManager.Singleton.NetworkConfig.NetworkTransport as Unity.Netcode.Transports.UTP.UnityTransport;
            float t = 0;
            while (!NetworkGameManager.Connected.Value && t < 90f)
            {
                // ホストの起動を待ちながら再試行
                if (!NetworkManager.Singleton.IsListening)
                {
                    transport.SetConnectionData(address, transport.ConnectionData.Port);
                    NetworkGameManager.Instance.JoinLocalConnection();
                }
                yield return new WaitForSecondsRealtime(3f);
                t += 3f;
                if (!NetworkGameManager.Connected.Value && NetworkManager.Singleton.IsListening && !NetworkManager.Singleton.IsConnectedClient && t % 9f < 3f)
                    NetworkManager.Singleton.Shutdown();
            }
            Check(NetworkGameManager.Connected.Value, $"LAN で {address} に参加できた");
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return JoinAfterConnected();
        }

        IEnumerator HostAfterConnected()
        {

            var (ready, reason) = LobbyController.EvaluateStart();
            Check(!ready, $"1 人のうちは開始できない（{reason}）");

            yield return WaitUntil(() => LobbyController.EvaluateStart().ready, 180f);
            (ready, reason) = LobbyController.EvaluateStart();
            Check(ready, $"相手が入ったら開始できる（{(ready ? "OK" : reason)}）");
            if (!ready) yield break;

            // 開始ボタンと同じ処理
            LobbyController.Instance.StartGame("GameScene");

            yield return WaitUntil(() => InScene("GameScene") && Babel.Gameplay.GameManager.Instance != null && Babel.Gameplay.GameManager.Instance.IsSpawned, 30f);
            Check(InScene("GameScene"), "GameScene に移った");
            yield return WaitUntil(() => Babel.Gameplay.GameManager.Instance != null && Babel.Gameplay.GameManager.Instance.State == Babel.Gameplay.GameState.Playing, 20f);
            Check(Babel.Gameplay.GameManager.Instance != null && Babel.Gameplay.GameManager.Instance.State == Babel.Gameplay.GameState.Playing, "両者そろってゲームが始まった");

            yield return new WaitForSecondsRealtime(4f);
            NetworkGameManager.Instance.ReturnToWaitingRoom();
            yield return VerifyWaitingRoom();

            // 相手の確認を待ってから抜ける
            yield return new WaitForSecondsRealtime(8f);
            LobbyController.Instance.Leave();
            yield return new WaitForSecondsRealtime(2f);
        }

        IEnumerator Join()
        {
            ISessionInfo target = null;
            float t = 0;
            while (target == null && t < 120f)
            {
                var query = MultiplayerService.Instance.QuerySessionsAsync(GameSession.GetQuickJoinFilterOptions());
                while (!query.IsCompleted) yield return null;
                if (!query.IsFaulted)
                    target = query.Result.Sessions.FirstOrDefault(s => s.Name.StartsWith(k_RoomPrefix) && GameSession.CanJoinLobby(s));
                if (target == null) { yield return new WaitForSecondsRealtime(3f); t += 3f; }
            }
            Check(target != null, $"一覧にテスト用の部屋が出る{(target != null ? $"（{target.Name}）" : "")}");
            if (target == null) yield break;

            LobbyController.Instance.JoinSession(target); // 一覧の「参加」と同じ経路
            yield return WaitUntil(() => NetworkGameManager.Connected.Value, 60f);
            Check(NetworkGameManager.Connected.Value, "部屋に参加できた");
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return JoinAfterConnected();
        }

        IEnumerator JoinAfterConnected()
        {

            yield return WaitUntil(() => FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None).Count(p => p.IsSpawned) >= 2, 30f);
            if (ActiveLobbyList() != null)
            {
                var info = FindObjectsByType<GreetingBoardUI>(FindObjectsSortMode.None).Any(g => g.isActiveAndEnabled);
                Check(info, "待機画面（部屋情報）が出ている");
            }
            else Debug.Log($"[LobbyTest] SKIP 待機画面の表示確認（{RoleResolver.Current} 用のロビー UI がシーンで無効）");

            yield return WaitUntil(() => InScene("GameScene"), 180f);
            Check(InScene("GameScene"), "ホストの開始で GameScene に移った");
            yield return WaitUntil(() => InScene(LobbyScene), 60f);
            yield return VerifyWaitingRoom();

            // ホストが抜けるのを待つ（部屋の後片付けはホスト側）
            yield return WaitUntil(() => !NetworkGameManager.Connected.Value, 30f);
        }

        IEnumerator VerifyWaitingRoom()
        {
            yield return WaitUntil(() => InScene(LobbyScene), 30f);
            Check(InScene(LobbyScene), "待機画面のシーンに戻った");
            yield return new WaitForSecondsRealtime(1.5f);
            Check(NetworkGameManager.Connected.Value, "部屋に入ったまま戻った（切断されていない）");
            Check(FindObjectsByType<NetworkManager>(FindObjectsSortMode.None).Length == 1, "Network Manager は 1 つだけ（複製は捨てられた）");
            Check(LobbyController.Instance.Phase == LobbyPhase.Connected, $"ロビーの状態が待機（{LobbyController.Instance.Phase}）");
            if (ActiveLobbyList() == null)
            {
                // シーンでこのロールのロビー UI が無効にされている（作業中の UI など）ので、画面の確認は省く
                Debug.Log($"[LobbyTest] SKIP 待機画面の表示確認（{RoleResolver.Current} 用のロビー UI がシーンで無効）");
            }
            else
            {
                var info = FindObjectsByType<GreetingBoardUI>(FindObjectsSortMode.None).Any(g => g.isActiveAndEnabled);
                Check(info, "一覧ではなく待機画面（部屋情報）が出ている");
                int slots = FindObjectsByType<PlayerSlot>(FindObjectsSortMode.None).Count(s => s.isActiveAndEnabled);
                Check(slots >= 2, $"参加者一覧に 2 人いる（{slots}）");
            }
            Check(LobbyController.EvaluateStart().ready || !NetworkGameManager.HasGameAuthority, "もう一度開始できる状態");
        }

        IEnumerator JoinByCodeExpectRejected(string code)
        {
            // 画面の「コードで参加」と同じ経路
            var lobby = LobbyController.Instance;
            lobby.JoinByCode(code, null);
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Failed || NetworkGameManager.Connected.Value, 60f);
            Check(lobby.Phase == LobbyPhase.Failed && !NetworkGameManager.Connected.Value,
                $"同じロールの部屋にはコードでも入れない（{(lobby.Phase == LobbyPhase.Failed ? lobby.FailureText : "失敗にならなかった")}）");
            lobby.DismissFailure();
            Check(lobby.Phase == LobbyPhase.Browsing, "失敗を閉じると一覧に戻る");
        }
    }
}
