using UnityEngine;
using Unity.Netcode;

// Keep this component on PlayerCar: Day 9 collision and health code calls it.
public class PlayerScore : NetworkBehaviour
{
    private MatchScoreManager scoreManager;

    private MatchScoreManager GetScoreManager()
    {
        if (scoreManager == null)
            scoreManager = FindFirstObjectByType<MatchScoreManager>();
        return scoreManager;
    }

    public override void OnNetworkSpawn()
    {
        if (!IsServer) return;
        var manager = GetScoreManager();
        if (manager != null && manager.IsSpawned)
            manager.RegisterPlayer(OwnerClientId); // Never resets an existing score.
    }

    public void AddScore(int amount)
    {
        if (!IsSpawned || !IsServer) return;
        var manager = GetScoreManager();
        if (manager == null || !manager.IsSpawned)
        {
            Debug.LogError("CrashCrew: MatchScoreManager is missing or not spawned on the Arena GameManager.", this);
            return;
        }
        manager.AddScore(OwnerClientId, amount);
    }

    public void ResetScore()
    {
        if (!IsSpawned || !IsServer) return;
        var manager = GetScoreManager();
        if (manager != null && manager.IsSpawned)
            manager.ResetScore(OwnerClientId);
    }
}
