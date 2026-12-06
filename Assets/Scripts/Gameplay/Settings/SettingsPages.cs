using UnityEngine;

namespace Babel.Gameplay
{
    /// <summary>PC と VR の両方の設定画面に出す「共通」と「ボイスチャット」のタブ。</summary>
    public static class SettingsPages
    {
        public static string Percent(float v) => $"{Mathf.RoundToInt(v * 100f)}%";

        static readonly string[] k_MicModes = { "常に話す", "押している間だけ話す" };

        public static void BuildCommon(SettingsPanel panel)
        {
            var page = panel.AddPage("共通");
            page.Slider("全体の音量", 0f, 1f, () => GameSettings.MasterVolume.Value, v => GameSettings.MasterVolume.Value = v, Percent);
            page.Slider("効果音", 0f, 1f, () => GameSettings.EffectsVolume.Value, v => GameSettings.EffectsVolume.Value = v, Percent);
            page.Slider("BGM", 0f, 1f, () => GameSettings.MusicVolume.Value, v => GameSettings.MusicVolume.Value = v, Percent);
            page.Space();
            page.ActionButton("この区間をやり直す", "やり直す", () => GameManager.Instance.GiveUp(), confirm: true,
                interactable: () => InGame(GameState.Playing));
            page.ActionButton("待機画面へ戻る", "戻る", () => GameManager.Instance.RequestReturnToWaitingRoom(), confirm: true,
                interactable: () => NetworkGameManager.Instance != null && InGame(GameState.Playing, GameState.GameOver, GameState.Cleared, GameState.Ended));
            page.ActionButton("ルームを出る", "ルームを出る", () => LobbyController.Instance.Leave(), confirm: true,
                interactable: () => NetworkGameManager.Instance != null && Unity.Netcode.NetworkManager.Singleton != null && Unity.Netcode.NetworkManager.Singleton.IsConnectedClient);
            page.ActionButton("ゲームを終了", "終了する", Quit, confirm: true);

            page.Reset = () =>
            {
                GameSettings.MasterVolume.Reset();
                GameSettings.EffectsVolume.Reset();
                GameSettings.MusicVolume.Reset();
            };
        }

        /// <summary>ゲーム中で、状態が <paramref name="states"/> のどれかか。</summary>
        static bool InGame(params GameState[] states)
        {
            var gm = GameManager.Instance;
            return gm != null && gm.IsSpawned && System.Array.IndexOf(states, gm.State) >= 0;
        }

        /// <summary>
        /// 「遊び方」のタブ。ゲームの目的と、そのロールの操作をまとめて出す。
        /// <paramref name="controls"/> は操作の説明（PC はキーの割り当てを反映するので毎回作る）。
        /// </summary>
        public static void BuildHowTo(SettingsPanel panel, System.Func<string> controls)
        {
            var page = panel.AddPage("遊び方");
            page.Paragraph(() => k_Goal, 2.4f);
            page.Paragraph(controls, 6.9f);
        }

        const string k_Goal =
            "<b>目的</b>　PC が塔を登ってゴールを目指します。VR は腰のアイテムで道を置いて PC の足場を作ります。\n" +
            "チェックポイントに着くとアイテムが補充されます。詰んだら「共通」の「この区間をやり直す」で、今の区間を最初からやり直せます。";

        /// <param name="keyHint">「話す」キーの案内に付け足す文（PC は「キー割り当てで変えられます」）。</param>
        public static void BuildVoice(SettingsPanel panel, string keyHint = "")
        {
            var page = panel.AddPage("ボイスチャット");
            var vc = Object.FindFirstObjectByType<VCManager>();

            page.Toggle("マイクをミュート",
                () => vc != null && vc.selfMuted.Value,
                _ => { if (vc != null) vc.ToggleSelfMute(); },
                () => vc != null && vc.IsConnectedToRoom);
            page.Choice("話し方", () => k_MicModes,
                () => GameSettings.PushToTalk.Value ? 1 : 0,
                i => GameSettings.PushToTalk.Value = i == 1);
            page.Info(() => GameSettings.PushToTalk.Value
                ? $"話すキー: {PushToTalkInput.Label}{keyHint}"
                : "マイクの声を常に送ります");
            page.Slider("自分の声の大きさ", 0f, 1f, () => GameSettings.VoiceInputVolume.Value, v => GameSettings.VoiceInputVolume.Value = v, Percent);
            page.Slider("相手の声の大きさ", 0f, 1f, () => GameSettings.VoiceOutputVolume.Value, v => GameSettings.VoiceOutputVolume.Value = v, Percent);
            page.Info(() => "状態: " + (vc == null ? "使えません"
                : !vc.IsConnectedToRoom ? vc.connectionStatus.Value
                : vc.IsTransmitting ? "接続中（話しています）" : "接続中（マイク停止中）"));
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
                page.ActionButton("マイクの使用", "許可する", () => UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone),
                    interactable: () => !UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone));
#endif

            page.Reset = () =>
            {
                GameSettings.PushToTalk.Reset();
                GameSettings.VoiceInputVolume.Reset();
                GameSettings.VoiceOutputVolume.Reset();
            };
        }

        static void Quit() => LobbyController.Instance.QuitGame();
    }
}
