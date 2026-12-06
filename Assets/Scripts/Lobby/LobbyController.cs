using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Multiplayer;
using UnityEngine;

/// <summary>ロビー画面の段階。PC 用・VR 用の画面はこれを見てパネルを切り替える。</summary>
public enum LobbyPhase
{
    /// <summary>部屋の一覧を見ている（未接続）</summary>
    Browsing,
    /// <summary>部屋の作成・参加の途中</summary>
    Connecting,
    /// <summary>部屋に入っている（待機画面）</summary>
    Connected,
    /// <summary>接続に失敗した（理由は <see cref="LobbyController.FailureText"/>）</summary>
    Failed,
    /// <summary>接続が切れた部屋に戻るかを聞いている（文は <see cref="LobbyController.RejoinPromptText"/>）</summary>
    RejoinPrompt,
}

/// <summary>一覧に出す部屋 1 つ分。オンラインの部屋（<see cref="Session"/>）か、同じネットワークの LAN の部屋（<see cref="Lan"/>）。</summary>
public readonly struct LobbyEntry
{
    public readonly ISessionInfo Session;
    public readonly LanRoom Lan;
    public readonly bool IsLan;
    public readonly bool Joinable;
    /// <summary>参加できない理由（参加できるときは空）</summary>
    public readonly string Note;

    public LobbyEntry(ISessionInfo session, bool joinable, string note)
    {
        Session = session;
        Lan = default;
        IsLan = false;
        Joinable = joinable;
        Note = note;
    }

    public LobbyEntry(LanRoom lan)
    {
        Session = null;
        Lan = lan;
        IsLan = true;
        bool sameBuild = BuildIdentity.IsCompatible(lan.Build);
        Joinable = lan.Joinable && sameBuild;
        Note = !sameBuild ? BuildIdentity.MismatchText : lan.Players >= lan.MaxPlayers ? "満員" : lan.InGame ? "ゲーム中" : "";
    }

    public string Name => IsLan ? Lan.Name : Session?.Name ?? "";
}

/// <summary>
/// ロビー（名前・部屋の一覧・作成・参加・開始）の状態と操作を 1 か所にまとめたもの。
/// 一覧にはオンラインの部屋と、同じネットワークで見つかった LAN の部屋（<see cref="LanDiscovery"/>）を混ぜて出す。
/// 作成はオンライン（<see cref="CreateRoom"/>）と LAN（<see cref="CreateLanRoom"/>）の 2 通り。参加は部屋の種類に合わせて切り替える。
/// PC 用と VR 用の画面（<see cref="LobbyList"/>、<see cref="GameStartButton"/>）はここを読んで表示し、ボタンからここの操作を呼ぶだけにする。
/// シーンをまたいで残る（ゲームから待機画面へ戻っても状態が続く）。最初に <see cref="Instance"/> を読んだときに作られる。
/// </summary>
public class LobbyController : MonoBehaviour
{
    const float k_LanJoinTimeout = 4.5f;
    const string k_NameKey = "Babel.PlayerName";
    const float k_AutoRefreshTime = 5f;
    const float k_RefreshCooldown = 0.5f;
    /// <summary>接続が切れたあと、同じ部屋への入り直しを試し続ける秒数</summary>
    const float k_RejoinWindow = 90f;
    const float k_RejoinAttemptTimeout = 15f;
    const float k_RejoinInterval = 3f;
    /// <summary>入っていた部屋の記録（端末に保存）。クラッシュや電源断のあとに起動し直しても戻れるように</summary>
    const string k_LastRoomKeyBase = "Babel.LastRoom";
    /// <summary>同じ PC で複数起動したとき（-PlayerArg:N）に記録が混ざらないよう、保存先を分ける。</summary>
    static string k_LastRoomKey => k_LastRoomKeyBase + MultiplayAuthentification.GetPlayerIDArg();
    /// <summary>記録を書き直す間隔（最後に部屋にいた時刻）</summary>
    const float k_LastRoomTouchInterval = 15f;
    /// <summary>最後に部屋にいてからこの秒数を過ぎた記録は使わない（部屋がもうない見込みが高い）</summary>
    const double k_LastRoomTtl = 15 * 60;
    /// <summary>自分から抜けるとき、相手への知らせが届くのを待つ秒数</summary>
    const float k_LeaveNoticeDelay = 0.3f;

    static LobbyController s_Instance;

    public static LobbyController Instance
    {
        get
        {
            if (s_Instance == null)
            {
                var go = new GameObject(nameof(LobbyController));
                DontDestroyOnLoad(go);
                s_Instance = go.AddComponent<LobbyController>();
            }
            return s_Instance;
        }
    }

