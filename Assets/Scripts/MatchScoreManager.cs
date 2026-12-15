using System;
using Unity.Netcode;
using UnityEngine;

// Stored on the Arena's GameManager NetworkObject, not on a disposable car.
[RequireComponent(typeof(NetworkObject), typeof(GameManager))]
public class MatchScoreManager : NetworkBehaviour
{
    public struct ScoreEntry : INetworkSerializable, IEquatable<ScoreEntry>
    {
        public ulong ClientId;
        public int Points;

        public ScoreEntry(ulong clientId, int points)
        {
            ClientId = clientId;
            Points = points;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer)
            where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Points);
        }

        public bool Equals(ScoreEntry other)
        {
            return ClientId == other.ClientId && Points == other.Points;
        }
    }

    private NetworkList<ScoreEntry> scores;
    private GameManager gameManager;
    private NetworkManager subscribedManager;

    private void Awake()
    {
        scores = new NetworkList<ScoreEntry>(); // Everyone reads; only server writes.
        gameManager = GetComponent<GameManager>();
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        ResetAllScores();
        subscribedManager = NetworkManager;
        subscribedManager.OnClientDisconnectCallback += OnClientDisconnected;
    }

    public override void OnNetworkDespawn()
    {
        if (subscribedManager != null)
            subscribedManager.OnClientDisconnectCallback -= OnClientDisconnected;
        subscribedManager = null;
        base.OnNetworkDespawn();
    }

    private int FindIndex(ulong clientId)
    {
        for (int i = 0; i < scores.Count; i++)
            if (scores[i].ClientId == clientId) return i;
        return -1;
    }

    public int GetScore(ulong clientId)
    {
        int index = FindIndex(clientId);
        return index >= 0 ? scores[index].Points : 0;
    }

    public void RegisterPlayer(ulong clientId)
    {
        if (!IsSpawned || !IsServer ||
            gameManager.CurrentState.Value == GameManager.MatchState.Results ||
            !NetworkManager.ConnectedClients.ContainsKey(clientId)) return;

        if (FindIndex(clientId) < 0)
            scores.Add(new ScoreEntry(clientId, 0));
    }

    public void AddScore(ulong clientId, int amount)
    {
        if (!IsSpawned || !IsServer || amount <= 0 ||
            gameManager.CurrentState.Value != GameManager.MatchState.Playing ||
            !NetworkManager.ConnectedClients.ContainsKey(clientId)) return;

        RegisterPlayer(clientId);
        int index = FindIndex(clientId);
        if (index < 0) return;

        ScoreEntry entry = scores[index];
        entry.Points = (int)Math.Min(int.MaxValue, (long)entry.Points + amount);
        scores[index] = entry;
    }

    public void ResetScore(ulong clientId)
    {
        if (!IsSpawned || !IsServer ||
            gameManager.CurrentState.Value == GameManager.MatchState.Playing ||
            gameManager.CurrentState.Value == GameManager.MatchState.Results) return;
        int index = FindIndex(clientId);
        if (index >= 0) scores[index] = new ScoreEntry(clientId, 0);
    }

    public void ResetAllScores()
    {
        if (!IsSpawned || !IsServer) return;
        scores.Clear();
        foreach (ulong clientId in NetworkManager.ConnectedClientsIds)
            scores.Add(new ScoreEntry(clientId, 0));
    }

    private void OnClientDisconnected(ulong clientId)
    {
        if (!IsSpawned || !IsServer ||
            gameManager.CurrentState.Value == GameManager.MatchState.Results) return;
        int index = FindIndex(clientId);
        if (index >= 0) scores.RemoveAt(index);
    }

    // Called on clients with the synchronized list; the list stops changing at Results.
    public bool TryGetLeader(out ulong clientId, out int points, out bool draw)
    {
        clientId = 0;
        points = 0;
        draw = false;
        if (scores.Count == 0) return false;

        clientId = scores[0].ClientId;
        points = scores[0].Points;
        for (int i = 1; i < scores.Count; i++)
        {
            ScoreEntry entry = scores[i];
            if (entry.Points > points)
            {
                clientId = entry.ClientId;
                points = entry.Points;
                draw = false;
            }
            else if (entry.Points == points)
                draw = true;
        }
        return true;
    }
}
