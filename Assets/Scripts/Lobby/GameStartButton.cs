using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class GameStartButton : MonoBehaviour
{
    readonly HashSet<ulong> m_ConnectedPlayers = new();
    [SerializeField] string GemeScene;

    [SerializeField, Tooltip("表示/非表示を切り替える見た目。自分自身を非アクティブにすると OnDisable で購読が外れて二度と戻らないため、子や別オブジェクトを指定する。未指定なら Button の interactable を切り替える。")]
    GameObject m_Visual;

    UnityEngine.UI.Selectable m_Selectable;

    void Awake()
    {
        m_Selectable = GetComponent<UnityEngine.UI.Selectable>();
    }

    void OnEnable()
    {
        NetworkGameManager.Instance.OnPlayerStateChanged += OnPlayerStateChanged;
        NetworkGameManager.Instance.OnSessionOwnerPromoted += OnSessionOwnerPromoted;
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
            NetworkGameManager.Instance.OnSessionOwnerPromoted -= OnSessionOwnerPromoted;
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

    void OnSessionOwnerPromoted(ulong sessionOwnerId)
    {
        UpdateButtonState();
    }

    void UpdateButtonState()
    {
        // シーン遷移はセッションオーナー（LocalOnly ではホスト）しか実行できないので、ボタンもオーナーにだけ出す
        SetButtonActive(m_ConnectedPlayers.Count >= 2 && NetworkGameManager.HasGameAuthority);
    }

    void SetButtonActive(bool active)
    {
        if (m_Visual != null && m_Visual != gameObject)
        {
            if (m_Visual.activeSelf != active) m_Visual.SetActive(active);
        }
        else if (m_Selectable != null)
        {
            m_Selectable.interactable = active;
        }
    }

    public void StartGame()
    {
        if (!NetworkGameManager.HasGameAuthority)
        {
            UtilTools.Log("GameStartButton: only the session owner can start the game.", 1);
            return;
        }
        if (string.IsNullOrEmpty(GemeScene))
        {
            UtilTools.LogError("GameStartButton: game scene name is not set.");
            return;
        }
        NetworkManager.Singleton.SceneManager.LoadScene(GemeScene, UnityEngine.SceneManagement.LoadSceneMode.Single);
    }
}
