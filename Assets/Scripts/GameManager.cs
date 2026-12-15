using UnityEngine;
using Unity.Netcode;

public class GameManager : NetworkBehaviour
{
    public enum MatchState
    {
        Lobby,
        Countdown,
        Playing,
        Results
    }

    public NetworkVariable<MatchState> CurrentState =
        new NetworkVariable<MatchState>(MatchState.Lobby,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public NetworkVariable<float> MatchTimeRemaining =
        new NetworkVariable<float>(300f,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    [SerializeField] private float countdownDuration = 10f;
    [SerializeField] private float matchDuration = 300f;

    private float countdownTimer;

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        StartMatch();
    }

    private void Update()
    {
        if (!IsSpawned || !IsServer) return;
        if (CurrentState.Value == MatchState.Countdown) UpdateCountdown();
        else if (CurrentState.Value == MatchState.Playing) UpdateMatchTimer();
    }

    // The RPC lives on the Arena GameManager, which survives vehicle destruction.
    // Old input packets refer to the old car ID and are discarded, not replayed.
    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone,
        Delivery = RpcDelivery.Unreliable)]
    public void SubmitVehicleInputRpc(ulong vehicleId, Vector2 input,
        RpcParams rpcParams = default)
    {
        if (!IsSpawned || !IsServer || CurrentState.Value != MatchState.Playing)
            return;

        ulong senderId = rpcParams.Receive.SenderClientId;
        if (!NetworkManager.ConnectedClients.TryGetValue(senderId, out var client))
            return;

        NetworkObject car = client.PlayerObject;
        if (car == null || !car.IsSpawned || car.OwnerClientId != senderId ||
            car.NetworkObjectId != vehicleId)
            return;

        if (car.TryGetComponent<PlayerCarController>(out var controller))
            controller.AcceptServerInput(input);
    }

    private void StartMatch()
    {
        // Keep the Day 9 manual initial spawn API and lobby-to-Arena flow.
        var spawnManager = FindFirstObjectByType<PlayerSpawnManager>();
        if (spawnManager != null) spawnManager.SpawnPlayers();

        var scoreManager = GetComponent<MatchScoreManager>();
        if (scoreManager == null)
            Debug.LogError("CrashCrew: add MatchScoreManager to this Arena GameManager.", this);
        else if (scoreManager.IsSpawned)
            scoreManager.ResetAllScores();
        // If its OnNetworkSpawn has not run yet, it initializes its own list there.

        CurrentState.Value = MatchState.Countdown;
        countdownTimer = Mathf.Max(0f, countdownDuration);
        MatchTimeRemaining.Value = Mathf.Max(1f, matchDuration);
    }

    private void UpdateCountdown()
    {
        countdownTimer -= Time.deltaTime;
        if (countdownTimer <= 0f) CurrentState.Value = MatchState.Playing;
    }

    private void UpdateMatchTimer()
    {
        MatchTimeRemaining.Value = Mathf.Max(0f, MatchTimeRemaining.Value - Time.deltaTime);
        if (MatchTimeRemaining.Value <= 0f)
            CurrentState.Value = MatchState.Results;
    }
}
