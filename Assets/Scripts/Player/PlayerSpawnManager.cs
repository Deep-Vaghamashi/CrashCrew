
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using Unity.Netcode.Components;

public class PlayerSpawnManager : MonoBehaviour
{
    [SerializeField] private NetworkObject playerPrefab;

    public Transform[] spawnPoints;

    private NetworkManager manager;

    private readonly HashSet<ulong> pending =
        new HashSet<ulong>();

    private readonly HashSet<ulong> manualSpawnRequests =
        new HashSet<ulong>();

    private readonly List<ulong> processing =
        new List<ulong>();

    private void Start()
    {
        manager = NetworkManager.Singleton;

        if (manager == null || !manager.IsServer)
            return;

        foreach (ulong clientId in manager.ConnectedClientsIds)
            pending.Add(clientId);

        manager.OnClientConnectedCallback += OnClientConnected;
        manager.OnClientDisconnectCallback += OnClientDisconnected;
    }

    public void SpawnPlayers()
    {
        manager = NetworkManager.Singleton;

        if (manager == null || !manager.IsServer)
            return;

        foreach (ulong clientId in manager.ConnectedClientsIds)
        {
            pending.Add(clientId);
            manualSpawnRequests.Add(clientId);
        }
    }

    private void OnClientConnected(ulong clientId)
    {
        pending.Add(clientId);
    }

    private void OnClientDisconnected(ulong clientId)
    {
        pending.Remove(clientId);
        manualSpawnRequests.Remove(clientId);
    }

    private void Update()
    {
        if (manager == null || !manager.IsServer)
            return;

        if (spawnPoints == null || spawnPoints.Length == 0)
            return;

        processing.Clear();
        processing.AddRange(pending);
        processing.Sort();

        foreach (ulong clientId in processing)
        {
            if (!manager.ConnectedClients.TryGetValue(
                clientId, out var client))
            {
                pending.Remove(clientId);
                manualSpawnRequests.Remove(clientId);
                continue;
            }

            NetworkObject player = client.PlayerObject;

            if (player != null && !player.IsSpawned)
                continue;

            if (player == null &&
                !manualSpawnRequests.Contains(clientId))
                continue;

            int start = (int)(clientId %
                (ulong)spawnPoints.Length);

            for (int i = 0; i < spawnPoints.Length; i++)
            {
                int index = (start + i) % spawnPoints.Length;
                Transform point = spawnPoints[index];

                if (point == null ||
                    IsOccupied(point.position, player))
                    continue;

                if (player == null)
                {
                    if (playerPrefab == null)
                    {
                        Debug.LogError(
                            "Player prefab is not assigned!");
                        pending.Remove(clientId);
                        manualSpawnRequests.Remove(clientId);
                        break;
                    }

                    player = Instantiate(
                        playerPrefab,
                        point.position,
                        point.rotation
                    );

                    player.SpawnAsPlayerObject(
                        clientId, true
                    );

                    Debug.Log("Spawned Player: " + clientId);
                }
                else
                {
                    if (player.TryGetComponent<Rigidbody>(
                        out var rb))
                    {
                        if (!rb.isKinematic)
                        {
                            rb.linearVelocity = Vector3.zero;
                            rb.angularVelocity = Vector3.zero;
                        }

                        rb.position = point.position;
                        rb.rotation = point.rotation;
                    }

                    if (player.TryGetComponent<NetworkTransform>(
                        out var networkTransform))
                    {
                        networkTransform.Teleport(
                            point.position,
                            point.rotation,
                            player.transform.localScale
                        );
                    }
                    else
                    {
                        player.transform.SetPositionAndRotation(
                            point.position,
                            point.rotation
                        );
                    }
                }

                Physics.SyncTransforms();

                pending.Remove(clientId);
                manualSpawnRequests.Remove(clientId);
                break;
            }
        }
    }

    private bool IsOccupied(
        Vector3 position, NetworkObject player)
    {
        Collider[] colliders =
            Physics.OverlapSphere(position, 2.5f);

        foreach (Collider collider in colliders)
        {
            PlayerCarController car =
                collider.GetComponentInParent<PlayerCarController>();

            if (car != null && car.NetworkObject != player)
                return true;
        }

        return false;
    }

    private void OnDestroy()
    {
        if (manager == null)
            return;

        manager.OnClientConnectedCallback -= OnClientConnected;
        manager.OnClientDisconnectCallback -= OnClientDisconnected;
    }
}
