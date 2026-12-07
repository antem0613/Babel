using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

/// <summary>同じネットワークで見つかった LAN の部屋。</summary>
public readonly struct LanRoom
{
    public readonly string Name;
    public readonly string Address;
    public readonly ushort Port;
    public readonly int Players;
    public readonly int MaxPlayers;
    public readonly bool InGame;
    /// <summary>ホストのアプリごとの ID。同じ部屋がブロードキャストと同じ PC 向けの両方で届いても 1 つにまとめる。</summary>
    public readonly string HostId;
    /// <summary>
    /// ゲーム中に接続が切れた人の戻りを待っているとき、その人の ID（分からなければ "*"）。空なら待っていない。
    /// 待っている部屋は、その人以外の一覧には出さない。
    /// </summary>
    public readonly string Reserved;
    /// <summary>ホストのビルド ID（<see cref="BuildIdentity"/>）。違うビルドの部屋には入れない。</summary>
    public readonly string Build;

    public LanRoom(string name, string address, ushort port, int players, int maxPlayers, bool inGame, string hostId, string reserved = "", string build = "")
    {
        HostId = hostId;
        Reserved = reserved ?? "";
        Build = build ?? "";
        Name = name;
        Address = address;
        Port = port;
        Players = players;
        MaxPlayers = maxPlayers;
        InGame = inGame;
    }

    /// <summary>空きがあれば入れる。ゲーム中でも、空いているロールで入り直せる。</summary>
    public bool Joinable => Players < MaxPlayers;
    public string Key => $"{HostId}:{Port}";
}

/// <summary>
/// LAN（同じネットワーク）の部屋を見つける。
/// ホストは部屋の情報を UDP のブロードキャストで 1 秒ごとに知らせ、ほかの人はそれを受け取って一覧にする。
/// 一定時間知らせが来なくなった部屋は一覧から消す。<see cref="LobbyController"/> が持つ。
/// <para>Android（Quest 単体）ではブロードキャストの受信に Wi-Fi のマルチキャストロックが要ることがある（未対応）。</para>
/// </summary>
public class LanDiscovery : MonoBehaviour
{
    public const int k_Port = 47777;
    const string k_Magic = "BABEL1";
    const float k_BeaconInterval = 1f;
    const float k_Expire = 3.5f;
    const int k_MaxPlayers = 2;
    static readonly string s_HostId = Guid.NewGuid().ToString("N").Substring(0, 12);

    UdpClient m_Listener;
    UdpClient m_Sender;
    float m_NextBeacon;
    readonly Dictionary<string, (LanRoom room, float seen)> m_Rooms = new();
    readonly List<LanRoom> m_Sorted = new();

    /// <summary>見つかった部屋が増えた・減った・変わった。</summary>
    public event Action Changed;

    public IReadOnlyList<LanRoom> Rooms => m_Sorted;

