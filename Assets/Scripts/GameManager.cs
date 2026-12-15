using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : NetworkBehaviour
{
    // Preserve the original enum values used by Day 9/10 scripts.
    public enum MatchState { Lobby, Countdown, Playing, Results, Preparing, Leaving }

    public struct RoundResult : INetworkSerializable, System.IEquatable<RoundResult>
    {
        public bool HasWinner;
        public bool IsDraw;
        public ulong WinnerClientId;
        public int Points;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref HasWinner);
            serializer.SerializeValue(ref IsDraw);
            serializer.SerializeValue(ref WinnerClientId);
            serializer.SerializeValue(ref Points);
        }

        public bool Equals(RoundResult other) => HasWinner == other.HasWinner &&
            IsDraw == other.IsDraw && WinnerClientId == other.WinnerClientId && Points == other.Points;
    }

    public NetworkVariable<MatchState> CurrentState = new NetworkVariable<MatchState>(MatchState.Lobby);
    public NetworkVariable<float> MatchTimeRemaining = new NetworkVariable<float>(300f);
    public NetworkVariable<double> PhaseEndsAt = new NetworkVariable<double>(0d);
    public NetworkVariable<RoundResult> FinalResult = new NetworkVariable<RoundResult>();
    public NetworkVariable<int> LoadedPlayers = new NetworkVariable<int>(0);
    public NetworkVariable<int> ConnectedPlayers = new NetworkVariable<int>(0);
    public NetworkVariable<int> RoundNumber = new NetworkVariable<int>(0);
    public NetworkVariable<int> AvailableSpawnPoints = new NetworkVariable<int>(0);

    [SerializeField] private float countdownDuration = 10f;
    [SerializeField] private float matchDuration = 300f;
    [SerializeField, Min(2)] private int minimumPlayers = 2;
    public int MinimumPlayers => Mathf.Max(2, minimumPlayers);

    private readonly HashSet<ulong> loaded = new HashSet<ulong>();
    private readonly HashSet<ulong> rejectClients = new HashSet<ulong>();
    private NetworkManager manager;
    private PlayerSpawnManager spawnManager;
    private PlayerRespawnManager respawnManager;
    private MatchScoreManager scoreManager;
    private bool arenaLoadCompleted;
    private double resultsActionsAt;

    public bool CanUseResultsControls => IsSpawned && IsHost &&
        CurrentState.Value == MatchState.Results && Time.unscaledTimeAsDouble >= resultsActionsAt;
    public bool CanReturnToLobby => CanUseResultsControls ||
        (IsSpawned && IsHost && CurrentState.Value == MatchState.Lobby && arenaLoadCompleted);

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        manager = NetworkManager;
        spawnManager = FindFirstObjectByType<PlayerSpawnManager>();
        respawnManager = FindFirstObjectByType<PlayerRespawnManager>();
        scoreManager = GetComponent<MatchScoreManager>();
        loaded.Clear();
        rejectClients.Clear();
        arenaLoadCompleted = false;
        CurrentState.Value = MatchState.Lobby;
        MatchTimeRemaining.Value = Mathf.Max(1f, matchDuration);
        PhaseEndsAt.Value = 0;
        FinalResult.Value = default;
        RoundNumber.Value = 0;
        manager.SceneManager.OnSceneEvent += OnSceneEvent;
        manager.OnClientConnectedCallback += OnClientConnected;
        manager.OnClientDisconnectCallback += OnClientDisconnected;
    }

    public override void OnNetworkDespawn()
    {
        StopAllCoroutines();
        if (manager != null)
        {
            if (manager.SceneManager != null)
                manager.SceneManager.OnSceneEvent -= OnSceneEvent;
            manager.OnClientConnectedCallback -= OnClientConnected;
            manager.OnClientDisconnectCallback -= OnClientDisconnected;
        }
        manager = null;
        loaded.Clear();
        rejectClients.Clear();
        base.OnNetworkDespawn();
    }

    private void OnSceneEvent(SceneEvent evt)
    {
        if (!IsSpawned || !IsServer) return;
        if (evt.SceneEventType == SceneEventType.LoadEventCompleted && evt.SceneName == "Arena")
        {
            arenaLoadCompleted = true;
            // The host is already in the Arena when it processes this completion.
            if (manager.IsHost) loaded.Add(manager.LocalClientId);
            if (evt.ClientsThatCompleted != null)
                foreach (ulong id in evt.ClientsThatCompleted) loaded.Add(id);
            if (evt.ClientsThatTimedOut != null)
                foreach (ulong id in evt.ClientsThatTimedOut)
                    if (id != manager.LocalClientId) rejectClients.Add(id);
        }
        else if (evt.SceneEventType == SceneEventType.SynchronizeComplete)
        {
            // Late join while waiting is allowed; active-round joins are rejected.
            if (CurrentState.Value == MatchState.Lobby) loaded.Add(evt.ClientId);
        }
    }

    private void OnClientConnected(ulong id)
    {
        if (CurrentState.Value == MatchState.Lobby)
        {
            // This callback is fired after initial client synchronization. The Arena
            // LoadEventCompleted barrier still gates all first-round participants.
            if (arenaLoadCompleted) loaded.Add(id);
        }
        else if (CurrentState.Value != MatchState.Leaving && id != manager.LocalClientId && !loaded.Contains(id))
            rejectClients.Add(id);
    }

    private void OnClientDisconnected(ulong id)
    {
        loaded.Remove(id);
        rejectClients.Remove(id);
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer || manager == null || !manager.IsListening) return;
        if (rejectClients.Count > 0)
        {
            var rejected = new List<ulong>(rejectClients);
            rejectClients.Clear();
            foreach (ulong id in rejected)
                if (manager.ConnectedClients.ContainsKey(id)) manager.DisconnectClient(id);
        }

        int count = manager.ConnectedClientsIds.Count;
        int readyCount = 0;
        foreach (ulong id in manager.ConnectedClientsIds)
            if (loaded.Contains(id)) readyCount++;
        ConnectedPlayers.Value = count;
        LoadedPlayers.Value = readyCount;
        AvailableSpawnPoints.Value = spawnManager != null ? spawnManager.SpawnCapacity : 0;

        switch (CurrentState.Value)
        {
            case MatchState.Lobby:
                if (arenaLoadCompleted && count >= MinimumPlayers && readyCount == count &&
                    spawnManager != null && AvailableSpawnPoints.Value >= count)
                    StartCoroutine(PrepareRound());
                break;
            case MatchState.Countdown:
                if (count < MinimumPlayers)
                {
                    CurrentState.Value = MatchState.Lobby;
                    PhaseEndsAt.Value = 0;
                }
                else if (manager.ServerTime.Time >= PhaseEndsAt.Value)
                {
                    PhaseEndsAt.Value = manager.ServerTime.Time + Mathf.Max(1f, matchDuration);
                    CurrentState.Value = MatchState.Playing;
                }
                break;
            case MatchState.Playing:
                MatchTimeRemaining.Value = Mathf.Max(0f, (float)(PhaseEndsAt.Value - manager.ServerTime.Time));
                if (MatchTimeRemaining.Value <= 0f || count < MinimumPlayers) EndRound();
                break;
        }
    }

    private IEnumerator PrepareRound()
    {
        CurrentState.Value = MatchState.Preparing;
        if (respawnManager != null) respawnManager.CancelAllRespawns();
        FinalResult.Value = default;
        PhaseEndsAt.Value = 0;
        MatchTimeRemaining.Value = Mathf.Max(1f, matchDuration);

        // Recreate cars, not the GameManager or network session. Old vehicle IDs
        // are rejected by the existing movement RPC validation.
        var cars = new List<NetworkObject>();
        foreach (ulong id in manager.ConnectedClientsIds)
        {
            var car = manager.ConnectedClients[id].PlayerObject;
            if (car != null && car.IsSpawned && car.GetComponent<PlayerCarController>() != null)
                cars.Add(car);
        }
        foreach (var car in cars)
            if (car != null && car.IsSpawned) car.Despawn(true);
        yield return null; // let destroyed objects and their colliders leave the scene

        if (!IsSpawned || !IsServer || manager == null || !manager.IsListening) yield break;
        int count = manager.ConnectedClientsIds.Count;
        if (count < MinimumPlayers || spawnManager == null || spawnManager.SpawnCapacity < count)
        {
            CurrentState.Value = MatchState.Lobby;
            yield break;
        }
        foreach (ulong id in manager.ConnectedClientsIds)
        {
            if (!loaded.Contains(id))
            {
                CurrentState.Value = MatchState.Lobby;
                yield break;
            }
        }
        if (scoreManager == null || !scoreManager.IsSpawned)
        {
            Debug.LogError("CrashCrew Day 11: MatchScoreManager must be on Arena GameManager.", this);
            EndRound(false);
            yield break;
        }
        scoreManager.ResetAllScores();
        if (!spawnManager.TrySpawnPlayers())
        {
            Debug.LogError("CrashCrew Day 11: round spawn failed; check PlayerSpawnManager assignments.", this);
            EndRound(false);
            yield break;
        }
        RoundNumber.Value++;
        PhaseEndsAt.Value = manager.ServerTime.Time + Mathf.Max(0f, countdownDuration);
        CurrentState.Value = MatchState.Countdown;
    }

    private void EndRound(bool calculateWinner = true)
    {
        if (respawnManager != null) respawnManager.CancelAllRespawns();
        var result = new RoundResult();
        if (calculateWinner && scoreManager != null && scoreManager.IsSpawned &&
            scoreManager.TryGetLeader(out ulong id, out int points, out bool draw))
        {
            result.HasWinner = true;
            result.IsDraw = draw;
            result.WinnerClientId = id;
            result.Points = points;
        }
        FinalResult.Value = result;
        MatchTimeRemaining.Value = 0f;
        PhaseEndsAt.Value = 0;
        resultsActionsAt = Time.unscaledTimeAsDouble + 1.0;
        CurrentState.Value = MatchState.Results;
    }

    public void Rematch()
    {
        if (!CanUseResultsControls) return;
        // Waiting permits a replacement player to join if someone disconnected.
        CurrentState.Value = MatchState.Lobby;
        PhaseEndsAt.Value = 0;
        MatchTimeRemaining.Value = Mathf.Max(1f, matchDuration);
    }

    public void ReturnToLobby()
    {
        if (!CanReturnToLobby) return;
        MatchState previous = CurrentState.Value;
        CurrentState.Value = MatchState.Leaving;
        if (respawnManager != null) respawnManager.CancelAllRespawns();
        var status = manager.SceneManager.LoadScene("Lobby", LoadSceneMode.Single);
        if (status != SceneEventProgressStatus.Started)
        {
            Debug.LogWarning("CrashCrew: could not load Lobby: " + status, this);
            CurrentState.Value = previous;
        }
    }

    // Keep the exact Day 10 RPC signature and authority/vehicle checks.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone,
        Delivery = RpcDelivery.Unreliable)]
    public void SubmitVehicleInputRpc(ulong vehicleId, Vector2 input, RpcParams rpcParams = default)
    {
        if (!IsSpawned || !IsServer || CurrentState.Value != MatchState.Playing) return;
        ulong senderId = rpcParams.Receive.SenderClientId;
        if (!NetworkManager.ConnectedClients.TryGetValue(senderId, out var client)) return;
        NetworkObject car = client.PlayerObject;
        if (car == null || !car.IsSpawned || car.OwnerClientId != senderId || car.NetworkObjectId != vehicleId) return;
        if (car.TryGetComponent<PlayerCarController>(out var controller)) controller.AcceptServerInput(input);
    }
}
