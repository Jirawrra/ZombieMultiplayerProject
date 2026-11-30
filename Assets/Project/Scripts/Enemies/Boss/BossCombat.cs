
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
    [SerializeField] private BossAnimation m_Animation;
    [SerializeField] private BossChargeImpact m_ChargeImpact;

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

    [Header("Melee Animation")]
    [SerializeField, Min(0.5f)]
    private float m_MeleeAnimationTimeout = 6f;

    private bool m_HasPendingMelee;

    [Header("Throwable AOE")]
    [SerializeField]
    private NetworkObject m_ProjectilePrefab;

    [SerializeField, Min(0f)]
    private float m_ThrowTriggerRange = 18f;

    [SerializeField, Min(0f)]
    private float m_ThrowCooldown = 8f;

    [Header("Throw Animation")]
    [SerializeField, Min(0.5f)]
    private float m_ThrowAnimationTimeout = 6f;

    private Vector3 m_PendingThrowTarget;
    private bool m_HasPendingThrow;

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

        if (m_Animation == null)
            m_Animation = GetComponentInChildren<BossAnimation>();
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
        m_HasPendingMelee = true;

        Debug.Log("[BossCombat] Melee AOE warning!");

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

        m_Animation?.PlayMelee();

        float elapsed = 0f;

        while (m_IsBusy &&
               elapsed < m_MeleeAnimationTimeout)
        {
            if (m_Blackboard.State == BossState.Dead)
            {
                FinishAttack();
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (m_IsBusy)
        {
            Debug.LogWarning(
                "[BossCombat] Melee animation timed out. Using fallback."
            );

            if (m_HasPendingMelee)
                ReleaseMeleeFromAnimation();

            FinishAttack();
        }
    }

    public void ReleaseMeleeFromAnimation()
    {
        if (!m_IsServer ||
            !m_IsBusy ||
            !m_HasPendingMelee ||
            m_Blackboard == null ||
            m_Blackboard.State == BossState.Dead)
        {
            return;
        }

        m_HasPendingMelee = false;

        DealMeleeDamage();

        m_Blackboard.State = BossState.Recovering;

        Debug.Log("[BossCombat] Melee impact released from animation!");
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

        m_PendingThrowTarget = targetPosition;
        m_HasPendingThrow = true;

        m_Animation?.PlayThrow();

        float elapsed = 0f;

        while (m_IsBusy &&
               elapsed < m_ThrowAnimationTimeout)
        {
            if (m_Blackboard.State == BossState.Dead)
            {
                FinishAttack();
                yield break;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (m_IsBusy)
        {
            Debug.LogWarning(
                "[BossCombat] Throw animation timed out. Using fallback."
            );

            if (m_HasPendingThrow)
                ReleaseThrowFromAnimation();

            FinishAttack();
        }
    }

    public void ReleaseThrowFromAnimation()
    {
        if (!m_IsServer ||
            !m_IsBusy ||
            !m_HasPendingThrow ||
            m_Blackboard == null ||
            m_Blackboard.State == BossState.Dead)
        {
            return;
        }

        if (m_ProjectilePrefab == null)
        {
            Debug.LogWarning(
                "[BossCombat] Cannot release throw: Projectile prefab is missing."
            );

            m_HasPendingThrow = false;
            return;
        }

        m_HasPendingThrow = false;

        Vector3 targetPosition = m_PendingThrowTarget;

        BossProjectile projectileConfig =
            m_ProjectilePrefab.GetComponent<BossProjectile>();

        if (projectileConfig != null && m_Telegraph != null)
        {
            float indicatorDuration =
                projectileConfig.FlightDuration +
                projectileConfig.WarningDuration;

            m_Telegraph.ShowThrowCircleClientRpc(
                targetPosition + Vector3.up * 0.03f,
                projectileConfig.ExplosionRadius,
                indicatorDuration
            );
        }

        SpawnProjectile(targetPosition);

        m_Blackboard.State = BossState.Recovering;

        Debug.Log("[BossCombat] Animation released projectile!");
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
    // ANIMATION COMPLETION
    // =========================================================

    public void FinishAttackFromAnimation()
    {
        if (!m_IsServer ||
            !m_IsBusy ||
            m_Blackboard == null ||
            m_Blackboard.State == BossState.Dead)
        {
            return;
        }

        if (m_HasPendingMelee || m_HasPendingThrow)
        {
            Debug.LogWarning(
                "[BossCombat] Animation finished before attack release event!"
            );

            return;
        }

        Debug.Log("[BossCombat] Attack animation finished!");

        FinishAttack();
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

        IsChargeWindup = true;
        IsChargeRecovery = false;

        m_Blackboard.State = BossState.Attacking;

        Debug.Log("[BossCombat] Boss preparing to charge!");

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

        if (!m_Movement.StartCharge(ChargeTargetPosition))
        {
            FinishAttack();
            yield break;
        }

        m_Blackboard.State = BossState.Charging;

        Debug.Log("[BossCombat] BOSS CHARGING!");

        float elapsed = 0f;

        m_DamagedTargets.Clear();

        if (m_ChargeImpact != null)
            m_ChargeImpact.BeginCharge();

        while (elapsed < m_ChargeDuration)
        {
            if (m_Blackboard.State == BossState.Dead)
            {
                FinishAttack();
                yield break;
            }

            DealChargeDamage();

            if (m_ChargeImpact != null)
                m_ChargeImpact.CheckForImpacts();

            elapsed += Time.deltaTime;

            yield return null;
        }

        if (m_ChargeImpact != null)
            m_ChargeImpact.EndCharge();

        m_Movement.EndCharge();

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
        {
            FinishAttack();
            yield break;
        }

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

        m_HasPendingMelee = false;
        m_HasPendingThrow = false;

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

        if (m_ChargeImpact != null)
            m_ChargeImpact.EndCharge();

        m_HasPendingMelee = false;
        m_HasPendingThrow = false;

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
