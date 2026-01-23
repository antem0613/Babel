using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LobbySetup : NetworkBehaviour
{
    public static LobbySetup Instance;

    [SerializeField]
    GameObject vrPlayerPrefab, pcPlayerPrefab, preparingBtnPC, readyBtnPC, startBtnPC, clientPlayerUI;

    [SerializeField]
    TMP_Text roomNameAndCode, hostName, clientName;

    [SerializeField]
    Image waitingClient;

    NetworkVariable<bool> isHostReady = new NetworkVariable<bool>(false);
    NetworkVariable<bool> isClientReady = new NetworkVariable<bool>(false);

    float val = 0f;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }

        Transform spawnPoint;

        if ( PlayerConstData.Instance == null)
        {
            return;
        }

        if (PlayerConstData.Instance.role == PlayerRole.VR)
        {
            spawnPoint = GameObject.FindWithTag("VRSpawnPoint").transform;
            Instantiate(vrPlayerPrefab, spawnPoint.position, spawnPoint.rotation);
        }
        else
        {
            spawnPoint = GameObject.FindWithTag("PCSpawnPoint").transform;
            PCPlayerController player = Instantiate(pcPlayerPrefab, spawnPoint.position, spawnPoint.rotation).gameObject.GetComponent<PCPlayerController>();
            player.canMove = false;
        }

        PlayerConstData.Instance.isSpawned = true;
        
        readyBtnPC.SetActive(false);
        startBtnPC.SetActive(false);
        clientPlayerUI.SetActive(false);
    }

    private void Update()
    {
        if (NetworkGameManager.IsHost && NetworkManager.Singleton.ConnectedClientsList.Count < 2)
        {
            if (!waitingClient.gameObject.activeSelf)
            {
                waitingClient.gameObject.SetActive(true);
            }

            val += Time.deltaTime;

            if (val > 1f)
            {
                val = 0f;
            }

            waitingClient.fillAmount = val;
        }
        else if (waitingClient.gameObject.activeSelf)
        {
            clientName.text = PlayerConstData.Instance.playerName;
            waitingClient.gameObject.SetActive(false);
            clientPlayerUI.SetActive(true);
        }
    }

    public void Ready()
    {
        //Update player status to ready
        if (NetworkGameManager.IsHost)
        {
            isHostReady.Value = true;
        }
        else
        {
            isClientReady.Value = true;
        }

        if (isHostReady.Value && isClientReady.Value && IsHost)
        {
            if(PlayerConstData.Instance.role == PlayerRole.PC)
            {
                readyBtnPC.SetActive(false);
                startBtnPC.SetActive(true);
            }
        }

        if (PlayerConstData.Instance.role == PlayerRole.PC)
        {
            preparingBtnPC.SetActive(false);
            readyBtnPC.SetActive(true);
        }
    }

    public void UnReady()
    {
        //Update player status to unready
        if (NetworkGameManager.IsHost)
        {
            isHostReady.Value = false;
        }
        else
        {
            isClientReady.Value = false;
        }

        if (PlayerConstData.Instance.role == PlayerRole.PC)
        {
            preparingBtnPC.SetActive(true);
            readyBtnPC.SetActive(false);
        }
    }

    public void StartGame()
    {
        if (isHostReady.Value && isClientReady.Value)
        {
            //Both players are ready, start the game
            NetworkManager.Singleton.SceneManager.LoadScene("MainScene", LoadSceneMode.Single);
        }
    }

    public void Kick()
    {
        if (!NetworkGameManager.IsHost) return;
        foreach (var client in NetworkManager.Singleton.ConnectedClientsList)
        {
            if (client.ClientId != NetworkManager.Singleton.LocalClientId)
            {
                NetworkManager.Singleton.DisconnectClient(client.ClientId);
                break;
            }
        }
    }

    private void Start()
    {
        roomNameAndCode.text = NetworkGameManager.ConnectedRoomName.Value + " : " + NetworkGameManager.ConnectedRoomCode;
        if (NetworkGameManager.IsHost)
        {
            hostName.text = PlayerConstData.Instance.playerName;
        }
        else
        {
            hostName.text = NetworkManager.Singleton.ConnectedHostname;
            clientName.text = PlayerConstData.Instance.playerName;
        }
    }

    public override void OnDestroy()
    {
        base.OnDestroy();
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