    /// <summary>段階や表示用の文字が変わったとき。</summary>
    public event Action Changed;

    /// <summary>部屋の一覧が更新されたとき。</summary>
    public event Action SessionsChanged;

    public LobbyPhase Phase { get; private set; } = LobbyPhase.Browsing;

    /// <summary>接続処理の途中経過（「Status: …」として出す）</summary>
    public string StatusText { get; private set; } = "";

    /// <summary>失敗の理由</summary>
    public string FailureText { get; private set; } = "";

    /// <summary>接続中・接続後に出す「Joining …」</summary>
    public string JoiningText { get; private set; } = "";

    /// <summary>入ろうとしている / 入っている部屋の名前（コード参加ならコード）</summary>
    public string RoomLabel { get; private set; } = "";

    /// <summary>部屋を作るときの名前の初期値。名前を決めると「〜's Room」になる。</summary>
    public string RoomName { get; private set; }

    /// <summary>自分の名前（次回のために保存する）。</summary>
    public string PlayerName { get; private set; } = "Player";

    public IReadOnlyList<LobbyEntry> Sessions => m_Sessions;

    /// <summary>一覧の再取得を待つ時間の進み（0〜1）。1 なら再取得できる。</summary>
    public float RefreshCooldown01 => m_CooldownUntil <= Time.unscaledTime ? 1f : 1f - (m_CooldownUntil - Time.unscaledTime) / k_RefreshCooldown;

    public bool CanRefresh => RefreshCooldown01 >= 1f;

    readonly List<LobbyEntry> m_Sessions = new();
    readonly List<LobbyEntry> m_OnlineSessions = new();
    LanDiscovery m_Lan;
    NetworkGameManager m_HookedManager;
    int m_Browsers;
    float m_CooldownUntil;
    float m_NextAutoRefresh;
    bool m_Querying;
    Coroutine m_LanJoinCheck;
    /// <summary>自分の操作（ログアウト・キャンセル）で抜けている途中</summary>
    bool m_LeavingByChoice;
    /// <summary>今の部屋に LAN のクライアントとして入っている（ホストが抜けると部屋がなくなる）</summary>
    bool m_LanClient;

    /// <summary>最後に入っていた部屋（接続が切れたときに入り直すため）。端末にも保存する</summary>
    [Serializable]
    struct LastRoom
    {
        public bool valid;
        public bool lan;
        public string sessionId;
        public string name;
        public string address;
        public ushort port;
        public int role;
        /// <summary>最後にその部屋にいた時刻（UTC の秒）</summary>
        public long lastSeen;
        /// <summary>最後に見たとき、ゲーム中だった</summary>
        public bool inGame;
    }
    LastRoom m_LastRoom;
    float m_NextTouch;
    bool m_StartupChecked;

    /// <summary>戻るかを聞く文（<see cref="LobbyPhase.RejoinPrompt"/> のとき）。</summary>
    public string RejoinPromptText { get; private set; } = "";
    Coroutine m_Rejoin;
    /// <summary>入り直しの今回の試みが失敗した（部屋に入れなかった）</summary>
    bool m_RejoinAttemptFailed;

    /// <summary>接続が切れて、同じ部屋に入り直そうとしている途中。</summary>
    public bool IsRejoining => m_Rejoin != null;

