using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;

public class PlayerRespawnManager : MonoBehaviour
{
    [SerializeField] private NetworkObject playerPrefab;
    [SerializeField] private float respawnDelay = 3f;
    [SerializeField] private float occupiedRadius = 2.5f;
    [SerializeField] private float retryDelay = 0.25f;
    public Transform[] spawnPoints;

    private readonly HashSet<ulong> pending = new HashSet<ulong>();

    // Existing Day 9 PlayerHealth calls this after the destroyed car despawns.
    public void RequestRespawn(ulong clientId)
    {
        NetworkManager manager = NetworkManager.Singleton;
        GameManager game = FindFirstObjectByType<GameManager>();
        if (!CanRespawn(manager, game, clientId) || !isActiveAndEnabled) return;

        if (playerPrefab == null || !HasSpawnPoint())
        {
            Debug.LogError("CrashCrew: assign PlayerCar and at least one spawn point on PlayerRespawnManager.", this);
            return;
        }

        if (!pending.Add(clientId)) return;
        StartCoroutine(RespawnAfterDelay(manager, game, clientId));
    }

    private static bool CanRespawn(NetworkManager manager, GameManager game, ulong clientId)
    {
        return manager != null && manager.IsListening && manager.IsServer &&
               game != null && game.IsSpawned &&
               game.CurrentState.Value == GameManager.MatchState.Playing &&
               manager.ConnectedClients.ContainsKey(clientId);
    }

    private IEnumerator RespawnAfterDelay(NetworkManager manager, GameManager game, ulong clientId)
    {
        try
        {
            double deadline = Time.timeAsDouble + Mathf.Max(0f, respawnDelay);
            while (Time.timeAsDouble < deadline)
            {
                if (!CanRespawn(manager, game, clientId)) yield break;
                yield return null;
            }

            while (CanRespawn(manager, game, clientId))
            {
                if (!manager.ConnectedClients.TryGetValue(clientId, out var client)) yield break;
                // Do not create another car if a different system has already spawned one.
                if (client.PlayerObject != null && client.PlayerObject.IsSpawned) yield break;
                if (playerPrefab == null || !HasSpawnPoint()) yield break;

                Physics.SyncTransforms();
                Transform point = FindAvailableSpawnPoint(clientId);
                if (point != null)
                {
                    NetworkObject player = Instantiate(playerPrefab, point.position, point.rotation);
                    player.SpawnAsPlayerObject(clientId, true);
                    // PlayerHealth.OnNetworkSpawn already restores max health.
                    Physics.SyncTransforms();
                    yield break;
                }

                // Never spawn on top of another vehicle. Retry while the match is active.
                double retryAt = Time.timeAsDouble + Mathf.Max(0.05f, retryDelay);
                while (Time.timeAsDouble < retryAt)
                {
                    if (!CanRespawn(manager, game, clientId)) yield break;
                    yield return null;
                }
            }
        }
        finally
        {
            pending.Remove(clientId);
        }
    }

    private bool HasSpawnPoint()
    {
        if (spawnPoints == null) return false;
        foreach (Transform point in spawnPoints)
            if (point != null) return true;
        return false;
    }

    private Transform FindAvailableSpawnPoint(ulong clientId)
    {
        int start = (int)(clientId % (ulong)spawnPoints.Length);
        for (int offset = 0; offset < spawnPoints.Length; offset++)
        {
            Transform point = spawnPoints[(start + offset) % spawnPoints.Length];
            if (point == null) continue;
            bool occupied = false;
            foreach (Collider col in Physics.OverlapSphere(point.position, Mathf.Max(0.1f, occupiedRadius)))
            {
                if (col.GetComponentInParent<PlayerCarController>() != null)
                {
                    occupied = true;
                    break;
                }
            }
            if (!occupied) return point;
        }
        return null;
    }

    public void CancelAllRespawns()
    {
        StopAllCoroutines();
        pending.Clear();
    }

    private void OnDisable() => CancelAllRespawns();
}
