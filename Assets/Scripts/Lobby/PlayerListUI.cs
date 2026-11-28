using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class PlayerListUI : MonoBehaviour
{
    [SerializeField] Transform m_ConnectedPlayersViewportContentTransform;
    [SerializeField] GameObject m_PlayerSlotPrefab;

    [SerializeField] bool m_AutoInitializeCallbacks = true;

    readonly Dictionary<PlayerSlot, NetworkPlayer> m_PlayerDictionary = new();

    bool m_CallbacksInitialized = false;

    private void Awake()
    {
        if (!m_CallbacksInitialized && m_AutoInitializeCallbacks)
            InitializeCallbacks();
    }

    private void Start()
    {
        if (!m_CallbacksInitialized && m_AutoInitializeCallbacks) InitializeCallbacks();
    }

    private void Update()
    {
        if (NetworkGameManager.Connected.Value)
        {
            foreach (var kvp in m_PlayerDictionary)
            {
                kvp.Key.voiceChatFillImage.fillAmount = kvp.Value.playerVoiceAmp;
            }
        }
    }

    public void OnDestroy()
    {
        if (NetworkGameManager.Instance != null)
            NetworkGameManager.Instance.OnPlayerStateChanged -= ConnectedPlayerStateChange;
        NetworkGameManager.Connected.Unsubscribe(OnConnected);
    }

    /// <summary>
    /// Use this function to initialize the callbacks on objects that start out disabled or inactive.
    /// </summary>
    public void InitializeCallbacks()
    {
        if (m_CallbacksInitialized) return;
        // シーンの読み込み順で NetworkGameManager より先に呼ばれたら、Start でやり直す
        if (NetworkGameManager.Instance == null) return;
        m_CallbacksInitialized = true;

        //Remove Prefab placeholders
        foreach (Transform t in m_ConnectedPlayersViewportContentTransform)
        {
            Destroy(t.gameObject);
        }

        Debug.Log("PlayerListUI: Initializing Callbacks");
        NetworkGameManager.Instance.OnPlayerStateChanged += ConnectedPlayerStateChange;
        NetworkGameManager.Connected.Subscribe(OnConnected);

        // ゲームから待機画面へ戻ってきたときは参加イベントが来ないので、今いるプレイヤーから作る
        if (NetworkGameManager.Connected.Value)
        {
            foreach (var p in FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
                if (p.IsSpawned) ConnectedPlayerStateChange(p.OwnerClientId, true);
        }
    }

    void OnConnected(bool connected)
    {
        if (!connected)
        {
            foreach (Transform t in m_ConnectedPlayersViewportContentTransform)
            {
                Destroy(t.gameObject);
            }

            m_PlayerDictionary.Clear();
        }
    }

    void ConnectedPlayerStateChange(ulong playerId, bool connected)
    {
        if (connected)
        {
            SetupPlayerSlotUI(playerId);
        }
        else
        {
            RemovePlayerSlotUI(playerId);
        }
    }

    void RemovePlayerSlotUI(ulong playerId)
    {
        PlayerSlot slotToRemove = null;
        foreach (PlayerSlot slot in m_PlayerDictionary.Keys)
        {
            if (slot.playerID == playerId)
            {
                slotToRemove = slot;
                break;
            }
        }

        if (slotToRemove != null)
        {
            m_PlayerDictionary.Remove(slotToRemove);
            Destroy(slotToRemove.gameObject);
        }
    }

    void SetupPlayerSlotUI(ulong playerId)
    {
        foreach (var existing in m_PlayerDictionary.Keys)
            if (existing.playerID == playerId) return;

        PlayerSlot slot = Instantiate(m_PlayerSlotPrefab, m_ConnectedPlayersViewportContentTransform).GetComponent<PlayerSlot>();
        slot.playerID = playerId;

        if (NetworkGameManager.Instance.TryGetPlayerByID(playerId, out NetworkPlayer player))
        {
            if (m_PlayerDictionary.TryAdd(slot, player))
            {
                slot.Setup(player);

                if (player.IsLocalPlayer)
                {
                    slot.playerSlotName.text += " (You)";
                }
            }
        }
        else
        {
            UtilTools.Log($"Player with id {playerId} is null. This is a bug.", 2);
        }
    }
}