    void Awake()
    {
        if (s_Instance != null && s_Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        s_Instance = this;
        var saved = PlayerPrefs.GetString(k_NameKey, "");
        PlayerName = string.IsNullOrWhiteSpace(saved) ? CurrentPlayerName() : saved;
        if (string.IsNullOrWhiteSpace(PlayerName)) PlayerName = "Player";
        ApplyPlayerName();
        m_Lan = gameObject.AddComponent<LanDiscovery>();
        m_Lan.Changed += ComposeSessions;
        GameSession.status.Subscribe(OnStatus);
        NetworkGameManager.Connected.Subscribe(OnConnectedChanged);
        Phase = NetworkGameManager.Connected.Value ? LobbyPhase.Connected : LobbyPhase.Browsing;
    }

    // ウィンドウを閉じて終えたときは、接続が切れたのと同じ扱いにする（部屋の記録を残し、相手は戻りを待つ）。
    // 自分から抜けた扱いにするのは、メニューの「ルームを出る」「ゲームを終了」だけ
    bool m_QuitApproved;

    void OnDestroy()
    {
        if (s_Instance != this) return;
        s_Instance = null;
        if (m_Lan != null) m_Lan.Changed -= ComposeSessions;
        GameSession.status.Unsubscribe(OnStatus);
        NetworkGameManager.Connected.Unsubscribe(OnConnectedChanged);
        Unhook();
    }

    void Update()
    {
        // NetworkGameManager は起動順やシーン読み込みで後から現れるので、見つけたら購読する
        if (m_HookedManager != NetworkGameManager.Instance)
        {
            Unhook();
            m_HookedManager = NetworkGameManager.Instance;
            if (m_HookedManager != null)
            {
                m_HookedManager.OnConnectionUpdated += OnStatus;
                m_HookedManager.OnConnectionFailedAction += OnFailed;
            }
        }

        CheckSavedRoomOnStartup();
        TouchLastRoom();

        // 一覧を表示している画面があるあいだだけ自動で取り直す
        if (m_Browsers > 0 && Phase == LobbyPhase.Browsing && Time.unscaledTime >= m_NextAutoRefresh)
            RefreshSessions();
    }

    void Unhook()
    {
        if (m_HookedManager == null) return;
        m_HookedManager.OnConnectionUpdated -= OnStatus;
        m_HookedManager.OnConnectionFailedAction -= OnFailed;
        m_HookedManager = null;
    }

    // ------------------------------------------------------------------
    // 状態の変化
    // ------------------------------------------------------------------

    void SetPhase(LobbyPhase phase)
    {
        Phase = phase;
        if (phase == LobbyPhase.Browsing) m_NextAutoRefresh = 0f; // 一覧に戻ったらすぐ取り直す
        Changed?.Invoke();
    }

    void OnStatus(string update)
    {
        StatusText = update ?? "";
        Changed?.Invoke();
    }

    void OnFailed(string reason)
    {
        // 入り直しの途中の失敗は、次の試みに回す（失敗の画面は出さない）
        if (IsRejoining)
        {
            m_RejoinAttemptFailed = true;
            return;
        }
        Fail(reason);
    }

    void Fail(string reason)
    {
        StopLanJoinCheck();
        FailureText = reason ?? "";
        UtilTools.Log($"LobbyController: connection failed ({FailureText})", 1);
        SetPhase(LobbyPhase.Failed);
    }

    void OnConnectedChanged(bool connected)
    {
        if (connected)
        {
            StopLanJoinCheck();
            m_LeavingByChoice = false;
            var nm = NetworkManager.Singleton;
            m_LanClient = NetworkGameManager.CurrentSessionType == SessionType.LocalOnly && nm != null && !nm.IsServer;
            if (!string.IsNullOrEmpty(NetworkGameManager.ConnectedRoomName.Value))
                RoomLabel = NetworkGameManager.ConnectedRoomName.Value;
            RememberRoom();
            if (m_Rejoin != null)
            {
                StopCoroutine(m_Rejoin);
                m_Rejoin = null;
            }
            SetPhase(LobbyPhase.Connected);
        }
        else if (Phase == LobbyPhase.Connected)
        {
            if (m_LeavingByChoice || !Application.isPlaying)
            {
                m_LeavingByChoice = false;
                ForgetRoom();
                SetPhase(LobbyPhase.Browsing);
            }
            else if (NetworkManager.Singleton != null && NetworkManager.Singleton.DisconnectReason == k_HostClosedReason)
            {
                // ホストが部屋を閉じた。入り直さない
                // （Netcode は通信が止まっただけでも「[Disconnect Event]…」という理由を入れるので、こちらが送った理由と比べる）
                ForgetRoom();
                Fail(k_HostClosedReason);
            }
            else if (m_LastRoom.valid)
            {
                // 自分で抜けたのではない。同じ部屋に戻るかを聞く（ゲーム中なら続きから）
                AskRejoin($"「{m_LastRoom.name}」との接続が切れました。{(m_LastRoom.inGame ? "ゲームに" : "部屋に")}戻りますか？");
            }
            else
            {
                // 入り直せない（LAN で自分がホストだった）。理由を失敗パネルに出す（OK で一覧に戻る）
                Fail(m_LanClient
                    ? "ホストが切断しました"
                    : "部屋との接続が切れました");
            }
        }
    }

    // ------------------------------------------------------------------
    // 入り直し
    // ------------------------------------------------------------------

    /// <summary>入った部屋を覚える（端末にも保存する）。LAN のホストは、自分が抜けると部屋がなくなるので覚えない。</summary>
    void RememberRoom()
    {
        m_LastRoom = default;
        if (NetworkGameManager.CurrentSessionType == SessionType.LocalOnly)
        {
            if (!m_LanClient) { SaveLastRoom(); return; }
            var transport = NetworkManager.Singleton != null ? NetworkManager.Singleton.NetworkConfig.NetworkTransport as UnityTransport : null;
            if (transport == null) return;
            m_LastRoom = new LastRoom
            {
                valid = true, lan = true, name = RoomLabel,
                address = transport.ConnectionData.Address, port = transport.ConnectionData.Port,
            };
        }
        else
        {
            var session = NetworkGameManager.Instance != null ? NetworkGameManager.Instance.sessionManager.currentSession : null;
            if (session == null) { SaveLastRoom(); return; }
            m_LastRoom = new LastRoom { valid = true, lan = false, sessionId = session.Id, name = session.Name };
        }
        m_LastRoom.role = (int)RoleResolver.Current;
        m_NextTouch = 0f;
        TouchLastRoom();
    }

    /// <summary>部屋にいる間、最後にいた時刻とゲーム中かを定期的に書き直す（いつ落ちても記録が残るように）。</summary>
    void TouchLastRoom()
    {
        if (!m_LastRoom.valid || !NetworkGameManager.Connected.Value || Time.unscaledTime < m_NextTouch) return;
        m_NextTouch = Time.unscaledTime + k_LastRoomTouchInterval;
        m_LastRoom.lastSeen = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        m_LastRoom.inGame = NetworkGameManager.Instance != null &&
                            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != NetworkGameManager.Instance.LobbySceneName;
        SaveLastRoom();
    }

    void SaveLastRoom()
    {
        if (m_LastRoom.valid) PlayerPrefs.SetString(k_LastRoomKey, JsonUtility.ToJson(m_LastRoom));
        else PlayerPrefs.DeleteKey(k_LastRoomKey);
        // 電源が落ちても残るよう、すぐ書き出す
        PlayerPrefs.Save();
    }

    /// <summary>覚えた部屋を忘れる（自分から抜けた・戻らないと選んだ・戻れなかった）。</summary>
    void ForgetRoom()
    {
        m_LastRoom = default;
        SaveLastRoom();
    }

    /// <summary>
    /// 起動して最初にロビーが使えるようになったとき、前回の部屋の記録が残っていれば（クラッシュや電源断で落ちた）戻るかを聞く。
    /// ロールを選び終え、認証が済み（オンラインの部屋のとき）、一覧を見ている状態になるまで待つ。
    /// </summary>
    void CheckSavedRoomOnStartup()
    {
        if (m_StartupChecked) return;
        if (LaunchModeScreen.IsOpen || RoleResolver.NeedsLaunchChoice || NetworkGameManager.Instance == null) return;
        if (Phase != LobbyPhase.Browsing || NetworkGameManager.Connected.Value) { m_StartupChecked = true; return; }

        var json = PlayerPrefs.GetString(k_LastRoomKey, "");
        if (string.IsNullOrEmpty(json)) { m_StartupChecked = true; return; }
        LastRoom saved;
        try { saved = JsonUtility.FromJson<LastRoom>(json); }
        catch (Exception) { m_StartupChecked = true; ForgetRoom(); return; }

        // オンラインの部屋は、認証が済んでから
        if (!saved.lan && (int)NetworkGameManager.CurrentConnectionState.Value < (int)NetworkGameManager.ConnectionState.Authenticated) return;
        m_StartupChecked = true;

        double age = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - saved.lastSeen;
        if (!saved.valid || age > k_LastRoomTtl) { ForgetRoom(); return; }
        // 別のロールで起動したときは聞かない（記録は残す）
        if (saved.role != (int)RoleResolver.Current) return;

        m_LastRoom = saved;
        AskRejoin($"前回の{(saved.inGame ? "ゲーム" : "部屋")}「{saved.name}」は途中で終わっています。戻りますか？");
    }

    void AskRejoin(string text)
    {
        RejoinPromptText = text;
        RoomLabel = m_LastRoom.name;
        SetPhase(LobbyPhase.RejoinPrompt);
    }

    /// <summary>テスト用。架空の部屋について「戻りますか？」を出す（見た目の確認用。「戻る」を押すと入り直しに失敗する）。</summary>
    public void DebugShowRejoinPrompt(string roomName)
    {
        m_LastRoom = new LastRoom { valid = true, lan = true, name = roomName, address = "127.0.0.1", port = 7777, role = (int)RoleResolver.Current };
        AskRejoin($"「{roomName}」との接続が切れました。ゲームに戻りますか？");
    }

    /// <summary>「戻る」。覚えた部屋に入り直す。</summary>
    public void AcceptRejoin()
    {
        if (Phase != LobbyPhase.RejoinPrompt || !m_LastRoom.valid) return;
        if (m_Rejoin != null) StopCoroutine(m_Rejoin);
        m_Rejoin = StartCoroutine(Rejoin());
    }

    /// <summary>「戻らない」。覚えた部屋を忘れて一覧に戻る。</summary>
    public void DeclineRejoin()
    {
        if (Phase != LobbyPhase.RejoinPrompt) return;
        ForgetRoom();
        SetPhase(LobbyPhase.Browsing);
    }

    /// <summary>
    /// 接続が切れたとき、同じ部屋へ入り直すのを一定時間くり返す。入れたら <see cref="OnConnectedChanged"/> で終わる。
    /// 途中は「接続中」の画面（キャンセルできる）を出し、あきらめたら失敗の画面を出す。
    /// </summary>
    IEnumerator Rejoin()
    {
        var room = m_LastRoom;
        BeginConnecting($"「{room.name}」に入り直しています…", room.name);
        float giveUpAt = Time.unscaledTime + k_RejoinWindow;
        int attempt = 0;
        while (Time.unscaledTime < giveUpAt)
        {
            attempt++;
            StatusText = $"接続が切れました。入り直しています（{attempt} 回目）";
            Changed?.Invoke();
            UtilTools.Log($"LobbyController: rejoin attempt {attempt} to {room.name}", 0);

            // 前の接続の後始末が終わるのを待つ
            yield return new WaitUntil(() => NetworkManager.Singleton == null || !NetworkManager.Singleton.ShutdownInProgress);
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
            yield return null;

            m_RejoinAttemptFailed = false;
            if (room.lan)
            {
                // LAN 用の通信に切り替えてから、接続先を入れる
                bool lanReady = UseLan();
                var transport = NetworkManager.Singleton != null ? NetworkManager.Singleton.NetworkConfig.NetworkTransport as UnityTransport : null;
                if (transport != null && lanReady)
                {
                    transport.SetConnectionData(room.address, room.port);
                    bool clientStarted = NetworkGameManager.Instance.JoinLocalConnection(room.name);
                    UtilTools.Log($"LobbyController: LAN rejoin to {transport.ConnectionData.Address}:{transport.ConnectionData.Port} started={clientStarted} transport={transport.GetInstanceID()}", 0);
                }
            }
            else if (UseOnlineQuiet())
            {
                NetworkGameManager.Instance.RejoinSession(room.sessionId);
            }

            float started = Time.unscaledTime;
            while (Time.unscaledTime < started + k_RejoinAttemptTimeout && !NetworkGameManager.Connected.Value)
            {
                // 入れなかった（オンライン: 部屋がない・満員など / LAN: ホストが応答しない・断られた）ときは、すぐ次へ
                if (m_RejoinAttemptFailed) break;
                if (room.lan && Time.unscaledTime > started + 1f && (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening)) break;
                yield return null;
            }
            if (NetworkGameManager.Connected.Value) yield break; // OnConnectedChanged が後を引き継ぐ

            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
            yield return new WaitForSecondsRealtime(k_RejoinInterval);
        }

        m_Rejoin = null;
        ForgetRoom();
        Fail(room.lan ? "ホストに接続できませんでした（部屋がなくなったか、ネットワークがつながっていません）"
                      : "部屋に入り直せませんでした（部屋がなくなったか、ネットワークがつながっていません）");
    }

    /// <summary>オンラインに切り替える（失敗の画面は出さない）。</summary>
    bool UseOnlineQuiet()
    {
        var session = NetworkGameManager.Instance != null ? NetworkGameManager.Instance.sessionManager : null;
        return session != null && session.UseOnline();
    }

    // ------------------------------------------------------------------
    // 一覧
    // ------------------------------------------------------------------

    /// <summary>一覧を表示する画面が開いた / 閉じた。開いているあいだ一覧を自動更新する。</summary>
    public void BeginBrowsing() { m_Browsers++; m_NextAutoRefresh = 0f; }
    public void EndBrowsing() { m_Browsers = Mathf.Max(0, m_Browsers - 1); }

    /// <summary>部屋の一覧を取り直す（連打は間引く）。</summary>
    public async void RefreshSessions()
    {
        m_NextAutoRefresh = Time.unscaledTime + k_AutoRefreshTime;
        if (m_Querying || !CanRefresh) return;
        if ((int)NetworkGameManager.CurrentConnectionState.Value < (int)NetworkGameManager.ConnectionState.Authenticated) return;
        if (Application.internetReachability == NetworkReachability.NotReachable) return;

        m_CooldownUntil = Time.unscaledTime + k_RefreshCooldown;
        m_Querying = true;
        QuerySessionsResults results;
        try
        {
            results = await MultiplayerService.Instance.QuerySessionsAsync(GameSession.GetQuickJoinFilterOptions());
        }
        catch (Exception e)
        {
            // 回数制限や通信エラー。次の自動更新でまた試す
            UtilTools.Log($"LobbyController: failed to query sessions: {e.Message}", 1);
            return;
        }
        finally
        {
            m_Querying = false;
        }
        if (this == null) return;

        m_OnlineSessions.Clear();
        if (results != null)
        {
            foreach (var session in results.Sessions)
            {
                if (GameSession.CheckForSessionFilter(session)) continue;
                if (GameSession.CheckForIncompatibilityFilter(session))
                    m_OnlineSessions.Add(new LobbyEntry(session, false, BuildIdentity.MismatchText));
                else if (GameSession.IsReservedForOther(session.Properties))
                {
                    // 接続が切れた人の戻りを待っている部屋は、その人以外の一覧には出さない
                }
                else if (GameSession.CanJoinLobby(session))
                    m_OnlineSessions.Add(new LobbyEntry(session, true, ""));
            }
        }
        ComposeSessions();
    }

    /// <summary>オンラインの部屋と LAN の部屋をまとめて一覧にする（区別せず名前順）。</summary>
    void ComposeSessions()
    {
        m_Sessions.Clear();
        m_Sessions.AddRange(m_OnlineSessions);
        if (m_Lan != null)
            foreach (var room in m_Lan.Rooms)
            {
                // 接続が切れた人の戻りを待っている部屋は、その人以外の一覧には出さない
                if (!string.IsNullOrEmpty(room.Reserved) && room.Reserved != PlayerIdentity.Current) continue;
                m_Sessions.Add(new LobbyEntry(room));
            }
        m_Sessions.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
        SessionsChanged?.Invoke();
    }

    // ------------------------------------------------------------------
    // 作成・参加
    // ------------------------------------------------------------------

    public void SetRoomName(string roomName)
    {
        if (string.IsNullOrWhiteSpace(roomName)) return;
        RoomName = roomName.Trim();
        Changed?.Invoke();
    }

    /// <summary>名前を変える（ロビーの名前欄から）。次回のために保存し、部屋名の初期値も合わせる。</summary>
    public void SetPlayerName(string playerName)
    {
        playerName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName.Trim();
        PlayerName = playerName;
        PlayerPrefs.SetString(k_NameKey, playerName);
        PlayerPrefs.Save();
        ApplyPlayerName();
        Changed?.Invoke();
    }

    void ApplyPlayerName()
    {
        if (LocalPlayerData.Instance != null) LocalPlayerData.Instance.SetPlayerName(PlayerName);
        NetworkGameManager.LocalPlayerName.Value = PlayerName;
        RoomName = $"{PlayerName}'s Room";
    }

    /// <summary>オンラインで部屋を作る。</summary>
    public void CreateRoom(string roomName, string password)
    {
        if (string.IsNullOrWhiteSpace(roomName) || roomName == "<Room Name>") roomName = RoomName;
        RoomName = roomName;
        if (!UseOnline()) return;
        BeginConnecting($"Joining {roomName}", roomName);
        NetworkGameManager.Instance.CreateNewLobby(roomName, !string.IsNullOrEmpty(password), password);
    }

    /// <summary>LAN（同じネットワーク）で部屋を作る。同じネットワークの人の一覧に出る。</summary>
    public bool CreateLanRoom(string roomName)
    {
        if (string.IsNullOrWhiteSpace(roomName) || roomName == "<Room Name>") roomName = RoomName;
        RoomName = roomName;
        if (!UseLan())
        {
            Fail("LAN に切り替えられませんでした");
            return false;
        }
        return HostLan(roomName);
    }

    public void JoinByCode(string code, string password)
    {
        code = (code ?? "").Trim().ToUpperInvariant();
        if (!UseOnline()) return;
        BeginConnecting($"Joining Room: {code}", $"Room: {code}");
        NetworkGameManager.Instance.JoinLobbyByCode(code, password);
    }

    public void JoinSession(ISessionInfo session)
    {
        if (!UseOnline()) return;
        BeginConnecting($"Joining {session.Name}", session.Name);
        NetworkGameManager.Instance.JoinLobbySpecific(session);
    }

    /// <summary>一覧の部屋に入る（オンラインか LAN かは部屋に合わせる）。</summary>
    public void JoinEntry(LobbyEntry entry)
    {
        if (!entry.Joinable) return;
        if (entry.IsLan) JoinLanRoom(entry.Lan);
        else JoinSession(entry.Session);
    }

    /// <summary>同じネットワークで見つかった部屋に入る。</summary>
    public bool JoinLanRoom(LanRoom room)
    {
        if (!UseLan())
        {
            Fail("LAN に切り替えられませんでした");
            return false;
        }
        var transport = NetworkManager.Singleton != null ? NetworkManager.Singleton.NetworkConfig.NetworkTransport as UnityTransport : null;
        if (transport == null)
        {
            Fail("通信の設定が見つかりません");
            return false;
        }
        transport.SetConnectionData(room.Address, room.Port);
        return JoinLan(room.Name);
    }

    /// <summary>オンラインに切り替える。インターネットにつながらないなどで切り替えられなければ失敗を出す。</summary>
    bool UseOnline()
    {
        var session = NetworkGameManager.Instance != null ? NetworkGameManager.Instance.sessionManager : null;
        if (session != null && session.UseOnline()) return true;
        Fail("オフラインです");
        return false;
    }

    /// <summary>
    /// 部屋から出る（VR メニューの「ログアウト」など）。一覧に戻る。
    /// ゲーム中なら、先に相手へ「自分から出た」と知らせる（相手は待たずに待機画面へ戻る）。
    /// </summary>
    public void Leave()
    {
        m_LeavingByChoice = true;
        ForgetRoom();
        if (NotifyLeaving()) StartCoroutine(AfterLeaveNotice(() => { if (NetworkGameManager.Instance != null) NetworkGameManager.Instance.Disconnect(); }));
        else if (NetworkGameManager.Instance != null) NetworkGameManager.Instance.Disconnect();
    }

    /// <summary>ゲームを終了する。ゲーム中なら、先に相手へ「自分から出た」と知らせる。</summary>
    public void QuitGame()
    {
        if (m_QuitApproved) return;
        m_QuitApproved = true;
        m_LeavingByChoice = true;
        ForgetRoom();
        if (NotifyLeaving()) StartCoroutine(AfterLeaveNotice(QuitNow));
        else QuitNow();
    }

    static void QuitNow()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    const string k_HostClosedReason = "ホストが部屋を閉じたので、一覧に戻ります";

    /// <summary>
    /// 自分から抜けることを相手に知らせる。知らせを送ったら true（届くまで少し待ってから抜ける）。
    /// LAN のホストは、相手を理由付きで切断する（相手は入り直しを試さずに一覧へ戻る）。
    /// </summary>
    static bool NotifyLeaving()
    {
        bool sent = false;
        var game = Babel.Gameplay.GameManager.Instance;
        if (game != null && game.IsSpawned)
        {
            game.NotifyLeavingByChoice();
            sent = true;
        }
        var nm = NetworkManager.Singleton;
        if (nm != null && nm.IsServer && !nm.DistributedAuthorityMode && NetworkGameManager.CurrentSessionType == SessionType.LocalOnly)
        {
            foreach (var id in nm.ConnectedClientsIds.ToList())
                if (id != nm.LocalClientId) { nm.DisconnectClient(id, k_HostClosedReason); sent = true; }
        }
        return sent;
    }

    IEnumerator AfterLeaveNotice(Action then)
    {
        yield return new WaitForSecondsRealtime(k_LeaveNoticeDelay);
        then();
    }

    public void Cancel()
    {
        m_LeavingByChoice = true;
        ForgetRoom();
        if (m_Rejoin != null)
        {
            StopCoroutine(m_Rejoin);
            m_Rejoin = null;
            if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening) NetworkManager.Singleton.Shutdown();
        }
        StopLanJoinCheck();
        if (NetworkGameManager.Instance != null) NetworkGameManager.Instance.CancelMatchmaking();
        SetPhase(LobbyPhase.Browsing);
    }

