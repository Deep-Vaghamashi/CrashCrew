using UnityEngine;
using Unity.Netcode;

public class PlayerHealth : NetworkBehaviour
{
    [SerializeField] private float maxHealth = 100f;
    public NetworkVariable<float> CurrentHealth = new NetworkVariable<float>(
        100f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    public override void OnNetworkSpawn()
    {
        if (IsServer) CurrentHealth.Value = maxHealth;
    }

    // Returns true only if damage was actually applied.
    public bool TakeDamage(float damage, PlayerScore attackerScore)
    {
        if (!IsSpawned || !IsServer || damage <= 0f ||
            float.IsNaN(damage) || float.IsInfinity(damage) || CurrentHealth.Value <= 0f)
            return false;
        CurrentHealth.Value = Mathf.Max(0f, CurrentHealth.Value - damage);
        if (CurrentHealth.Value <= 0f)
        {
            if (attackerScore != null && attackerScore.IsSpawned) attackerScore.AddScore(100);
            DestroyPlayer();
        }
        return true;
    }

    private void DestroyPlayer()
    {
        NetworkObject networkObject = GetComponent<NetworkObject>();
        if (networkObject == null || !networkObject.IsSpawned) return;
        ulong clientId = OwnerClientId;
        var respawnManager = FindFirstObjectByType<PlayerRespawnManager>();
        networkObject.Despawn();
        if (respawnManager != null) respawnManager.RequestRespawn(clientId);
    }

    public void ResetHealth()
    {
        if (IsSpawned && IsServer) CurrentHealth.Value = maxHealth;
    }

    private void OnGUI()
    {
        if (!IsSpawned || !IsOwner) return;
        GUI.Label(new Rect(20, 140, 300, 30), "Health: " + Mathf.CeilToInt(CurrentHealth.Value));
    }
}
