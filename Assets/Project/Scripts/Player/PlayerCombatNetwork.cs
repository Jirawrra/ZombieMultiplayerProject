
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(PlayerHealth))]
public class PlayerCombatNetwork : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWeaponManager m_WeaponManager;
    [SerializeField] private PlayerShooting m_PlayerShooting;
    [SerializeField] private NetworkPlayerMovement m_PlayerMovement;

    [Header("Shooting")]
    [SerializeField, Min(0f)] private float m_ShootHeight = 0.8f;

    [Header("Network Aiming")]
    [SerializeField, Min(1f)]
    private float m_AimSendRate = 30f;

    [SerializeField, Min(0f)]
    private float m_MinAimAngle = 1.5f;

    private PlayerHealth m_PlayerHealth;

    private float m_NextAimSendTime;
    private Vector3 m_LastSentAimDirection;
    private bool m_HasSentAimDirection;

    private float m_NextServerFireTime;

    private void Awake()
    {
        m_PlayerHealth = GetComponent<PlayerHealth>();

        if (m_WeaponManager == null)
            m_WeaponManager = GetComponent<PlayerWeaponManager>();

        if (m_PlayerShooting == null)
            m_PlayerShooting = GetComponent<PlayerShooting>();

        if (m_PlayerMovement == null)
            m_PlayerMovement = GetComponent<NetworkPlayerMovement>();
    }

    #region Aiming

    public void SendAimDirection(Vector3 aimDirection)
    {
        if (!IsOwner || !IsSpawned || IsPlayerDead)
            return;

        aimDirection.y = 0f;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        aimDirection.Normalize();

        if (Time.time < m_NextAimSendTime)
            return;

        if (m_HasSentAimDirection)
        {
            float angleDifference = Vector3.Angle(
                m_LastSentAimDirection,
                aimDirection
            );

            if (angleDifference < m_MinAimAngle)
                return;
        }

        m_LastSentAimDirection = aimDirection;
        m_HasSentAimDirection = true;

        m_NextAimSendTime =
            Time.time + (1f / m_AimSendRate);

        SubmitAimDirectionRpc(aimDirection);
    }

    [Rpc(SendTo.Server, Delivery = RpcDelivery.Unreliable)]
    private void SubmitAimDirectionRpc(
        Vector3 aimDirection,
        RpcParams rpcParams = default)
    {
        if (!IsServer ||
            IsPlayerDead ||
            rpcParams.Receive.SenderClientId != OwnerClientId)
        {
            return;
        }

        aimDirection.y = 0f;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        transform.rotation = Quaternion.LookRotation(
            aimDirection.normalized
        );
    }

    #endregion

    #region Shooting Request

    public void RequestShoot(Vector3 aimDirection)
    {
        if (!IsOwner ||
            !IsSpawned ||
            IsPlayerDead ||
            aimDirection.sqrMagnitude < 0.001f)
        {
            return;
        }

        ShootServerRpc(aimDirection.normalized);
    }

    #endregion

    #region Server Shooting

    [Rpc(SendTo.Server)]
    private void ShootServerRpc(
        Vector3 aimDirection,
        RpcParams rpcParams = default)
    {
        if (!IsServer ||
            IsPlayerDead ||
            m_WeaponManager == null)
        {
            return;
        }

        ulong attackerClientId =
            rpcParams.Receive.SenderClientId;

        if (attackerClientId != OwnerClientId)
            return;

        WeaponData weaponData =
            m_WeaponManager.EquippedWeaponData;

        if (weaponData == null || weaponData.FireRate <= 0f)
            return;

        if (Time.time < m_NextServerFireTime)
            return;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        aimDirection.y = 0f;
        aimDirection.Normalize();

        if (!m_WeaponManager.TryConsumeEquippedAmmo())
            return;

        m_NextServerFireTime =
            Time.time + weaponData.FireRate;

        Vector3 shootOrigin = GetShootOrigin();

        GunshotNoise.Emit(
            shootOrigin,
            weaponData.NoiseRadius
        );

        Vector3 endPosition =
            shootOrigin + aimDirection * weaponData.ShootRange;

        bool hitTarget = false;
        Vector3 hitNormal = Vector3.zero;

        RaycastHit[] hits = Physics.RaycastAll(
            shootOrigin,
            aimDirection,
            weaponData.ShootRange,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore
        );

        bool foundValidHit = false;
        float closestDistance = float.MaxValue;
        RaycastHit closestHit = default;

        foreach (RaycastHit hit in hits)
        {
            Transform hitTransform = hit.collider.transform;

            if (hitTransform == transform ||
                hitTransform.IsChildOf(transform))
            {
                continue;
            }

            if (hit.distance >= closestDistance)
                continue;

            closestDistance = hit.distance;
            closestHit = hit;
            foundValidHit = true;
        }

        if (foundValidHit)
        {
            endPosition = closestHit.point;
            hitNormal = closestHit.normal;

            hitTarget = ProcessHit(
                closestHit,
                aimDirection,
                weaponData,
                attackerClientId
            );
        }

        ShowShotEffectsRpc(
            shootOrigin,
            endPosition,
            aimDirection,
            hitNormal,
            hitTarget,
            m_WeaponManager.EquippedWeaponIndex,
            weaponData.RecoilDistance
        );
    }

    private bool IsPlayerDead =>
        m_PlayerHealth != null && m_PlayerHealth.IsDead;

    private Vector3 GetShootOrigin()
    {
        WeaponVisual weaponVisual =
            m_WeaponManager.EquippedWeaponVisual;

        if (weaponVisual != null &&
            weaponVisual.MuzzlePoint != null)
        {
            return weaponVisual.MuzzlePoint.position;
        }

        return transform.position + Vector3.up * m_ShootHeight;
    }

    private bool ProcessHit(
        RaycastHit hit,
        Vector3 aimDirection,
        WeaponData weaponData,
        ulong attackerClientId)
    {
        IDamageable damageable =
            hit.collider.GetComponentInParent<IDamageable>();

        IKnockbackReceiver knockback =
            hit.collider.GetComponentInParent<IKnockbackReceiver>();

        if (damageable == null && knockback == null)
            return false;

        if (damageable != null)
        {
            int damage = Mathf.RoundToInt(weaponData.Damage);

            if (damageable is ZombieHealth zombieHealth)
            {
                zombieHealth.TakeDamage(
                    damage,
                    attackerClientId
                );
            }
            else
            {
                damageable.TakeDamage(damage);
            }
        }

        if (knockback != null)
        {
            knockback.ApplyKnockback(
                aimDirection,
                weaponData.KnockbackForce,
                weaponData.KnockbackDuration,
                null
            );
        }

        return true;
    }

    #endregion

    #region Networked Effects

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowShotEffectsRpc(
        Vector3 startPosition,
        Vector3 endPosition,
        Vector3 aimDirection,
        Vector3 hitNormal,
        bool hitTarget,
        int weaponIndex,
        float recoilDistance)
    {
        if (IsPlayerDead || m_PlayerShooting == null)
            return;

        m_PlayerShooting.PlayShotEffects(
            startPosition,
            endPosition,
            aimDirection,
            hitNormal,
            hitTarget,
            weaponIndex,
            recoilDistance
        );
    }

    #endregion
}
