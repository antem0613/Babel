using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerSlot : MonoBehaviour
{
    public TMP_Text playerSlotName;
    public TMP_Text playerRole;

    [Header("Mic Button")]
    public Image voiceChatFillImage;
    [SerializeField] Button m_MicButton;
    [SerializeField] Image m_PlayerVoiceIcon;
    [SerializeField] Image m_SquelchedIcon;
    [SerializeField] Sprite[] micIcons;
    NetworkPlayer m_Player;
    internal ulong playerID = 0;

    public void Setup(NetworkPlayer player)
    {
        Debug.Log("PlayerSlot: Setting up player slot for " + player.playerName);
        m_Player = player;
        m_Player.selfMuted.OnValueChanged += UpdateSelfMutedState;
        m_MicButton.onClick.AddListener(Squelch);
        m_Player.squelched.Subscribe(UpdateSquelchedState);
        m_SquelchedIcon.enabled = false;
        // 自分の名前とロールは参加の直後に書き込まれるので、この時点ではまだ初期値のことがある。変わったら書き直す
        m_Player.onNameUpdated += UpdateName;
        m_Player.onRoleUpdated += UpdateRole;
        UpdateName(m_Player.playerName);
        UpdateRole(m_Player.playerRole);
        if (m_Player.IsLocalPlayer)
        {
            m_MicButton.interactable = false;
        }

        if (m_Player.selfMuted.Value)
        {
            m_PlayerVoiceIcon.sprite = micIcons[1];
        }
    }

    private void Update()
    {
        if (m_Player == null) return;
        voiceChatFillImage.fillAmount = m_Player.playerVoiceAmp;
    }

    void OnDestroy()
    {
        if (m_Player ==null) return;
        m_Player.selfMuted.OnValueChanged -= UpdateSelfMutedState;
        m_Player.onNameUpdated -= UpdateName;
        m_Player.onRoleUpdated -= UpdateRole;
        m_MicButton.onClick.RemoveListener(Squelch);
        m_Player.squelched.Unsubscribe(UpdateSquelchedState);
    }

    void UpdateName(string name) => playerSlotName.text = m_Player.IsLocalPlayer ? $"{name} (You)" : name;

    void UpdateRole(PlayerRole role) => playerRole.text = role.ToString();

    #region Muting
    public void Squelch()
    {
        m_Player.ToggleSquelch();
    }

    void UpdateSelfMutedState(bool old, bool current)
    {
        m_PlayerVoiceIcon.sprite = micIcons[current ? 1 : 0];
    }

    void UpdateSquelchedState(bool squelched)
    {
        m_SquelchedIcon.enabled = squelched;
    }
    #endregion
}
