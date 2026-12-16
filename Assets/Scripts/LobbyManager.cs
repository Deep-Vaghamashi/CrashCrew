using System;
using System.Text;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(NetworkObject))]
public class LobbyManager : NetworkBehaviour
{
    public struct LobbyEntry : INetworkSerializable, IEquatable<LobbyEntry>
    {
        public ulong ClientId;
        public FixedString64Bytes Name;
        public bool Ready;
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Name);
            serializer.SerializeValue(ref Ready);
        }
        public bool Equals(LobbyEntry other) => ClientId == other.ClientId && Name.Equals(other.Name) && Ready == other.Ready;
    }

    private NetworkList<LobbyEntry> roster;
    private bool starting;
    private GameObject uiRoot;
    private TMP_Text playerList, status, role, readyLabel, roomLabel;
    private Button copyCodeButton;
    private Button readyButton, startButton, leaveButton;
    private string error = "";
    public bool IsAcceptingPlayers => IsSpawned && IsServer && !starting;

    private void Awake() => roster = new NetworkList<LobbyEntry>();
    public override void OnNetworkSpawn()
    {
        starting = false;
        if (IsServer) { roster.Clear(); ReconcileRoster(); }
    }

    public override void OnNetworkDespawn()
    {
        if (uiRoot != null) uiRoot.SetActive(false);
        base.OnNetworkDespawn();
    }

    private void Start()
    {
        // Keep the original scene assets, but hide its prototype menu at runtime.
        GameObject legacy = GameObject.Find("LobbyCanvas");
        if (legacy != null) legacy.SetActive(false);
        Day12UI.EnsureEventSystem();
        uiRoot = Day12UI.CanvasRoot("Day12LobbyCanvas");
        SceneManager.MoveGameObjectToScene(uiRoot, gameObject.scene);
        RectTransform p = Day12UI.Panel(uiRoot.transform, 740, 620);
        Day12UI.Label(p, "CRASHCREW  /  LOBBY", 34, 0, 268, 660, 52, Day12UI.Accent);
        role = Day12UI.Label(p, "Connecting...", 18, 0, 215, 660, 38, Day12UI.Muted);
        roomLabel = Day12UI.Label(p, "", 23, -100, 168, 430, 42, Day12UI.Accent);
        copyCodeButton = Day12UI.Button(p, "COPY CODE", 235, 168, 170, 38, Day12UI.Secondary, CopyCode);
        playerList = Day12UI.Label(p, "", 25, 0, 65, 650, 150, Color.white);
        playerList.richText = false;
        status = Day12UI.Label(p, "Waiting for players...", 18, 0, -48, 660, 60, Day12UI.Muted);
        readyButton = Day12UI.Button(p, "READY", 0, -119, 320, 48, Day12UI.Accent, ToggleReady, out readyLabel);
        startButton = Day12UI.Button(p, "START MATCH", 0, -179, 320, 48, Day12UI.Blue, StartMatch);
        leaveButton = Day12UI.Button(p, "LEAVE LOBBY", 0, -239, 320, 48, Day12UI.Secondary, () => NetworkBootstrap.Instance?.LeaveSession());
        readyButton.interactable = false; startButton.interactable = false;
    }

    private void CopyCode()
    {
        var session = NetworkBootstrap.Instance;
        if (session != null && session.IsRelaySession && !string.IsNullOrEmpty(session.RoomCode))
            GUIUtility.systemCopyBuffer = session.RoomCode;
    }

    private int IndexOf(ulong id)
    {
        for (int i = 0; i < roster.Count; i++) if (roster[i].ClientId == id) return i;
        return -1;
    }

    private void ReconcileRoster()
    {
        if (!IsServer || !IsSpawned || starting) return;
        for (int i = roster.Count - 1; i >= 0; i--)
            if (!NetworkManager.ConnectedClients.ContainsKey(roster[i].ClientId)) roster.RemoveAt(i);
        foreach (ulong id in NetworkManager.ConnectedClientsIds)
        {
            if (IndexOf(id) >= 0) continue;
            string name = NetworkBootstrap.Instance != null ? NetworkBootstrap.Instance.NameFor(id) : "Player " + id;
            roster.Add(new LobbyEntry { ClientId = id, Name = new FixedString64Bytes(NetworkBootstrap.CleanName(name)), Ready = false });
        }
    }

    private bool AllReady()
    {
        if (roster.Count != NetworkBootstrap.MaxPlayers) return false;
        for (int i = 0; i < roster.Count; i++) if (!roster[i].Ready) return false;
        return true;
    }

    private bool CanStart()
    {
        if (!IsSpawned || !IsHost || starting || NetworkManager == null) return false;
        if (NetworkManager.ConnectedClientsIds.Count != NetworkBootstrap.MaxPlayers || !AllReady()) return false;
        var bootstrap = NetworkBootstrap.Instance;
        if (bootstrap == null || bootstrap.AdmittedCount != roster.Count) return false;
        foreach (ulong id in NetworkManager.ConnectedClientsIds) if (IndexOf(id) < 0) return false;
        return true;
    }

    private void ToggleReady()
    {
        if (!IsSpawned || !IsClient || !NetworkManager.IsConnectedClient || starting) return;
        int i = IndexOf(NetworkManager.LocalClientId);
        if (i < 0) return;
        bool value = !roster[i].Ready;
        if (IsServer) SetReady(NetworkManager.LocalClientId, value);
        else SetReadyRpc(value);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void SetReadyRpc(bool value, RpcParams rpcParams = default)
    { SetReady(rpcParams.Receive.SenderClientId, value); }

    private void SetReady(ulong sender, bool value)
    {
        if (!IsServer || !IsSpawned || starting || !NetworkManager.ConnectedClients.ContainsKey(sender)) return;
        int i = IndexOf(sender);
        if (i < 0) return;
        LobbyEntry entry = roster[i]; entry.Ready = value; roster[i] = entry;
    }

    // Keep existing Lobby scene's serialized StartMatch method compatible.
    public void StartMatch()
    {
        if (!CanStart()) return;
        starting = true; error = "";
        var result = NetworkManager.SceneManager.LoadScene("Arena", LoadSceneMode.Single);
        if (result != SceneEventProgressStatus.Started)
        { starting = false; error = "Could not load Arena: " + result; }
    }

    private void Update()
    {
        if (IsServer && IsSpawned) ReconcileRoster();
        if (status == null) return;
        var session = NetworkBootstrap.Instance;
        bool relay = session != null && session.IsRelaySession;
        roomLabel.text = relay ? "ROOM CODE: " + session.RoomCode : "LOCAL / SAME PC";
        copyCodeButton.gameObject.SetActive(relay && !string.IsNullOrEmpty(session.RoomCode));
        bool online = IsSpawned && IsClient && NetworkManager != null && NetworkManager.IsConnectedClient;
        if (!online)
        {
            role.text = "Synchronizing lobby..."; readyButton.interactable = false;
            startButton.interactable = false; return;
        }
        role.text = (IsHost ? "HOST" : "CLIENT") + "  |  " + roster.Count + " / " + NetworkBootstrap.MaxPlayers + " players";
        var list = new StringBuilder();
        for (int i = 0; i < roster.Count; i++)
        {
            LobbyEntry e = roster[i];
            list.Append(e.Name.ToString());
            if (e.ClientId == Unity.Netcode.NetworkManager.ServerClientId) list.Append("  [Host]");
            if (e.ClientId == NetworkManager.LocalClientId) list.Append("  [You]");
            list.Append(e.Ready ? "    READY" : "    NOT READY");
            list.AppendLine();
        }
        playerList.text = list.ToString();
        int self = IndexOf(NetworkManager.LocalClientId);
        readyLabel.text = self >= 0 && roster[self].Ready ? "NOT READY" : "READY";
        readyButton.interactable = self >= 0 && !starting;
        startButton.gameObject.SetActive(IsHost);
        startButton.interactable = CanStart();
        leaveButton.interactable = !starting;
        status.text = starting ? "Loading arena..." : error.Length > 0 ? error :
            roster.Count < NetworkBootstrap.MaxPlayers ? "Waiting for another player..." :
            AllReady() ? (IsHost ? "Everyone is ready. Start the match!" : "Waiting for host to start.") : "Both players must be ready.";
    }
}