    void OnEnable()
    {
        try
        {
            m_Listener = new UdpClient();
            // 同じ PC で複数起動しても受け取れるように
            m_Listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            m_Listener.Client.Bind(new IPEndPoint(IPAddress.Any, k_Port));
            m_Listener.Client.Blocking = false;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LanDiscovery] 受信を始められませんでした: {e.Message}");
            m_Listener?.Dispose();
            m_Listener = null;
        }
        try
        {
            m_Sender = new UdpClient { EnableBroadcast = true };
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[LanDiscovery] 送信を始められませんでした: {e.Message}");
            m_Sender = null;
        }
    }

    void OnDisable()
    {
        m_Listener?.Dispose();
        m_Listener = null;
        m_Sender?.Dispose();
        m_Sender = null;
        m_Rooms.Clear();
        m_Sorted.Clear();
    }

    void Update()
    {
        Receive();
        Expire();
        if (Time.unscaledTime >= m_NextBeacon)
        {
            m_NextBeacon = Time.unscaledTime + k_BeaconInterval;
            Beacon();
        }
    }

    // ---- 受信 ----

    void Receive()
    {
        if (m_Listener == null) return;
        bool changed = false;
        try
        {
            while (m_Listener.Available > 0)
            {
                var from = new IPEndPoint(IPAddress.Any, 0);
                var data = m_Listener.Receive(ref from);
                if (TryParse(data, from.Address.ToString(), out var room) && room.HostId != s_HostId)
                {
                    // 同じ部屋が LAN のアドレスと同じ PC 向け（127.0.0.1）の両方で届いたら、LAN のアドレスを使う
                    bool had = m_Rooms.TryGetValue(room.Key, out var old);
                    if (had && IPAddress.IsLoopback(IPAddress.Parse(room.Address)) && !IPAddress.IsLoopback(IPAddress.Parse(old.room.Address)))
                        room = new LanRoom(room.Name, old.room.Address, room.Port, room.Players, room.MaxPlayers, room.InGame, room.HostId, room.Reserved, room.Build);
                    changed |= !had || !old.room.Equals(room);
                    m_Rooms[room.Key] = (room, Time.unscaledTime);
                }
            }
        }
        catch (SocketException)
        {
            // 受け取れなかった分は次の知らせを待つ
        }
        if (changed) Rebuild();
    }

    void Expire()
    {
        List<string> old = null;
        foreach (var kv in m_Rooms)
            if (Time.unscaledTime - kv.Value.seen > k_Expire) (old ??= new List<string>()).Add(kv.Key);
        if (old == null) return;
        foreach (var k in old) m_Rooms.Remove(k);
        Rebuild();
    }

    void Rebuild()
    {
        m_Sorted.Clear();
        foreach (var kv in m_Rooms) m_Sorted.Add(kv.Value.room);
        m_Sorted.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.Ordinal));
        Changed?.Invoke();
    }

    static bool TryParse(byte[] data, string address, out LanRoom room)
    {
        room = default;
        var parts = Encoding.UTF8.GetString(data).Split('\n');
        if (parts.Length < 7 || parts[0] != k_Magic) return false;
        if (!ushort.TryParse(parts[2], out var port) || !int.TryParse(parts[3], out var players) || !int.TryParse(parts[4], out var max)) return false;
        room = new LanRoom(parts[1], address, port, players, max, parts[5] == "1", parts[6], parts.Length > 7 ? parts[7] : "", parts.Length > 8 ? parts[8] : "");
        return true;
    }

    // ---- 送信（ホストのとき） ----

    void Beacon()
    {
        var nm = NetworkManager.Singleton;
        if (m_Sender == null || nm == null || !nm.IsServer || !nm.IsListening) return;
        if (NetworkGameManager.CurrentSessionType != SessionType.LocalOnly) return;
        if (nm.NetworkConfig.NetworkTransport is not UnityTransport transport) return;

        bool inGame = NetworkGameManager.Instance != null &&
                      UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != NetworkGameManager.Instance.LobbySceneName;
        string name = NetworkGameManager.ConnectedRoomName.Value;
        // 接続が切れた人の戻りを待っているときは、その人の ID を付ける（ほかの人の一覧には出なくなる）
        var game = Babel.Gameplay.GameManager.Instance;
        string reserved = game != null && game.IsSpawned && game.IsPartnerAway ? Babel.Gameplay.GameManager.ReservationOf(game.AwayKey) : "";
        var text = $"{k_Magic}\n{name.Replace("\n", " ")}\n{transport.ConnectionData.Port}\n{nm.ConnectedClientsIds.Count}\n{k_MaxPlayers}\n{(inGame ? 1 : 0)}\n{s_HostId}\n{reserved}\n{BuildIdentity.Current}";
        var bytes = Encoding.UTF8.GetBytes(text);
        try
        {
            m_Sender.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Broadcast, k_Port));
            // 同じ PC で動かしているほかのプレイヤー向け（ブロードキャストが自分に届かない環境があるため）
            m_Sender.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Loopback, k_Port));
        }
        catch (SocketException e)
        {
            Debug.LogWarning($"[LanDiscovery] 部屋の知らせを送れませんでした: {e.Message}");
        }
    }
}
