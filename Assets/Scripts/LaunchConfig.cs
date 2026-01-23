using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;

public class LaunchConfig : MonoBehaviour
{
    [SerializeField] string nextScenePC, nextSceneVR;
    [SerializeField] TMP_InputField playerNameInput;

    private void Start()
    {
        playerNameInput.text = "Player";

        /*
        if(XRGeneralSettings.Instance.Manager.activeLoader != null)
        {
            Debug.Log("XR Loader already active, starting VR mode directly.");
            PlayerConstData.Instance.SetRole(PlayerRole.VR);
            SceneManager.LoadScene(nextSceneVR);
        }
        */
    }

    public void SetPC()
    {
        PlayerConstData.Instance.SetRole(PlayerRole.PC);
        PlayerConstData.Instance.SetPlayerName(playerNameInput.text);
        SceneManager.LoadScene(nextScenePC);
    }

    public void SetVR()
    {
        StartCoroutine(StartVR());
    }

    IEnumerator StartVR()
    {
        Debug.Log("Starting VR...");

        var settings = XRGeneralSettings.Instance;

        if (settings == null || settings.Manager == null)
        {
            Debug.LogError("XR General Settings or Manager is null.");
            yield break;
        }

        var xrManager = settings.Manager;

        yield return xrManager.InitializeLoader();

        if (xrManager.activeLoader == null)
        {
            Debug.LogError("Initializing XR Loader failed. Check XR configuration.");
        }
        else
        {
            xrManager.StartSubsystems();
            Debug.Log("XR Loader initialized and subsystems started.");
            PlayerConstData.Instance.SetRole(PlayerRole.VR);
            PlayerConstData.Instance.SetPlayerName(playerNameInput.text);
            SceneManager.LoadScene(nextSceneVR);
        }
    }
}
