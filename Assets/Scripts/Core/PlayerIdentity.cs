using UnityEngine;

/// <summary>
/// プレイヤーを見分ける ID。接続が切れた人だけが入り直せるようにするために使う。
/// この端末で最初に作って保存した ID（ログインの有無やオンライン / LAN に関係なく同じ）。
/// 同じ PC で複数起動するとき（-PlayerArg:N、Multiplayer Play Mode の追加プレイヤー）は、起動ごとに別の ID にする。
/// </summary>
public static class PlayerIdentity
{
    const string k_DeviceKey = "Babel.DeviceId";
    static string s_Id;

    public static string Current
    {
        get
        {
            if (!string.IsNullOrEmpty(s_Id)) return s_Id;
            string key = k_DeviceKey + MultiplayAuthentification.GetPlayerIDArg();
#if UNITY_EDITOR
            if (!Unity.Multiplayer.Playmode.CurrentPlayer.IsMainEditor)
                key += "_" + ((uint)Application.dataPath.GetHashCode()).ToString("x8");
#endif
            s_Id = PlayerPrefs.GetString(key, "");
            if (string.IsNullOrEmpty(s_Id))
            {
                s_Id = System.Guid.NewGuid().ToString("N");
                PlayerPrefs.SetString(key, s_Id);
                PlayerPrefs.Save();
            }
            return s_Id;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => s_Id = null;
}