    /// <summary>失敗表示を閉じて一覧に戻る。</summary>
    public void DismissFailure()
    {
        if (Phase != LobbyPhase.Failed) return;
        FailureText = "";
        SetPhase(NetworkGameManager.Connected.Value ? LobbyPhase.Connected : LobbyPhase.Browsing);
    }

    void BeginConnecting(string joiningText, string roomLabel)
    {
        m_LeavingByChoice = false;
        StatusText = "";
        FailureText = "";
        JoiningText = joiningText;
        RoomLabel = roomLabel;
        SetPhase(LobbyPhase.Connecting);
    }

    // ------------------------------------------------------------------
    // LAN（直接接続）
    // ------------------------------------------------------------------

    /// <summary>LAN（直接接続）に切り替える。接続中は切り替えられない。</summary>
    public bool UseLan()
    {
        var session = NetworkGameManager.Instance != null ? NetworkGameManager.Instance.sessionManager : null;
        return session != null && session.UseLocalOnly();
    }

    public bool HostLan(string roomName = null)
    {
        BeginConnecting("Hosting on LAN", string.IsNullOrWhiteSpace(roomName) ? "LAN" : roomName);
        if (NetworkGameManager.Instance.HostLocalConnection(roomName)) return true;
        UtilTools.LogError("Failed to host local room");
        Fail("Room already exists or could not be created");
        return false;
    }

