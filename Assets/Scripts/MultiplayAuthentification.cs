using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Cysharp.Threading.Tasks;

#if HAS_MPPM
using UnityEngine.XR.Interaction.Toolkit.UI;
#endif

#if UNITY_EDITOR

#if HAS_MPPM
using Unity.Multiplayer.Playmode;
#endif

#if HAS_PARRELSYNC
using ParrelSync;
#endif

#endif

public class MultiplayAuthentification : MonoBehaviour
{
    const string k_DebugPrepend = "<color=#938FFF>[Authentication Manager]</color> ";

    /// <summary>
    /// The argument ID to search for in the command line args.
    /// </summary>
    const string k_playerArgID = "PlayerArg";

    /// <summary>
    /// Determines if the AuthenticationManager should use command line args to determine the player ID when launching a build.
    /// </summary>
    [SerializeField] bool m_UseCommandLineArgs = true;

//#if HAS_MPPM
        /// <summary>
        /// The XRUIInputModule that is used to control the XRUI -- Cache this value and it with the MPPM virtual players.
        /// </summary>
        public XRUIInputModule inputModule
        {
            get
            {
                if (m_InputModule == null)
                {
                    m_InputModule = FindAnyObjectByType<XRUIInputModule>();
                }
                return m_InputModule;
            }
        }

        XRUIInputModule m_InputModule;
//#endif

    /// <summary>
    /// Simple Authentication function. This uses bare bones authentication and anonymous sign in.
    /// </summary>
    /// <returns></returns>
    public virtual async UniTask<bool> Authenticate()
    {
        try
        {
            // Check if UGS has not been initialized yet, and initialize.
            if (UnityServices.State == ServicesInitializationState.Uninitialized)
            {
                var options = new InitializationOptions();
                string playerId = "Player";
                // Check for command line args in builds
                if (!Application.isEditor && m_UseCommandLineArgs)
                {
                    playerId += GetPlayerIDArg();
                }
#if UNITY_EDITOR
                // Multiplayer Play Mode の追加プレイヤー（クローン）は別のアカウントにする。
                // 同じプロフィールだと同じプレイヤーとして扱われ、2 人で同じ部屋に入れない
                if (!Unity.Multiplayer.Playmode.CurrentPlayer.IsMainEditor)
                    playerId += "_" + ((uint)Application.dataPath.GetHashCode()).ToString("x8");
#endif

                options.SetProfile(playerId);
                UtilTools.Log($"{k_DebugPrepend}Signing in with profile {playerId}");

                // Initialize UGS using any options defined
                await UnityServices.InitializeAsync(options);
            }

            // If not already signed on then do so.
            if (!AuthenticationService.Instance.IsAuthorized)
            {
                // Signing in anonymously for simplicity sake.
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
            }

            // Cache PlayerId.
            NetworkGameManager.AuthenicationId = AuthenticationService.Instance.PlayerId;
            return UnityServices.State == ServicesInitializationState.Initialized;
        }
        catch (System.Exception e)
        {
            UtilTools.Log($"{k_DebugPrepend}Error during authentication: {e}");
            return false;
        }
    }

    public static bool IsAuthenticated()
    {
        try
        {
            return AuthenticationService.Instance.IsSignedIn;
        }
        catch (System.Exception e)
        {
            UtilTools.Log($"{k_DebugPrepend}Checking for AuthenticationService.Instance before initialized.{e}");
            return false;
        }
    }

    /// <summary>起動引数 -PlayerArg:N の N（同じ PC で複数起動するときに、認証や保存先を分けるのに使う）。無ければ空。</summary>
    public static string GetPlayerIDArg()
    {
        string playerID = "";
        string[] args = System.Environment.GetCommandLineArgs();
        foreach (string arg in args)
        {
            arg.ToLower();
            if (arg.ToLower().Contains(k_playerArgID.ToLower()))
            {
                var splitArgs = arg.Split(':');
                if (splitArgs.Length > 1)
                {
                    playerID += splitArgs[1];
                }
            }
        }
        return playerID;
    }
}
