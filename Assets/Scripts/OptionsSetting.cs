using UnityEngine;
using UnityEditor;
using UnityEngine.Audio;
using TMPro;
using System;
using Unity.Netcode;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.Android;

[DefaultExecutionOrder(100)]
public class OptionsSetting : MonoBehaviour
{
    [SerializeField] InputActionReference toggleMenuAction;
    [SerializeField] AudioMixer mixer;

    [Header("Voice Chat")]
    [SerializeField] Button micPermsButton;
    [SerializeField] Slider m_InputVolumeSlider;
    [SerializeField] Slider m_OutputVolumeSlider;
    [SerializeField] Image m_LocalPlayerAudioVolume;
    [SerializeField] Image mutedIcon;
    [SerializeField] Image micOnIcon;
    [SerializeField] TMP_Text m_VoiceChatStatus;

    [Header("Player Options")]
    [SerializeField] Vector2 minMaxTurnAmount = new Vector2(15.0f, 180.0f);
    [SerializeField] float snapTurnUpdateAmount = 15.0f;

    VCManager m_VoiceChatManager;
    SnapTurnProvider turnProvider;
    UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.TunnelingVignetteController tunnelingVignetteController;

    PermissionCallbacks permCallbacks;

    private void Awake()
    {
        m_VoiceChatManager = FindFirstObjectByType<VCManager>();
        turnProvider = FindFirstObjectByType<SnapTurnProvider>();
        tunnelingVignetteController = FindFirstObjectByType<UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.TunnelingVignetteController>();

        NetworkGameManager.Connected.Subscribe(ConnectOnline);

        m_VoiceChatManager.selfMuted.Subscribe(MutedChanged);
        m_VoiceChatManager.connectionStatus.Subscribe(UpdateVoiceChatStatus);
        m_InputVolumeSlider.onValueChanged.AddListener(SetInputVolume);
        m_OutputVolumeSlider.onValueChanged.AddListener(SetOutputVolume);

        ConnectOnline(false);

        permCallbacks = new PermissionCallbacks();
        permCallbacks.PermissionDenied += PermissionCallbacks_PermissionDenied;
        permCallbacks.PermissionGranted += PermissionCallbacks_PermissionGranted;
    }

    internal void PermissionCallbacks_PermissionGranted(string permissionName)
    {
        UtilTools.Log($"{permissionName} PermissionCallbacks_PermissionGranted");
        micPermsButton.gameObject.SetActive(false);
    }

    internal void PermissionCallbacks_PermissionDenied(string permissionName)
    {
        UtilTools.Log($"{permissionName} PermissionCallbacks_PermissionDenied");
    }

    void OnEnable()
    {
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            micPermsButton.gameObject.SetActive(true);
        }
        else
        {
            micPermsButton.gameObject.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        NetworkGameManager.Connected.Unsubscribe(ConnectOnline);
        m_VoiceChatManager.selfMuted.Unsubscribe(MutedChanged);

        m_VoiceChatManager.connectionStatus.Unsubscribe(UpdateVoiceChatStatus);
        m_InputVolumeSlider.onValueChanged.RemoveListener(SetInputVolume);
        m_OutputVolumeSlider.onValueChanged.RemoveListener(SetOutputVolume);
    }

    void ConnectOnline(bool connected)
    {
        if (connected)
        {
            mutedIcon.enabled = false;
            micOnIcon.enabled = true;
            m_LocalPlayerAudioVolume.enabled = true;
        }
    }

    public void LogOut()
    {
        NetworkGameManager.Instance.Disconnect();
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
    }

    void UpdateVoiceChatStatus(string statusMessage)
    {
        m_VoiceChatStatus.text = $"<b>Voice Chat:</b> {statusMessage}";
    }
    public void SetVolumeLevel(float sliderValue)
    {
        mixer.SetFloat("MainVolume", Mathf.Log10(sliderValue) * 20);
    }
    public void SetInputVolume(float volume)
    {
        float perc = Mathf.Lerp(-10, 10, volume);
        m_VoiceChatManager.SetInputVolume(perc);
    }

    public void SetOutputVolume(float volume)
    {
        float perc = Mathf.Lerp(-10, 10, volume);
        m_VoiceChatManager.SetOutputVolume(perc);
    }

    public void ToggleMute()
    {
        m_VoiceChatManager.ToggleSelfMute();
    }

    void MutedChanged(bool muted)
    {
        mutedIcon.enabled = muted;
        micOnIcon.enabled = !muted;
        m_LocalPlayerAudioVolume.enabled = !muted;
        if (VRPlayerNotification.Instance != null) VRPlayerNotification.Instance.ShowText($"<b>Microphone: {(muted ? "OFF" : "ON")}</b>");
    }

    // Player Options
    public void UpdateSnapTurn(int dir)
    {
        float newTurnAmount = Mathf.Clamp(turnProvider.turnAmount + (snapTurnUpdateAmount * dir), minMaxTurnAmount.x, minMaxTurnAmount.y);
        turnProvider.turnAmount = newTurnAmount;
    }

    public void ToggleTunnelingVignette(bool toggle)
    {
        tunnelingVignetteController.gameObject.SetActive(toggle);
    }

    public void ToggleActive()
    {
        gameObject.SetActive(!gameObject.activeSelf);
    }
}
