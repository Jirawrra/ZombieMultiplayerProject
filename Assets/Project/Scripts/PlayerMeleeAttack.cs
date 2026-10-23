
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMeleeAttack : NetworkBehaviour
{
    [Header("Visual References")]
    [SerializeField] private Animator m_KnifeAnimator;
    [SerializeField] private GameObject m_KnifeVisual;
    [SerializeField] private GameObject m_WeaponVisual;

    [Header("Attack Settings")]
    [SerializeField] private float m_AttackDuration = 0.4f;
    [SerializeField] private float m_AttackCooldown = 0.6f;

    [Header("Melee Hit Detection")]
    [SerializeField] private int m_Damage = 25;
    [SerializeField] private float m_AttackRange = 1.5f;
    [SerializeField] private float m_AttackRadius = 0.8f;
    [SerializeField] private float m_AttackHeight = 0.8f;
    [SerializeField] private LayerMask m_TargetLayers;

    [Header("Melee Knockback")]
    [SerializeField] private float m_KnockbackForce = 3f;
    [SerializeField] private float m_KnockbackDuration = 0.15f;

    private bool m_IsAttacking;
    private float m_NextLocalAttackTime;
    private float m_NextServerAttackTime;

    private void Update()
    {
        // Only the owning player reads their local keyboard.
        if (!IsOwner)
            return;

        if (Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            TryAttack();
        }
    }

    private void TryAttack()
    {
        if (m_IsAttacking)
            return;

        if (Time.time < m_NextLocalAttackTime)
            return;

        m_NextLocalAttackTime = Time.time + m_AttackCooldown;

        StartCoroutine(PerformAttack());

        // Ask the server to validate and perform the attack.
        RequestMeleeAttackRpc();
    }

    private IEnumerator PerformAttack()
    {
        m_IsAttacking = true;

        if (m_WeaponVisual != null)
            m_WeaponVisual.SetActive(false);

        if (m_KnifeVisual != null)
            m_KnifeVisual.SetActive(true);

        if (m_KnifeAnimator != null)
        {
            m_KnifeAnimator.ResetTrigger("Swing");
            m_KnifeAnimator.SetTrigger("Swing");
        }

        yield return new WaitForSeconds(m_AttackDuration);

        if (m_KnifeVisual != null)
            m_KnifeVisual.SetActive(false);

        if (m_WeaponVisual != null)
            m_WeaponVisual.SetActive(true);

        m_IsAttacking = false;
    }

    [Rpc(SendTo.Server)]
    private void RequestMeleeAttackRpc(RpcParams rpcParams = default)
    {
        // Reject requests from clients that do not own this player.
        if (rpcParams.Receive.SenderClientId != OwnerClientId)
            return;

        // Independently enforce the cooldown on the server.
        if (Time.time < m_NextServerAttackTime)
            return;

        m_NextServerAttackTime = Time.time + m_AttackCooldown;

        // Tell all clients to play the attack animation.
        PlayMeleeAnimationRpc();

        PerformServerHitCheck();
    }


    private void PerformServerHitCheck()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
            return;

        forward.Normalize();

        Vector3 center =
            transform.position +
            Vector3.up * m_AttackHeight +
            forward * (m_AttackRange * 0.5f);

        Collider[] hits = Physics.OverlapSphere(
            center,
            m_AttackRadius,
            m_TargetLayers,
            QueryTriggerInteraction.Ignore
        );

        HashSet<IDamageable> damagedTargets = new();

        foreach (Collider hit in hits)
        {
            IDamageable target =
                hit.GetComponentInParent<IDamageable>();

            if (target == null || !damagedTargets.Add(target))
                continue;

            // Resolve the actual target object.
            Component targetComponent = target as Component;

            if (targetComponent == null)
                continue;

            // Ignore targets that are not network-spawned zombies.
            NetworkObject targetNetworkObject =
                targetComponent.GetComponentInParent<NetworkObject>();

            if (targetNetworkObject == null ||
                !targetNetworkObject.IsSpawned)
            {
                continue;
            }

            // Apply knockback before damage, as requested in your
            // existing combat design.
            IKnockbackReceiver knockback =
                targetComponent.GetComponentInParent<IKnockbackReceiver>();

            if (knockback != null)
            {
                Vector3 knockbackDirection =
                    targetComponent.transform.position - transform.position;

                knockbackDirection.y = 0f;

                if (knockbackDirection.sqrMagnitude > 0.001f)
                {
                    knockback.ApplyKnockback(
                        knockbackDirection.normalized,
                        m_KnockbackForce,
                        m_KnockbackDuration,
                        null
                    );
                }
            }

            // Damage is still handled by your existing damage system.
            target.TakeDamage(m_Damage);
        }
    }



    private void OnDrawGizmosSelected()
    {
        Vector3 forward = transform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;

        forward.Normalize();

        Vector3 center =
            transform.position +
            Vector3.up * m_AttackHeight +
            forward * (m_AttackRange * 0.5f);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(center, m_AttackRadius);
    }


    [Rpc(SendTo.ClientsAndHost)]
    private void PlayMeleeAnimationRpc(
        RpcParams rpcParams = default)
    {
        // The attacking owner already plays their animation locally.
        if (IsOwner)
            return;

        StartCoroutine(PlayRemoteMeleeAnimation());
    }

    private IEnumerator PlayRemoteMeleeAnimation()
    {
        if (m_WeaponVisual != null)
            m_WeaponVisual.SetActive(false);

        if (m_KnifeVisual != null)
            m_KnifeVisual.SetActive(true);

        if (m_KnifeAnimator != null)
        {
            m_KnifeAnimator.ResetTrigger("Swing");
            m_KnifeAnimator.SetTrigger("Swing");
        }

        yield return new WaitForSeconds(m_AttackDuration);

        if (m_KnifeVisual != null)
            m_KnifeVisual.SetActive(false);

        if (m_WeaponVisual != null)
            m_WeaponVisual.SetActive(true);
    }

}
