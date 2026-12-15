using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Net.Sockets;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;

// Stays on the existing Bootstrap NetworkManager, across all scene changes.
public class NetworkBootstrap : MonoBehaviour
{
    public static NetworkBootstrap Instance { get; private set; }
    public const int MaxPlayers = 2; // Arena currently has two spawn points.
    public const ushort Port = 7777;
    private NetworkManager net;
    private UnityTransport transport;
    private readonly Dictionary<ulong, string> admitted = new Dictionary<ulong, string>();
    private readonly Dictionary<ulong, double> reservations = new Dictionary<ulong, double>();
    private bool sessionStarted, joining, returning, hosting;
    private double deadline;
    private string localName = "Player";
    public string Status { get; private set; } = "Ready to connect.";
    public bool Busy => sessionStarted || returning;
    public bool IsHosting => hosting;
    public int AdmittedCount => admitted.Count;
    public string SavedName => localName;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        net = GetComponent<NetworkManager>();
        transport = GetComponent<UnityTransport>();
        localName = CleanName(PlayerPrefs.GetString("CrashCrew.PlayerName", "Player"));
    }

    private void Start()
    {
        if (net == null || transport == null)
        { Debug.LogError("CrashCrew: Bootstrap needs NetworkManager and UnityTransport.", this); return; }
        net.OnClientConnectedCallback += Connected;
        net.OnClientDisconnectCallback += Disconnected;
        SceneManager.sceneLoaded += SceneLoaded;
        if (!net.IsListening) SceneManager.LoadScene("MainMenu", LoadSceneMode.Single);
    }

    private void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "MainMenu" && FindFirstObjectByType<MainMenuUI>() == null)
            new GameObject("Day12MainMenu").AddComponent<MainMenuUI>();
        if (scene.name == "Lobby" && sessionStarted && !returning && hosting)
            Status = "Lobby open.";
    }

    public static string CleanName(string raw)
    {
        // Restrict UTF-16 length to keep the UTF-8 payload inside FixedString64Bytes.
        var result = new StringBuilder(16);
        foreach (char c in (raw ?? "").Trim())
        {
            if (result.Length >= 16) break;
            if (!char.IsControl(c) && !char.IsSurrogate(c)) result.Append(c);
        }
        string value = result.ToString().Trim();
        return value.Length == 0 ? "Player" : value;
    }

    public string NameFor(ulong clientId) => admitted.TryGetValue(clientId, out string value)
        ? value : (clientId == NetworkManager.ServerClientId ? localName : "Player " + clientId);

    public void Host(string playerName) => Begin(playerName, "127.0.0.1", true);
    public void Join(string playerName, string address) => Begin(playerName, address, false);

    private void Begin(string playerName, string address, bool host)
    {
        if (net == null || transport == null || Busy || net.IsListening || net.ShutdownInProgress) return;
        if (string.IsNullOrWhiteSpace(playerName)) { Status = "Enter a player name."; return; }
        address = (address ?? "").Trim();
        if (!host && (!IPAddress.TryParse(address, out IPAddress ip) || ip.AddressFamily != AddressFamily.InterNetwork))
        { Status = "Enter a valid IPv4 host address (e.g. 127.0.0.1)."; return; }
        localName = CleanName(playerName);
        PlayerPrefs.SetString("CrashCrew.PlayerName", localName);
        PlayerPrefs.Save();
        admitted.Clear(); reservations.Clear();
        hosting = host;
        joining = !host;
        sessionStarted = true;
        returning = false;
        deadline = Time.unscaledTimeAsDouble + 20;
        Status = host ? "Creating lobby..." : "Connecting to " + address + "...";
        // Both peers must use the same approval configuration. No automatic cars in Lobby.
        net.NetworkConfig.ConnectionApproval = true;
        net.NetworkConfig.ConnectionData = Encoding.UTF8.GetBytes(localName);
        if (host)
        {
            admitted[NetworkManager.ServerClientId] = localName;
            net.ConnectionApprovalCallback = Approve;
            // Loopback-only for local testing. LAN/Relay is Day 13.
            transport.SetConnectionData("127.0.0.1", Port, "127.0.0.1");
        }
        else
        {
            net.ConnectionApprovalCallback = null;
            transport.SetConnectionData(address, Port);
        }
        bool started = host ? net.StartHost() : net.StartClient();
        if (!started) { StopSession("Could not start networking. Check port 7777 and Console."); return; }
        if (host) StartCoroutine(OpenLobby());
    }

    private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
    {
        ulong id = request.ClientNetworkId;
        response.Pending = false;
        response.CreatePlayerObject = false;
        if (id == NetworkManager.ServerClientId)
        { response.Approved = true; admitted[id] = localName; return; }
        LobbyManager lobby = FindFirstObjectByType<LobbyManager>();
        if (returning || lobby == null || !lobby.IsAcceptingPlayers || SceneManager.GetActiveScene().name != "Lobby")
        { response.Approved = false; response.Reason = "Host is not accepting players in the lobby."; return; }
        if (admitted.Count >= MaxPlayers)
        { response.Approved = false; response.Reason = "Lobby is full (2 players)."; return; }
        if (request.Payload == null || request.Payload.Length > 64)
        { response.Approved = false; response.Reason = "Invalid player name."; return; }
        admitted[id] = CleanName(Encoding.UTF8.GetString(request.Payload));
        reservations[id] = Time.unscaledTimeAsDouble + 30;
        response.Approved = true;
    }

    private IEnumerator OpenLobby()
    {
        yield return null;
        if (!returning && net.IsHost && net.IsListening)
        {
            var result = net.SceneManager.LoadScene("Lobby", LoadSceneMode.Single);
            if (result != SceneEventProgressStatus.Started) StopSession("Could not load Lobby: " + result);
        }
    }

    private void Connected(ulong clientId)
    {
        if (hosting) reservations.Remove(clientId);
        if (clientId == net.LocalClientId && !hosting && !returning)
        { joining = false; Status = "Connected. Loading lobby..."; }
    }

    private void Disconnected(ulong clientId)
    {
        if (hosting)
        {
            if (clientId != NetworkManager.ServerClientId) { admitted.Remove(clientId); reservations.Remove(clientId); }
            return;
        }
        if (sessionStarted && !returning && (clientId == net.LocalClientId || !net.IsConnectedClient))
            StopSession(string.IsNullOrEmpty(net.DisconnectReason) ? "Disconnected from host." : net.DisconnectReason);
    }

    private void Update()
    {
        if (net == null) return;
        // Release abandoned approval reservations if a connection never completes.
        if (hosting && net.IsServer && reservations.Count > 0)
        {
            var expired = new List<ulong>();
            foreach (var pair in reservations)
                if (Time.unscaledTimeAsDouble >= pair.Value) expired.Add(pair.Key);
            foreach (ulong id in expired)
            {
                reservations.Remove(id);
                if (!net.ConnectedClients.ContainsKey(id)) admitted.Remove(id);
            }
        }
        if (joining && !returning && Time.unscaledTimeAsDouble >= deadline)
            StopSession("Connection timed out. Start the host first and check the address.");
        // Handle transport stop even if a disconnect callback wasn't delivered.
        if (sessionStarted && !returning && !net.IsListening && !net.ShutdownInProgress)
            StopSession(string.IsNullOrEmpty(net.DisconnectReason) ? "Connection ended." : net.DisconnectReason);
        if (returning && net.IsListening && !net.ShutdownInProgress) net.Shutdown();
        if (returning && !net.IsListening && !net.ShutdownInProgress)
        {
            returning = false; sessionStarted = false; joining = false; hosting = false;
            admitted.Clear(); reservations.Clear();
            net.ConnectionApprovalCallback = null;
            if (SceneManager.GetActiveScene().name != "MainMenu")
                SceneManager.LoadScene("MainMenu", LoadSceneMode.Single);
            else if (FindFirstObjectByType<MainMenuUI>() == null)
                new GameObject("Day12MainMenu").AddComponent<MainMenuUI>();
        }
    }

    public void LeaveSession() => StopSession("Left the session.");
    public void CancelConnection() => StopSession("Connection cancelled.");
    private void StopSession(string reason)
    {
        if (returning) return;
        Status = reason; joining = false; returning = true;
        StopAllCoroutines();
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= SceneLoaded;
        if (net != null)
        {
            net.OnClientConnectedCallback -= Connected;
            net.OnClientDisconnectCallback -= Disconnected;
        }
        Instance = null;
    }
}
