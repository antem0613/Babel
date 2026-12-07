using System.Collections;
using System.Linq;
using Babel.Gameplay;
using UnityEngine;

namespace Babel.Testing
{
    /// <summary>
    /// ゲーム中のクラッシュ（電源断と同じく、終了の処理を通らずにプロセスが消える）からの戻りの確認。
    /// 3 つの起動で組にして動かす:
    /// <list type="bullet">
    /// <item><c>waitrejoin:host|lanhost</c>: 残る側。相手が落ちたら止めて待ち、戻ったら続きから再開するか</item>
    /// <item><c>crash:join|lanjoin:IP</c>: 落ちる側。ゲーム中に自分のプロセスを強制終了する</item>
    /// <item><c>rejoin</c>: 落ちたあとに起動し直した側。「戻りますか？」が出て、戻るとゲームの続きに入れるか</item>
    /// </list>
    /// </summary>
    public partial class LobbyTestDriver
    {
        /// <summary>
        /// 落ちる側。ゲームが始まってしばらくしたら、終了の処理を通らずに消える。
        /// <paramref name="closeWindow"/> なら、ウィンドウを閉じたときと同じ普通の終了（Application.Quit）で終える。
        /// </summary>
        IEnumerator Crasher(string how, bool closeWindow = false)
        {
            yield return Connect(how);
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return WaitUntil(() => PlayerCount() >= 2, 180f);
            Check(PlayerCount() >= 2, "相手が入った");
            yield return StartWhenReady(300f);
            Check(Playing(), "ゲームが始まった");
            if (!Playing()) yield break;
            // 部屋の記録が「ゲーム中」として書き直されるまで待つ
            yield return new WaitForSecondsRealtime(20f);
            var saved = PlayerPrefs.GetString("Babel.LastRoom" + MultiplayAuthentification.GetPlayerIDArg(), "");
            Check(saved.Contains("\"valid\":true") && saved.Contains("\"inGame\":true"), $"部屋の記録が端末に残っている（{saved}）");
            Debug.Log($"[LobbyTest] DONE pass={m_Pass} fail={m_Fail} (crashing now)");
            if (closeWindow)
            {
                Debug.Log("[LobbyTest] ---- ウィンドウを閉じます（クラッシュします） ----");
                Application.Quit();
                yield break;
            }
            Debug.Log("[LobbyTest] ---- クラッシュします ----");
            // 終了の処理（OnApplicationQuit・wantsToQuit・部屋から抜ける処理）を通らずに消える
            System.Diagnostics.Process.GetCurrentProcess().Kill();
        }

        /// <summary>落ちたあとに起動し直した側。</summary>
        IEnumerator Rejoiner()
        {
            Application.logMessageReceived += OnLog;
            var lobby = LobbyController.Instance;
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.RejoinPrompt, 60f);
            Check(lobby.Phase == LobbyPhase.RejoinPrompt, $"起動すると「戻りますか？」が出る（{lobby.Phase}）");
            if (lobby.Phase != LobbyPhase.RejoinPrompt) yield break;
            Check(lobby.RejoinPromptText.Contains("途中で終わっています"), $"文: {lobby.RejoinPromptText}");
            var list = ActiveLobbyList();
            if (list != null)
            {
                var shown = list.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text == lobby.RejoinPromptText);
                Check(shown, "画面に「戻りますか？」が表示されている");
            }

            float started = Time.unscaledTime;
            lobby.AcceptRejoin();
            yield return WaitUntil(() => NetworkGameManager.Connected.Value || lobby.Phase == LobbyPhase.Failed, 120f);
            Check(NetworkGameManager.Connected.Value, $"「戻る」で同じ部屋に入り直せた（{Time.unscaledTime - started:0} 秒 / {lobby.Phase} {lobby.FailureText}）");
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return WaitUntil(() => InScene("GameScene") && GameManager.Instance != null && GameManager.Instance.IsSpawned, 60f);
            Check(InScene("GameScene"), "ゲームの画面に戻った");
            var game = GameManager.Instance;
            if (game == null) yield break;
            yield return WaitUntil(() => !game.IsPartnerAway, 30f);
            Check(!game.IsPartnerAway && game.State == GameState.Playing, $"ゲームの続きが再開した（{game.State} / 待ち {game.IsPartnerAway}）");
            Check(PlayerCount() == 2, $"二人そろっている（{PlayerCount()}）");
            yield return new WaitForSecondsRealtime(5f);
            CheckNoExceptions("入り直し");
            LobbyController.Instance.Leave();
            yield return new WaitForSecondsRealtime(3f);
        }

        /// <summary>残る側。相手が落ちたら止めて待ち、戻ったら続きから再開するか。</summary>
        IEnumerator WaitRejoin(string how)
        {
            Application.logMessageReceived += OnLog;
            yield return Connect(how);
            if (!NetworkGameManager.Connected.Value) yield break;
            yield return WaitUntil(() => PlayerCount() >= 2, 180f);
            Check(PlayerCount() >= 2, "相手が入った");
            yield return StartWhenReady(300f);
            Check(Playing(), "ゲームが始まった");
            if (!Playing()) yield break;
            var game = GameManager.Instance;
            string partnerKey = FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None).Where(p => p.IsSpawned && !p.IsOwner).Select(p => p.playerKey).FirstOrDefault();

            yield return WaitUntil(() => game.IsPartnerAway, 120f);
            float awayAt = Time.unscaledTime;
            Check(game.IsPartnerAway, "相手が落ちると、止めて待つ");
            Check(InScene("GameScene") && game.State == GameState.Playing, $"待機画面へは戻らない（{game.State}）");
            Check(!string.IsNullOrEmpty(game.AwayKey) && game.AwayKey == partnerKey, $"落ちた人を覚えている（{game.AwayKey} / {partnerKey}）");
            double elapsed = game.ElapsedSeconds;

            yield return WaitUntil(() => !game.IsPartnerAway, 300f);
            Check(!game.IsPartnerAway, $"落ちた人が戻ると再開する（{Time.unscaledTime - awayAt:0} 秒待った）");
            Check(game.ElapsedSeconds - elapsed < 3.0, $"待っていた時間はタイムに入らない（{elapsed:0.0}→{game.ElapsedSeconds:0.0} 秒）");
            Check(PlayerCount() == 2 && game.State == GameState.Playing, $"二人でゲームを続けている（{PlayerCount()} / {game.State}）");
            CheckNoExceptions("相手の入り直し");
            yield return WaitUntil(() => PlayerCount() < 2, 30f);
            yield return new WaitForSecondsRealtime(3f);
            LobbyController.Instance.Leave();
            yield return new WaitForSecondsRealtime(2f);
        }
    }
}
