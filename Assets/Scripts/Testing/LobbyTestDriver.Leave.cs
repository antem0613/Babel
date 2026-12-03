using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>
    /// ログアウト（VR メニューの「ログアウト」= <see cref="OptionsSetting.LogOut"/>）の確認。
    /// 抜ける側（leave:）と残る側（stay:）を 2 つの起動で組にして動かす。
    /// </summary>
    public partial class LobbyTestDriver
    {
        readonly List<string> m_Exceptions = new();
        string m_RoomName;

        void OnLog(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Exception) m_Exceptions.Add(message);
        }

        void CheckNoExceptions(string when)
        {
            Check(m_Exceptions.Count == 0, $"{when}に例外が出ていない" + (m_Exceptions.Count > 0 ? $"（{m_Exceptions.Count} 件: {m_Exceptions[0]}）" : ""));
            m_Exceptions.Clear();
        }

        static int PlayerCount() => FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None).Count(p => p.IsSpawned);

        static bool Playing() =>
            InScene("GameScene") && Babel.Gameplay.GameManager.Instance != null &&
            Babel.Gameplay.GameManager.Instance.State == Babel.Gameplay.GameState.Playing;

        // ------------------------------------------------------------------
        // 接続
        // ------------------------------------------------------------------

        IEnumerator Connect(string how)
        {
            var lobby = LobbyController.Instance;
            if (how == "host")
            {
                m_RoomName = k_RoomPrefix + Random.Range(1000, 9999);
                lobby.CreateRoom(m_RoomName, "");
            }
            else if (how == "lanhost")
            {
                lobby.UseLan();
                lobby.HostLan();
            }
            else if (how.StartsWith("lanjoin"))
            {
                var address = how.Contains(":") ? how.Substring(how.IndexOf(':') + 1) : "127.0.0.1";
                lobby.UseLan();
                float t = 0;
                while (!NetworkGameManager.Connected.Value && t < 90f)
                {
                    if (!NetworkManager.Singleton.IsListening)
                    {
                        lobby.SetLanAddress(address, out _);
                        lobby.JoinLan();
                    }
                    yield return new WaitForSecondsRealtime(3f);
                    t += 3f;
                }
            }
            else // join
            {
                yield return FindAndJoin(null, 120f);
            }
            yield return WaitUntil(() => NetworkGameManager.Connected.Value, 60f);
            Check(NetworkGameManager.Connected.Value, $"接続できた（{how}）");
            if (NetworkGameManager.Connected.Value && string.IsNullOrEmpty(m_RoomName))
                m_RoomName = NetworkGameManager.ConnectedRoomName.Value;
        }

        /// <summary>一覧から部屋を探して入る。name が null ならテスト用の部屋ならどれでも。</summary>
        IEnumerator FindAndJoin(string name, float timeout)
        {
            ISessionInfo target = null;
            float t = 0;
            while (target == null && t < timeout)
            {
                var query = MultiplayerService.Instance.QuerySessionsAsync(GameSession.GetQuickJoinFilterOptions());
                while (!query.IsCompleted) yield return null;
                if (!query.IsFaulted)
                    target = query.Result.Sessions.FirstOrDefault(s =>
                        (name == null ? s.Name.StartsWith(k_RoomPrefix) : s.Name == name) && GameSession.CanJoinLobby(s));
                if (target == null) { yield return new WaitForSecondsRealtime(3f); t += 3f; }
            }
            if (target == null) yield break;
            m_RoomName = target.Name;
            LobbyController.Instance.JoinSession(target);
        }

        /// <summary>二人そろったら、開始できる側（部屋の主）が開始する。ゲームが始まるまで待つ。</summary>
        IEnumerator StartWhenReady(float timeout)
        {
            float t = 0;
            while (!Playing() && t < timeout)
            {
                if (InScene(LobbyScene) && LobbyController.EvaluateStart().ready)
                    LobbyController.Instance.StartGame("GameScene");
                yield return new WaitForSecondsRealtime(1f);
                t += 1f;
            }
        }

        static void LogOut()
        {
            // VR メニューの「ログアウト」と同じ処理
            var options = FindObjectsByType<OptionsSetting>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (options != null) options.LogOut();
            else LobbyController.Instance.Leave();
        }

        // ------------------------------------------------------------------
        // 抜ける側
        // ------------------------------------------------------------------

        /// <param name="gameOnly">待機画面でのログアウトを飛ばし、ゲーム中だけ確かめる（LAN のホストが抜ける場合用）</param>
        IEnumerator Leaver(string how, bool gameOnly = false)
        {
            Application.logMessageReceived += OnLog;
            bool lan = how.StartsWith("lan");

            yield return Connect(how);
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return WaitUntil(() => PlayerCount() >= 2, 180f);
            Check(PlayerCount() >= 2, "相手が入った");
            yield return new WaitForSecondsRealtime(3f);
            if (gameOnly) goto InGame;

            // --- 待機画面でログアウト ---
            Debug.Log("[LobbyTest] ---- 待機画面でログアウト ----");
            LogOut();
            yield return CheckBackToList("待機画面でのログアウト");

            // --- 入り直す ---
            yield return new WaitForSecondsRealtime(3f);
            if (lan)
            {
                if (how == "lanhost") { Debug.Log("[LobbyTest] NOTE LAN のホストが抜けると部屋がなくなるので、入り直しとゲーム中の確認は省く"); yield break; }
                yield return Connect(how);
            }
            else
            {
                yield return FindAndJoin(m_RoomName, 45f);
                yield return WaitUntil(() => NetworkGameManager.Connected.Value, 60f);
                Check(NetworkGameManager.Connected.Value, $"同じ部屋に入り直せた（{m_RoomName}）");
            }
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return WaitUntil(() => PlayerCount() >= 2, 30f);
            Check(PlayerCount() >= 2, "入り直して二人そろった");

            // --- ゲーム中にログアウト ---
            InGame:
            yield return StartWhenReady(60f);
            Check(Playing(), "ゲームが始まった");
            if (!Playing()) yield break;
            yield return new WaitForSecondsRealtime(4f);
            m_Exceptions.Clear();
            Debug.Log("[LobbyTest] ---- ゲーム中にログアウト ----");
            LogOut();
            yield return CheckBackToList("ゲーム中のログアウト");
        }

        IEnumerator CheckBackToList(string what)
        {
            yield return WaitUntil(() => !NetworkGameManager.Connected.Value, 15f);
            Check(!NetworkGameManager.Connected.Value, $"{what}: 切断された");
            yield return WaitUntil(() => InScene(LobbyScene), 15f);
            Check(InScene(LobbyScene), $"{what}: StartMenu にいる");
            yield return new WaitForSecondsRealtime(2f);
            var lobby = LobbyController.Instance;
            Check(lobby.Phase == LobbyPhase.Browsing, $"{what}: ロビーは一覧の状態（{lobby.Phase}）");
            Check(FindObjectsByType<NetworkManager>(FindObjectsSortMode.None).Length == 1, $"{what}: Network Manager は 1 つ");
            Check(NetworkManager.Singleton != null && !NetworkManager.Singleton.IsListening, $"{what}: 通信は止まっている");
            var list = ActiveLobbyList();
            if (list != null)
            {
                bool panelShown = FindObjectsByType<GreetingBoardUI>(FindObjectsSortMode.None).Any(g => g.isActiveAndEnabled);
                Check(!panelShown, $"{what}: 待機画面ではなく一覧が出ている");
            }
            Check(PlayerCount() == 0, $"{what}: プレイヤーが残っていない（{PlayerCount()}）");
            CheckNoExceptions(what);
        }

        // ------------------------------------------------------------------
        // 残る側
        // ------------------------------------------------------------------

        IEnumerator Stayer(string how, bool gameOnly = false)
        {
            Application.logMessageReceived += OnLog;

            yield return Connect(how);
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return WaitUntil(() => PlayerCount() >= 2, 180f);
            Check(PlayerCount() >= 2, "相手が入った");

            if (gameOnly) goto InGame;

            // --- 相手が待機画面でログアウト ---
            yield return WaitUntil(() => PlayerCount() < 2 || !NetworkGameManager.Connected.Value, 60f);
            yield return new WaitForSecondsRealtime(3f);
            if (!CheckAfterPartnerLeft("待機画面で相手がログアウト")) yield break;

            // --- 相手が入り直してゲーム、ゲーム中にログアウト ---
            yield return WaitUntil(() => PlayerCount() >= 2, 90f);
            Check(PlayerCount() >= 2, "相手が入り直した");
            InGame:
            yield return StartWhenReady(60f);
            Check(Playing(), "ゲームが始まった");
            if (!Playing()) yield break;
            m_Exceptions.Clear();

            yield return WaitUntil(() => PlayerCount() < 2 || !NetworkGameManager.Connected.Value, 60f);
            Debug.Log("[LobbyTest] ---- 相手がゲーム中にログアウトした ----");
            // GameManager が相手の離脱を知らせ、数秒後に待機画面へ戻す
            yield return WaitUntil(() => InScene(LobbyScene), 20f);
            yield return new WaitForSecondsRealtime(3f);
            Check(InScene(LobbyScene), "ゲーム中に相手が抜けたら StartMenu に戻った");
            if (!CheckAfterPartnerLeft("ゲーム中に相手がログアウト")) yield break;

            yield return new WaitForSecondsRealtime(3f);
            LobbyController.Instance.Leave();
            yield return new WaitForSecondsRealtime(2f);
        }

        /// <summary>相手が抜けたあとの状態。部屋に残れたら true。</summary>
        bool CheckAfterPartnerLeft(string what)
        {
            var lobby = LobbyController.Instance;
            if (!NetworkGameManager.Connected.Value)
            {
                // LAN でホストが抜けた場合など、部屋ごとなくなった
                Debug.Log($"[LobbyTest] NOTE {what}: 部屋がなくなり切断された");
                Check(lobby.Phase == LobbyPhase.Failed && lobby.FailureText.Contains("ホストが部屋を閉じた"),
                    $"{what}: 理由が出ている（{lobby.Phase}: {lobby.FailureText}）");
                var failedList = ActiveLobbyList();
                if (failedList != null)
                {
                    var failed = failedList.GetComponentsInChildren<TMPro.TMP_Text>().FirstOrDefault(t => t.text.Contains("ホストが部屋を閉じた"));
                    Check(failed != null, $"{what}: 画面に理由が表示されている");
                }
                lobby.DismissFailure();
                Check(lobby.Phase == LobbyPhase.Browsing, $"{what}: OK で一覧に戻る（{lobby.Phase}）");
                CheckNoExceptions(what);
                return false;
            }
            Check(PlayerCount() == 1, $"{what}: 残ったのは自分だけ（{PlayerCount()}）");
            Check(lobby.Phase == LobbyPhase.Connected, $"{what}: ロビーは待機の状態（{lobby.Phase}）");
            var (ready, reason) = LobbyController.EvaluateStart();
            Check(!ready && reason.Contains("待っています"), $"{what}: 開始ボタンは相手待ち（{reason}）");
            Check(NetworkGameManager.HasGameAuthority, $"{what}: 残った自分が部屋の主になっている");
            var list = ActiveLobbyList();
            if (list != null)
            {
                int slots = FindObjectsByType<PlayerSlot>(FindObjectsSortMode.None).Count(s => s.isActiveAndEnabled);
                Check(slots == 1, $"{what}: 参加者一覧は 1 人（{slots}）");
            }
            CheckNoExceptions(what);
            return true;
        }
    }
}
