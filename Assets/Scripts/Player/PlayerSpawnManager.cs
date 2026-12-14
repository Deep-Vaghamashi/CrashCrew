using UnityEngine;
using Unity.Netcode;

public class PlayerSpawnManager : MonoBehaviour
{
    [SerializeField] private NetworkObject playerPrefab;

    public Transform[] spawnPoints;

    public void SpawnPlayers()
    {
        if (NetworkManager.Singleton == null)
            return;

        if (!NetworkManager.Singleton.IsServer)
            return;

        foreach (ulong clientId in NetworkManager.Singleton.ConnectedClientsIds)
        {
            SpawnPlayer(clientId);
        }
    }

    private void SpawnPlayer(ulong clientId)
    {
        if (NetworkManager.Singleton.ConnectedClients.TryGetValue(
                clientId, out NetworkClient client))
        {
            if (client.PlayerObject != null)
                return;
        }

        int spawnIndex =
            (int)(clientId % (ulong)spawnPoints.Length);

        NetworkObject newPlayer =
            Instantiate(
                playerPrefab,
                spawnPoints[spawnIndex].position,
                spawnPoints[spawnIndex].rotation
            );

        newPlayer.SpawnAsPlayerObject(clientId, true);
    }
}