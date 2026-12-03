using TMPro;
using Unity.Services.Multiplayer;
using UnityEngine;
using UnityEngine.UI;

public class LobbySlot : MonoBehaviour
{
    [SerializeField] TMP_Text m_RoomNameText;
    [SerializeField] Button m_JoinButton;
    [SerializeField] GameObject m_FullImage;
    [SerializeField] TMP_Text m_StatusText;
    [SerializeField] GameObject m_JoinImage;

    LobbyList m_LobbyListUI;
    LobbyEntry m_Entry;

    bool m_NonJoinable = false;

    /// <summary>一覧の 1 行を作る。オンラインの部屋も LAN の部屋も同じ見た目。</summary>
    public void Setup(LobbyEntry entry, LobbyList lobbyListUI)
    {
        m_Entry = entry;
        m_LobbyListUI = lobbyListUI;
        m_RoomNameText.text = entry.Name;
        m_NonJoinable = !entry.Joinable;
        if (m_NonJoinable)
        {
            m_JoinButton.interactable = false;
            if (m_StatusText != null) m_StatusText.text = entry.Note;
            m_FullImage.SetActive(true);
            m_JoinImage.SetActive(false);
        }
        else
        {
            m_JoinButton.onClick.AddListener(JoinRoom);
            m_FullImage.SetActive(false);
            m_JoinImage.SetActive(false);
        }
    }

    int AvailableSlots => m_Entry.IsLan ? m_Entry.Lan.MaxPlayers - m_Entry.Lan.Players : m_Entry.Session?.AvailableSlots ?? 0;

    public void ToggleHover(bool toggle)
    {
        if (m_NonJoinable) return;
        if (toggle)
        {
            if (AvailableSlots <= 0)
            {
                m_JoinImage.SetActive(false);
                m_FullImage.SetActive(true);
                m_JoinButton.interactable = false;
            }
            else
            {
                m_JoinImage.SetActive(true);
                m_FullImage.SetActive(false);
                m_JoinButton.interactable = true;
            }
        }
        else
        {
            m_FullImage.SetActive(false);
            m_JoinImage.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        m_JoinButton.onClick.RemoveListener(JoinRoom);
    }

    void JoinRoom()
    {
        m_LobbyListUI.JoinEntry(m_Entry);
    }
}
