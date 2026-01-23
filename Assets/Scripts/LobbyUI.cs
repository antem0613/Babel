using TMPro;
using UnityEngine;

public class LobbyUI : MonoBehaviour
{
    [SerializeField]
    TMP_Text lobbyCodeText;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        lobbyCodeText.text = NetworkGameManager.ConnectedRoomCode;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
