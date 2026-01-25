using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class GameStartButton : MonoBehaviour
{
    readonly HashSet<ulong> m_ConnectedPlayers = new();
    [SerializeField] string GemeScene;

    void OnEnable()
    {
        NetworkGameManager.Instance.OnPlayerStateChanged += OnPlayerStateChanged;
        NetworkGameManager.Connected.Subscribe(OnConnected);

        if (NetworkGameManager.Connected.Value)
        {
            InitializeCurrentPlayers();
            UpdateButtonState();
        }
        else
        {
            SetButtonActive(false);
        }
    }

    void OnDisable()
    {
        if (NetworkGameManager.Instance != null)
        {
            NetworkGameManager.Instance.OnPlayerStateChanged -= OnPlayerStateChanged;
        }

        NetworkGameManager.Connected.Unsubscribe(OnConnected);
    }

    void OnConnected(bool connected)
    {
        if (!connected)
        {
            m_ConnectedPlayers.Clear();
            SetButtonActive(false);
            return;
        }

        InitializeCurrentPlayers();
        UpdateButtonState();
    }

    void OnPlayerStateChanged(ulong playerId, bool connected)
    {
        if (connected)
        {
            m_ConnectedPlayers.Add(playerId);
        }
        else
        {
            m_ConnectedPlayers.Remove(playerId);
        }

        UpdateButtonState();
    }

    void InitializeCurrentPlayers()
    {
        m_ConnectedPlayers.Clear();

        if (NetworkManager.Singleton == null)
            return;

        foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
        {
            m_ConnectedPlayers.Add(client.ClientId);
        }
    }

    void UpdateButtonState()
    {
        SetButtonActive(m_ConnectedPlayers.Count >= 2);
    }

    void SetButtonActive(bool active)
    {
        if (gameObject.activeSelf != active)
        {
            gameObject.SetActive(active);
        }
    }

    public void StartGame()
    {
        NetworkManager.Singleton.SceneManager.LoadScene(GemeScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
    }
}
