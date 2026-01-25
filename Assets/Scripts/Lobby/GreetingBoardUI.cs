using TMPro;
using UnityEngine;
using XRMultiplayer;

public class GreetingBoardUI : MonoBehaviour
{
    [SerializeField]
    TMP_Text m_RoomNameText;

    [SerializeField]
    TMP_Text m_RoomCodeText;

    [SerializeField]
    TMP_Text m_RoomCodeLabelText;

    private void OnEnable()
    {
        Debug.Log("GreetingBoardUI OnEnable");
        NetworkGameManager.Connected.Subscribe(ConnectedToGame);
        NetworkGameManager.ConnectedRoomName.Subscribe(UpdateRoomName);

        if (NetworkGameManager.Connected.Value)
        {
            ConnectedToGame(true);
        }
    }

    void Start()
    {
        if (NetworkGameManager.CurrentSessionType == SessionType.LocalOnly)
            m_RoomCodeLabelText.text = "Connected IP";
    }

    private void OnDisable()
    {
        Debug.Log("GreetingBoardUI OnDisable");
        NetworkGameManager.Connected.Unsubscribe(ConnectedToGame);
        NetworkGameManager.ConnectedRoomName.Unsubscribe(UpdateRoomName);
    }

    void ConnectedToGame(bool connected)
    {
        Debug.Log("GreetingBoardUI ConnectedToGame: " + connected);
        if (connected)
        {
            m_RoomNameText.text = NetworkGameManager.ConnectedRoomName.Value;
            m_RoomCodeText.text = NetworkGameManager.ConnectedRoomCode;
        }
    }

    void UpdateRoomName(string roomName)
    {
        m_RoomNameText.text = roomName;
    }
}
