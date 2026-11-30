
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class BossProjectile : NetworkBehaviour
{
    [Header("Projectile")]
    [SerializeField, Min(0.1f)]
    private float m_FlightDuration = 1.2f;

    [SerializeField, Min(0f)]
    private float m_ArcHeight = 4f;

    [Header("Explosion")]
    [SerializeField, Min(0f)]
    private float m_ExplosionRadius = 4f;

    [SerializeField, Min(0)]
    private int m_ExplosionDamage = 50;

    [SerializeField, Min(0f)]
    private float m_WarningDuration = 1f;

    [SerializeField]
    private LayerMask m_TargetLayers = ~0;

    [Header("Visual Effects")]
    [SerializeField]
    private GameObject m_WarningEffectPrefab;

    [SerializeField]
    private GameObject m_ExplosionEffectPrefab;

    private readonly HashSet<IDamageable> m_DamagedTargets = new();

    private bool m_HasLaunched;
    public float FlightDuration => m_FlightDuration;
    public float WarningDuration => m_WarningDuration;
    public float ExplosionRadius => m_ExplosionRadius;

    public void LaunchServer(Vector3 targetPosition)
    {
        if (!IsServer || m_HasLaunched)
            return;

        m_HasLaunched = true;

        StartCoroutine(ProjectileRoutine(targetPosition));
    }

    private IEnumerator ProjectileRoutine(Vector3 targetPosition)
    {
        Vector3 startPosition = transform.position;

        float elapsed = 0f;

        // Projectile flight.
        while (elapsed < m_FlightDuration)
        {
            elapsed += Time.deltaTime;

            float progress = Mathf.Clamp01(
                elapsed / m_FlightDuration
            );

            Vector3 position = Vector3.Lerp(
                startPosition,
                targetPosition,
                progress
            );

            float arc = Mathf.Sin(progress * Mathf.PI) * m_ArcHeight;

            position.y += arc;

            transform.position = position;

            yield return null;
        }

        transform.position = targetPosition;

        // Show the danger zone to every player.
        ShowWarningClientRpc(targetPosition);

        yield return new WaitForSeconds(m_WarningDuration);

        if (!IsSpawned)
            yield break;

        Explode();

        ShowExplosionClientRpc(targetPosition);

        NetworkObject.Despawn(true);
    }

    private void Explode()
    {
        Vector3 explosionCenter = transform.position;

        Collider[] hitColliders = Physics.OverlapSphere(
            explosionCenter,
            m_ExplosionRadius,
            m_TargetLayers,
            QueryTriggerInteraction.Ignore
        );

        m_DamagedTargets.Clear();

        foreach (Collider hitCollider in hitColliders)
        {
            NetworkObject targetNetworkObject =
                hitCollider.GetComponentInParent<NetworkObject>();

            if (targetNetworkObject == null ||
                !targetNetworkObject.IsSpawned ||
                !targetNetworkObject.IsPlayerObject)
            {
                continue;
            }

            IDamageable damageable =
                hitCollider.GetComponentInParent<IDamageable>();

            if (damageable == null ||
                !m_DamagedTargets.Add(damageable))
            {
                continue;
            }

            damageable.TakeDamage(m_ExplosionDamage);
        }

        Debug.Log(
            $"[BossProjectile] Explosion hit " +
            $"{m_DamagedTargets.Count} player(s)."
        );
    }

    [ClientRpc]
    private void ShowWarningClientRpc(Vector3 position)
    {
        if (m_WarningEffectPrefab == null)
            return;

        GameObject warning = Instantiate(
            m_WarningEffectPrefab,
            position,
            Quaternion.identity
        );

        Destroy(warning, m_WarningDuration + 0.2f);
    }

    [ClientRpc]
    private void ShowExplosionClientRpc(Vector3 position)
    {
        if (m_ExplosionEffectPrefab == null)
            return;

        GameObject explosion = Instantiate(
            m_ExplosionEffectPrefab,
            position,
            Quaternion.identity
        );

        Destroy(explosion, 3f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;

        Gizmos.DrawWireSphere(
            transform.position,
            m_ExplosionRadius
        );
    }
}
