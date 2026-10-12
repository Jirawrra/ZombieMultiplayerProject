
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class NetworkPlayerShooting : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWeaponManager m_WeaponManager;

    [Header("Shooting")]
    [SerializeField] private float m_ShootHeight = 0.8f;

    [Header("Aiming")]
    [SerializeField] private LayerMask m_GroundMask;

    [Header("Visual Effects")]
    [SerializeField] private GameObject m_TracerPrefab;
    [SerializeField] private GameObject m_DefaultMuzzleFlashPrefab;

    private NetworkPlayerMovement m_PlayerMovement;
    private Camera m_MainCamera;
    private float m_NextLocalFireTime;
    private float m_NextServerFireTime;

    private void Awake()
    {
        m_MainCamera = Camera.main;
        m_PlayerMovement = GetComponent<NetworkPlayerMovement>();
    }
    private void Update()
    {
        if (!IsSpawned || !IsOwner)
            return;

        if (Mouse.current == null)
            return;

        if (m_WeaponManager == null)
            return;

        if (m_MainCamera == null)
            m_MainCamera = Camera.main;

        if (m_MainCamera == null)
            return;

        UpdateAim();

        if (!Mouse.current.leftButton.wasPressedThisFrame)
            return;

        WeaponData weaponData = m_WeaponManager.EquippedWeaponData;

        if (weaponData == null)
            return;

        if (Time.time < m_NextLocalFireTime)
            return;

        m_NextLocalFireTime = Time.time + weaponData.FireRate;

        Vector3 aimDirection = GetAimDirection();

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        // Apply the local firing response.
        if (m_PlayerMovement != null)
        {
            m_PlayerMovement.ApplyFiringMovementResponse(
                weaponData.FireMovementLockDuration,
                weaponData.FireMovementSpeedMultiplier
            );
        }

        ShootServerRpc(aimDirection);
    }

    private void UpdateAim()
    {
        Vector3 aimDirection = GetAimDirection();

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        transform.rotation = Quaternion.LookRotation(aimDirection);
    }

    private Vector3 GetAimDirection()
    {
        Ray mouseRay = m_MainCamera.ScreenPointToRay(
            Mouse.current.position.ReadValue()
        );

        if (!Physics.Raycast(
            mouseRay,
            out RaycastHit groundHit,
            500f,
            m_GroundMask,
            QueryTriggerInteraction.Ignore))
        {
            return Vector3.zero;
        }

        Vector3 direction = groundHit.point - transform.position;
        direction.y = 0f;

        return direction.normalized;
    }

    [Rpc(SendTo.Server)]
    private void ShootServerRpc(Vector3 aimDirection)
    {
        if (m_WeaponManager == null)
            return;

        WeaponData weaponData = m_WeaponManager.EquippedWeaponData;

        if (weaponData == null || weaponData.FireRate <= 0f)
            return;

        if (Time.time < m_NextServerFireTime)
            return;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        // The server decides whether this shot is allowed.
        if (!m_WeaponManager.TryConsumeEquippedAmmo())
            return;

        aimDirection.y = 0f;
        aimDirection.Normalize();

        m_NextServerFireTime = Time.time + weaponData.FireRate;

        WeaponVisual weaponVisual =
            m_WeaponManager.EquippedWeaponVisual;

        Vector3 shootOrigin = weaponVisual != null &&
                              weaponVisual.MuzzlePoint != null
            ? weaponVisual.MuzzlePoint.position
            : transform.position + Vector3.up * m_ShootHeight;

        Vector3 endPosition =
            shootOrigin + aimDirection * weaponData.ShootRange;

        bool hitTarget = false;
        Vector3 hitNormal = Vector3.zero;

        if (Physics.Raycast(
            shootOrigin,
            aimDirection,
            out RaycastHit hit,
            weaponData.ShootRange,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore))
        {
            endPosition = hit.point;
            hitNormal = hit.normal;

            IDamageable damageable =
                hit.collider.GetComponentInParent<IDamageable>();

            IKnockbackReceiver knockback =
                hit.collider.GetComponentInParent<IKnockbackReceiver>();

            if (damageable != null && knockback != null)
            {
                int damage = Mathf.RoundToInt(weaponData.Damage);

                knockback.ApplyKnockback(
                    aimDirection,
                    weaponData.KnockbackForce,
                    weaponData.KnockbackDuration,
                    () =>
                    {
                        if (damageable != null)
                            damageable.TakeDamage(damage);
                    }
                );

                hitTarget = true;
            }
            else
            {
                if (damageable != null)
                {
                    damageable.TakeDamage(
                        Mathf.RoundToInt(weaponData.Damage)
                    );

                    hitTarget = true;
                }

                if (knockback != null)
                {
                    knockback.ApplyKnockback(
                        aimDirection,
                        weaponData.KnockbackForce
                    );

                    hitTarget = true;
                }
            }
        }

        int weaponIndex = m_WeaponManager.EquippedWeaponIndex;

        ShowShotEffectsRpc(
            shootOrigin,
            endPosition,
            aimDirection,
            hitNormal,
            hitTarget,
            weaponIndex,
            weaponData.RecoilDistance
        );
    }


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
        WeaponData weaponData =
            m_WeaponManager != null
                ? m_WeaponManager.GetWeaponData(weaponIndex)
                : null;

        GameObject muzzleFlashPrefab =
            weaponData != null && weaponData.MuzzleFlashPrefab != null
                ? weaponData.MuzzleFlashPrefab
                : m_DefaultMuzzleFlashPrefab;

        if (muzzleFlashPrefab != null)
        {
            Instantiate(
                muzzleFlashPrefab,
                startPosition,
                Quaternion.LookRotation(aimDirection)
            );
        }

        if (m_TracerPrefab != null)
        {
            GameObject tracerObject = Instantiate(
                m_TracerPrefab,
                Vector3.zero,
                Quaternion.identity
            );

            TracerEffect tracer =
                tracerObject.GetComponent<TracerEffect>();

            if (tracer != null)
            {
                tracer.Initialize(startPosition, endPosition);
            }
            else
            {
                Destroy(tracerObject);
                Debug.LogWarning(
                    "Tracer prefab is missing TracerEffect."
                );
            }
        }

        if (hitTarget &&
            hitNormal.sqrMagnitude > 0.001f &&
            weaponData != null &&
            weaponData.ImpactEffectPrefab != null)
        {
            Instantiate(
                weaponData.ImpactEffectPrefab,
                endPosition,
                Quaternion.LookRotation(hitNormal)
            );
        }

        if (m_WeaponManager != null)
        {
            m_WeaponManager.EquippedWeaponVisual?.PlayRecoil(
                recoilDistance
            );
        }
    }

}
