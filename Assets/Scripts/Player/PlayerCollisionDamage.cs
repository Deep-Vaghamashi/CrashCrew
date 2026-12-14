using UnityEngine;
using Unity.Netcode;

[RequireComponent(typeof(PlayerCarController), typeof(PlayerHealth))]
public class PlayerCollisionDamage : NetworkBehaviour
{
    [SerializeField] private float minimumImpactSpeed = 3f;
    [SerializeField] private float heavyCrashSpeed = 8f;
    [SerializeField] private float damageMultiplier = 5f;
    private PlayerCarController controller;
    private GameManager gameManager;

    private void Awake() => controller = GetComponent<PlayerCarController>();

    private void OnCollisionEnter(Collision collision)
    {
        if (!IsSpawned || !IsServer) return;
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (gameManager == null || !gameManager.IsSpawned ||
            gameManager.CurrentState.Value != GameManager.MatchState.Playing) return;

        var other = collision.collider.GetComponentInParent<PlayerCollisionDamage>();
        // Both cars get callbacks. Resolve only the lower-ID callback.
        if (other == null || other == this || !other.IsSpawned ||
            NetworkObjectId >= other.NetworkObjectId || collision.contactCount == 0) return;

        Vector3 normal = collision.GetContact(0).normal;
        normal.y = 0f;
        if (normal.sqrMagnitude < 0.001f) return;
        normal.Normalize();
        if (Vector3.Dot(normal, transform.position - other.transform.position) < 0f)
            normal = -normal;
        float impactSpeed = Mathf.Abs(Vector3.Dot(collision.relativeVelocity, normal));
        if (impactSpeed <= minimumImpactSpeed) return;

        float thisApproach = Mathf.Max(0f, Vector3.Dot(controller.PreImpactVelocity, -normal));
        float otherApproach = Mathf.Max(0f, Vector3.Dot(other.controller.PreImpactVelocity, normal));
        if (Mathf.Max(thisApproach, otherApproach) <= 0f) return;

        // Prototype policy: one attacker per collision. Exact ties favor lower object ID.
        var attacker = thisApproach >= otherApproach ? this : other;
        var victim = attacker == this ? other : this;
        var victimHealth = victim.GetComponent<PlayerHealth>();
        var attackerHealth = attacker.GetComponent<PlayerHealth>();
        var attackerScore = attacker.GetComponent<PlayerScore>();
        if (victimHealth == null || attackerHealth == null ||
            attackerHealth.CurrentHealth.Value <= 0f) return;

        float damage = (impactSpeed - minimumImpactSpeed) * damageMultiplier;
        if (!victimHealth.TakeDamage(damage, attackerScore)) return;
        if (attackerScore != null && attackerScore.IsSpawned)
        {
            attackerScore.AddScore(10);
            if (impactSpeed >= heavyCrashSpeed) attackerScore.AddScore(25);
        }
    }
}
