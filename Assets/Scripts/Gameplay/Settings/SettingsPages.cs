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

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
