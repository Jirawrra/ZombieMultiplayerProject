
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(BossBlackboard))]
public class BossCombat : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private BossBlackboard m_Blackboard;
    [SerializeField] private BossMovement m_Movement;
    [SerializeField] private Transform m_ProjectileSpawnPoint;
    [SerializeField] private BossAttackTelegraph m_Telegraph;

    [Header("Melee AOE")]
    [SerializeField, Min(0f)]
    private float m_AttackTriggerRange = 7f;

    [SerializeField, Min(0f)]
    private float m_AoeRadius = 5f;

    [SerializeField, Min(0)]
    private int m_AttackDamage = 35;

    [SerializeField, Min(0f)]
    private float m_WarningDuration = 1.2f;

    [SerializeField, Min(0f)]
    private float m_AttackCooldown = 6f;

    [SerializeField, Min(0f)]
    private float m_RecoveryDuration = 2f;

    [Header("Throwable AOE")]
    [SerializeField]
    private NetworkObject m_ProjectilePrefab;

    [SerializeField, Min(0f)]
    private float m_ThrowTriggerRange = 18f;

    [SerializeField, Min(0f)]
    private float m_ThrowCooldown = 8f;

    [SerializeField, Min(0f)]
    private float m_ThrowWindup = 0.5f;

    [SerializeField, Min(0f)]
    private float m_ThrowRecovery = 1f;

    [Header("Charge Attack")]
    [SerializeField, Min(0f)]
    private float m_ChargeTriggerRange = 14f;

    [SerializeField, Min(0f)]
    private float m_ChargeCooldown = 10f;

    [SerializeField, Min(0f)]
    private float m_ChargeWindup = 0.8f;

    [SerializeField, Min(0f)]
    private float m_ChargeDuration = 1.5f;

    [SerializeField, Min(0f)]
    private float m_ChargeRecovery = 2f;

    [SerializeField, Min(0)]
    private int m_ChargeDamage = 50;

    [SerializeField, Min(0f)]
    private float m_ChargeHitRadius = 1.5f;

    [Header("Charge Impact")]
    [SerializeField]
    private BossChargeImpact m_ChargeImpact;

    [Header("Blocking")]
    [SerializeField, Range(0f, 1f)]
    private float m_BlockChance = 0.3f;

    [SerializeField, Min(0f)]
    private float m_BlockDuration = 2f;

    [SerializeField, Min(0f)]
    private float m_BlockCooldown = 5f;

    [Header("Target Detection")]
    [SerializeField]
    private LayerMask m_TargetLayers = ~0;

    [SerializeField]
    private Vector3 m_AoeCenterOffset = new Vector3(0f, 0.5f, 0f);

    private readonly HashSet<IDamageable> m_DamagedTargets = new();

    private Coroutine m_AttackRoutine;

    private float m_NextMeleeTime;
    private float m_NextThrowTime;
    private float m_NextBlockTime;
    private float m_NextChargeTime;

    private bool m_IsServer;
    private bool m_IsBusy;

    // Public read-only information.
    public float AttackTriggerRange => m_AttackTriggerRange;
    public float AttackAoeRadius => m_AoeRadius;
    public float ChargeTriggerRange => m_ChargeTriggerRange;
    public float ChargeHitRadius => m_ChargeHitRadius;
    public float ThrowTriggerRange => m_ThrowTriggerRange;

    public bool IsBusy => m_IsBusy;

    public bool CanUseMelee =>
        Time.time >= m_NextMeleeTime;

    public bool CanUseThrow =>
        Time.time >= m_NextThrowTime &&
        m_ProjectilePrefab != null;

    public bool CanUseCharge =>
        Time.time >= m_NextChargeTime;

    // Charge debug information.
    public bool IsChargeWindup { get; private set; }
    public bool IsChargeRecovery { get; private set; }

    public float ChargeCooldownRemaining =>
        Mathf.Max(0f, m_NextChargeTime - Time.time);

    public Vector3 ChargeTargetPosition { get; private set; }

    private void Awake()
    {
        if (m_Blackboard == null)
            m_Blackboard = GetComponent<BossBlackboard>();

        if (m_Movement == null)
            m_Movement = GetComponent<BossMovement>();
        if (m_Telegraph == null)
            m_Telegraph = GetComponent<BossAttackTelegraph>();
        if (m_ChargeImpact == null)
            m_ChargeImpact = GetComponent<BossChargeImpact>();
    }

    public void InitializeServer(bool isServer)
    {
        m_IsServer = isServer;
    }

    // =========================================================
    // MELEE ATTACK
    // =========================================================

    public bool TryStartMeleeAttack()
    {
        if (!m_IsServer || m_IsBusy || !CanUseMelee)
            return false;

        if (m_Blackboard == null ||
            m_Blackboard.State == BossState.Dead)
            return false;

        m_NextMeleeTime = Time.time + m_AttackCooldown;

        m_AttackRoutine = StartCoroutine(MeleeAttackRoutine());

        return true;
    }

    private IEnumerator MeleeAttackRoutine()
    {
        m_IsBusy = true;
        m_Blackboard.State = BossState.Attacking;

        Debug.Log("[BossCombat] Melee AOE warning!");

        // Display the AOE indicator on all clients.
        if (m_Telegraph != null)
        {
            Vector3 indicatorPosition = transform.position +
                new Vector3(
                    m_AoeCenterOffset.x,
                    0.03f,
                    m_AoeCenterOffset.z
                );

            m_Telegraph.ShowMeleeCircleClientRpc(
                indicatorPosition,
                m_AoeRadius,
                m_WarningDuration
            );
        }

        yield return new WaitForSeconds(m_WarningDuration);

        if (m_Blackboard.State == BossState.Dead)
        {
            FinishAttack();
            yield break;
        }

        DealMeleeDamage();

        m_Blackboard.State = BossState.Recovering;

        yield return new WaitForSeconds(m_RecoveryDuration);

        FinishAttack();
    }

    private void DealMeleeDamage()
    {
        Vector3 attackCenter =
            transform.position + m_AoeCenterOffset;

        Collider[] hitColliders = Physics.OverlapSphere(
            attackCenter,
            m_AoeRadius,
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

            damageable.TakeDamage(m_AttackDamage);
        }

        Debug.Log(
            $"[BossCombat] Melee hit {m_DamagedTargets.Count} player(s)."
        );
    }

    // =========================================================
    // THROWABLE AOE
    // =========================================================

    public bool TryStartThrowAttack(Vector3 targetPosition)
    {
        if (!m_IsServer || m_IsBusy || !CanUseThrow)
            return false;

        if (m_Blackboard == null ||
            m_Blackboard.State == BossState.Dead)
            return false;

        m_NextThrowTime = Time.time + m_ThrowCooldown;

        m_AttackRoutine = StartCoroutine(
            ThrowAttackRoutine(targetPosition)
        );

        return true;
    }

    private IEnumerator ThrowAttackRoutine(Vector3 targetPosition)
    {
        m_IsBusy = true;
        m_Blackboard.State = BossState.Attacking;

        Debug.Log("[BossCombat] Preparing explosive throw!");

        yield return new WaitForSeconds(m_ThrowWindup);

        if (m_Blackboard.State == BossState.Dead)
        {
            FinishAttack();
            yield break;
        }

        // Read the actual projectile configuration.
        BossProjectile projectileConfig =
            m_ProjectilePrefab.GetComponent<BossProjectile>();

        if (projectileConfig != null && m_Telegraph != null)
        {
            float indicatorDuration =
                projectileConfig.FlightDuration +
                projectileConfig.WarningDuration;

            Vector3 indicatorPosition =
                targetPosition + Vector3.up * 0.03f;

            m_Telegraph.ShowThrowCircleClientRpc(
                indicatorPosition,
                projectileConfig.ExplosionRadius,
                indicatorDuration
            );
        }

        SpawnProjectile(targetPosition);

        m_Blackboard.State = BossState.Recovering;

        yield return new WaitForSeconds(m_ThrowRecovery);

        FinishAttack();
    }

    private void SpawnProjectile(Vector3 targetPosition)
    {
        if (!m_IsServer || m_ProjectilePrefab == null)
            return;

        Vector3 spawnPosition = m_ProjectileSpawnPoint != null
            ? m_ProjectileSpawnPoint.position
            : transform.position + Vector3.up * 1.5f;

        NetworkObject projectile = Instantiate(
            m_ProjectilePrefab,
            spawnPosition,
            Quaternion.identity
        );

        projectile.Spawn();

        BossProjectile bossProjectile =
            projectile.GetComponent<BossProjectile>();

        if (bossProjectile == null)
        {
            Debug.LogError(
                "[BossCombat] Projectile prefab is missing BossProjectile."
            );

            projectile.Despawn(true);
            return;
        }

        bossProjectile.LaunchServer(targetPosition);

        Debug.Log("[BossCombat] Explosive projectile launched!");
    }

    // =========================================================
    // CHARGE ATTACK
    // =========================================================

    public bool TryStartCharge(Vector3 targetPosition)
    {
        if (!m_IsServer || m_IsBusy || !CanUseCharge)
            return false;

        if (m_Blackboard == null ||
            m_Blackboard.State == BossState.Dead ||
            m_Blackboard.State == BossState.Summoning)
        {
            return false;
        }

        if (m_Movement == null)
            return false;

        m_NextChargeTime = Time.time + m_ChargeCooldown;

        ChargeTargetPosition = targetPosition;

        m_AttackRoutine = StartCoroutine(ChargeRoutine());

        return true;
    }


    private IEnumerator ChargeRoutine()
    {
        m_IsBusy = true;

        // PHASE 1: WINDUP
        IsChargeWindup = true;
        IsChargeRecovery = false;

        m_Blackboard.State = BossState.Attacking;

        Debug.Log("[BossCombat] Boss preparing to charge!");

        // Show charge warning to all players.
        if (m_Telegraph != null)
        {
            Vector3 startPosition = transform.position;
            Vector3 targetPosition = ChargeTargetPosition;

            float chargeWidth = m_ChargeHitRadius * 2f;

            m_Telegraph.ShowChargeIndicatorClientRpc(
                startPosition,
                targetPosition,
                chargeWidth,
                m_ChargeWindup
            );
        }

        yield return new WaitForSeconds(m_ChargeWindup);

        if (m_Blackboard.State == BossState.Dead)
        {
            FinishAttack();
            yield break;
        }

        // PHASE 2: CHARGE
        if (!m_Movement.StartCharge(ChargeTargetPosition))
        {
            FinishAttack();
            yield break;
        }

        m_Blackboard.State = BossState.Charging;

        Debug.Log("[BossCombat] BOSS CHARGING!");

        float elapsed = 0f;

        m_DamagedTargets.Clear();

        // Start zombie impact detection.
        if (m_ChargeImpact != null)
            m_ChargeImpact.BeginCharge();

        while (elapsed < m_ChargeDuration)
        {
            if (m_Blackboard.State == BossState.Dead)
            {
                FinishAttack();
                yield break;
            }

            // Damage players.
            DealChargeDamage();

            // Knock zombies away.
            if (m_ChargeImpact != null)
                m_ChargeImpact.CheckForImpacts();

            elapsed += Time.deltaTime;

            yield return null;
        }

        // Stop zombie impact detection.
        if (m_ChargeImpact != null)
            m_ChargeImpact.EndCharge();

        m_Movement.EndCharge();

        // PHASE 3: RECOVERY
        IsChargeRecovery = true;
        m_Blackboard.State = BossState.Recovering;

        Debug.Log("[BossCombat] Charge finished. Boss recovering!");

        yield return new WaitForSeconds(m_ChargeRecovery);

        FinishAttack();
    }

    private void DealChargeDamage()
    {
        Vector3 hitCenter =
            transform.position + m_AoeCenterOffset;

        Collider[] hitColliders = Physics.OverlapSphere(
            hitCenter,
            m_ChargeHitRadius,
            m_TargetLayers,
            QueryTriggerInteraction.Ignore
        );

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

            damageable.TakeDamage(m_ChargeDamage);

            Debug.Log("[BossCombat] Charge hit a player!");
        }
    }

    // =========================================================
    // BLOCKING
    // =========================================================

    public bool TryStartBlock()
    {
        if (!m_IsServer || m_IsBusy)
            return false;

        if (m_Blackboard == null ||
            m_Blackboard.State == BossState.Dead ||
            m_Blackboard.State == BossState.Summoning ||
            m_Blackboard.State == BossState.Attacking ||
            m_Blackboard.State == BossState.Recovering ||
            m_Blackboard.State == BossState.Blocking ||
            m_Blackboard.State == BossState.Charging)
        {
            return false;
        }

        if (Time.time < m_NextBlockTime)
            return false;

        if (Random.value > m_BlockChance)
            return false;

        m_NextBlockTime = Time.time + m_BlockCooldown;

        m_AttackRoutine = StartCoroutine(BlockRoutine());

        return true;
    }

    private IEnumerator BlockRoutine()
    {
        m_IsBusy = true;
        m_Blackboard.State = BossState.Blocking;

        Debug.Log("[BossCombat] Boss is blocking!");

        yield return new WaitForSeconds(m_BlockDuration);

        if (m_Blackboard.State == BossState.Dead)
            yield break;

        FinishAttack();

        Debug.Log("[BossCombat] Boss stopped blocking.");
    }

    // =========================================================
    // SHARED ATTACK CLEANUP
    // =========================================================

    private void FinishAttack()
    {
        if (m_Movement != null)
            m_Movement.EndCharge();

        IsChargeWindup = false;
        IsChargeRecovery = false;

        if (m_ChargeImpact != null)
            m_ChargeImpact.EndCharge();

        m_IsBusy = false;
        m_AttackRoutine = null;

        if (m_Blackboard != null &&
            m_Blackboard.State != BossState.Dead)
        {
            m_Blackboard.State = BossState.Idle;
        }
    }

    private void OnDisable()
    {
        if (m_AttackRoutine != null)
        {
            StopCoroutine(m_AttackRoutine);
            m_AttackRoutine = null;
        }

        if (m_Movement != null)
            m_Movement.EndCharge();

        IsChargeWindup = false;
        IsChargeRecovery = false;
        m_IsBusy = false;
    }

    // =========================================================
    // DEBUG GIZMOS
    // =========================================================

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;

        Gizmos.DrawWireSphere(
            transform.position + m_AoeCenterOffset,
            m_AoeRadius
        );

        Gizmos.color = Color.red;

        Gizmos.DrawWireSphere(
            transform.position,
            m_AttackTriggerRange
        );

        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            transform.position,
            m_ThrowTriggerRange
        );

        Gizmos.color = Color.cyan;

        Gizmos.DrawWireSphere(
            transform.position,
            m_ChargeTriggerRange
        );

        Gizmos.color = Color.orange;

        Gizmos.DrawWireSphere(
            transform.position + m_AoeCenterOffset,
            m_ChargeHitRadius
        );
    }
}