    /// <summary>
    /// 参加先のアドレス（IP か名前）を設定する。見つからなければ理由を返す（設定は変えない）。
    /// </summary>
    public string SetLanAddress(string address, out string resolved)
    {
        resolved = (address ?? "").Trim();
        if (!IPAddress.TryParse(resolved, out _))
        {
            try
            {
                var entry = Dns.GetHostEntry(resolved);
                resolved = entry.AddressList.First(a => a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).ToString();
            }
            catch (Exception)
            {
                return $"アドレス「{address}」が見つかりません";
            }
        }
        var transport = NetworkManager.Singleton != null ? NetworkManager.Singleton.NetworkConfig.NetworkTransport as UnityTransport : null;
        if (transport == null) return "通信の設定が見つかりません";
        transport.SetConnectionData(resolved, transport.ConnectionData.Port);
        return null;
    }

    /// <summary>設定済みのアドレスに LAN で参加する。一定時間つながらなければ失敗にする。</summary>
    public bool JoinLan(string roomName = null)
    {
        BeginConnecting("Joining LAN room", string.IsNullOrWhiteSpace(roomName) ? "LAN" : roomName);
        if (!NetworkGameManager.Instance.JoinLocalConnection(roomName))
        {
            FailLanJoin();
            return false;
        }
        StopLanJoinCheck();
        m_LanJoinCheck = StartCoroutine(CheckLanJoin());
        return true;
    }

