
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class BossChargeImpact : NetworkBehaviour
{
    [Header("Detection")]
    [SerializeField, Min(0.1f)]
    private float m_ImpactRadius = 1.5f;

    [SerializeField]
    private LayerMask m_ZombieLayers = ~0;

    [SerializeField]
    private Vector3 m_ImpactCenterOffset = new Vector3(0f, 0.5f, 0f);

    [Header("Knockback")]
    [SerializeField, Min(0f)]
    private float m_KnockbackForce = 8f;

    [SerializeField, Min(0.01f)]
    private float m_KnockbackDuration = 0.3f;

    private readonly HashSet<ZombieKnockback> m_HitZombies = new();

    private readonly Collider[] m_HitBuffer = new Collider[32];

    private bool m_IsActive;

    public void BeginCharge()
    {
        if (!IsServer)
            return;

        m_HitZombies.Clear();
        m_IsActive = true;
    }

    public void CheckForImpacts()
    {
        if (!IsServer || !m_IsActive)
            return;

        Vector3 impactCenter =
            transform.position + m_ImpactCenterOffset;

        int hitCount = Physics.OverlapSphereNonAlloc(
            impactCenter,
            m_ImpactRadius,
            m_HitBuffer,
            m_ZombieLayers,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = m_HitBuffer[i];

            if (hitCollider == null)
                continue;

            ZombieKnockback zombie =
                hitCollider.GetComponentInParent<ZombieKnockback>();

            if (zombie == null ||
                !zombie.IsSpawned ||
                !m_HitZombies.Add(zombie))
            {
                continue;
            }

            Vector3 knockbackDirection =
                zombie.transform.position - transform.position;

            knockbackDirection.y = 0f;

            if (knockbackDirection.sqrMagnitude <= 0.001f)
                knockbackDirection = transform.forward;

            knockbackDirection.Normalize();

            zombie.ApplyKnockback(
                knockbackDirection,
                m_KnockbackForce,
                m_KnockbackDuration,
                null
            );
        }
    }

    public void EndCharge()
    {
        if (!IsServer)
            return;

        m_IsActive = false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position + m_ImpactCenterOffset,
            m_ImpactRadius
        );
    }
}
