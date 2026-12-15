using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

public class PlayerSpawnManager : MonoBehaviour
{
    [SerializeField] private NetworkObject playerPrefab;
    public Transform[] spawnPoints;

    private List<Transform> ValidPoints()
    {
        var points = new List<Transform>();
        if (spawnPoints == null) return points;
        foreach (Transform point in spawnPoints)
        {
            if (point == null || points.Contains(point)) continue;
            bool overlaps = false;
            foreach (Transform existing in points)
                if ((point.position - existing.position).sqrMagnitude < 25f) { overlaps = true; break; }
            if (!overlaps) points.Add(point);
        }
        return points;
    }

    public int SpawnCapacity => ValidPoints().Count;

    // Retain the public method name from Day 9 for compatibility.
    public void SpawnPlayers() => TrySpawnPlayers();

    // Called once per round by the server after scene synchronization.
    public bool TrySpawnPlayers()
    {
        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null || !manager.IsServer || !manager.IsListening || playerPrefab == null) return false;
        var ids = new List<ulong>(manager.ConnectedClientsIds);
        ids.Sort();
        var points = ValidPoints();
        if (ids.Count > points.Count) return false;

        // Validate all existing player objects before changing any of them.
        foreach (ulong id in ids)
        {
            NetworkObject existing = manager.ConnectedClients[id].PlayerObject;
            if (existing != null && existing.IsSpawned && existing.GetComponent<PlayerCarController>() == null)
                return false;
        }

        for (int i = 0; i < ids.Count; i++)
        {
            ulong id = ids[i];
            Transform point = points[i];
            NetworkObject player = manager.ConnectedClients[id].PlayerObject;
            if (player == null || !player.IsSpawned)
            {
                player = Instantiate(playerPrefab, point.position, point.rotation);
                player.SpawnAsPlayerObject(id, true);
            }
            else
            {
                // Safety for automatic player creation: never create a duplicate.
                if (player.TryGetComponent<Rigidbody>(out var rb))
                {
                    if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                    rb.position = point.position;
                    rb.rotation = point.rotation;
                }
                if (player.TryGetComponent<NetworkTransform>(out var nt))
                    nt.Teleport(point.position, point.rotation, player.transform.localScale);
                else player.transform.SetPositionAndRotation(point.position, point.rotation);
            }
            if (player.TryGetComponent<PlayerHealth>(out var health)) health.ResetHealth();
            Physics.SyncTransforms();
        }
        return true;
    }
}