    IEnumerator CheckLanJoin()
    {
        yield return new WaitForSecondsRealtime(k_LanJoinTimeout);
        m_LanJoinCheck = null;
        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient) yield break;
        if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
        FailLanJoin();
    }

    void FailLanJoin()
    {
        UtilTools.LogError("Failed to join local room");
        // 断られた理由（満員・同じロールがいる）があれば出す
        var reason = NetworkManager.Singleton != null ? NetworkManager.Singleton.DisconnectReason : null;
        Fail(string.IsNullOrEmpty(reason) ? "Room does not exist or could not be joined" : reason);
    }

    void StopLanJoinCheck()
    {
        if (m_LanJoinCheck == null) return;
        StopCoroutine(m_LanJoinCheck);
        m_LanJoinCheck = null;
    }

    // ------------------------------------------------------------------
    // 開始
    // ------------------------------------------------------------------

    /// <summary>今ゲームを開始できるかと、できない理由。PC 1 人と VR 1 人がそろい、自分が部屋の主のときだけ開始できる。</summary>
    public static (bool ready, string reason) EvaluateStart()
    {
        var nm = NetworkManager.Singleton;
        if (nm == null || !nm.IsListening) return (false, "未接続");

        int pc = 0, vr = 0;
        foreach (var p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
        {
            if (!p.IsSpawned) continue;
            if (p.playerRole == PlayerRole.VR) vr++; else pc++;
        }

        if (pc > 1) return (false, "PC のプレイヤーが 2 人います");
        if (vr > 1) return (false, "VR のプレイヤーが 2 人います");
        if (pc == 0) return (false, "待機中");
        if (vr == 0) return (false, "待機中");
        // 部屋を作った人以外は、押せない「開始」ボタンだけを出す（理由は出さない）
        if (!NetworkGameManager.HasGameAuthority) return (false, "");
        return (true, "");
    }

    /// <summary>開始できればゲームのシーンを全員で読み込む。</summary>
    public bool StartGame(string gameScene)
    {
        var (ready, reason) = EvaluateStart();
        if (!ready)
        {
            UtilTools.Log($"LobbyController: cannot start ({reason}).", 1);
            return false;
        }
        if (string.IsNullOrEmpty(gameScene))
        {
            UtilTools.LogError("LobbyController: game scene name is not set.");
            return false;
        }
        NetworkManager.Singleton.SceneManager.LoadScene(gameScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
        return true;
    }

    static string CurrentPlayerName()
    {
        if (LocalPlayerData.Instance != null && !string.IsNullOrEmpty(LocalPlayerData.Instance.playerName))
            return LocalPlayerData.Instance.playerName;
        return NetworkGameManager.LocalPlayerName.Value;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_Instance = null;
}
