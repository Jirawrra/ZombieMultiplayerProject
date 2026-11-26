
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class NetworkPlayerShooting : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWeaponManager m_WeaponManager;

    [Header("Shooting")]
    [SerializeField, Min(0f)] private float m_ShootHeight = 0.8f;

    [Header("Aiming")]
    [SerializeField] private LayerMask m_GroundMask;

    [Header("Visual Effects")]
    [SerializeField] private GameObject m_TracerPrefab;
    [SerializeField] private GameObject m_DefaultMuzzleFlashPrefab;

    private NetworkPlayerMovement m_PlayerMovement;
    private PlayerCameraFollow m_CameraFollow;
    private Camera m_MainCamera;

    private float m_NextLocalFireTime;
    private float m_NextServerFireTime;

    #region Unity Lifecycle

    private void Awake()
    {
        m_PlayerMovement = GetComponent<NetworkPlayerMovement>();
        CacheCameraReferences();
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner)
            return;

        if (Mouse.current == null || m_WeaponManager == null)
            return;

        if (m_MainCamera == null)
            CacheCameraReferences();

        if (m_MainCamera == null)
            return;

        UpdateAim();

        if (!Mouse.current.leftButton.isPressed)
            return;

        TryShoot();
    }

    #endregion

    #region Aiming

    private void CacheCameraReferences()
    {
        m_MainCamera = Camera.main;

        m_CameraFollow = m_MainCamera != null
            ? m_MainCamera.GetComponent<PlayerCameraFollow>()
            : null;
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
        if (m_MainCamera == null || Mouse.current == null)
            return Vector3.zero;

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

    #endregion

    #region Client Shooting

    private void TryShoot()
    {
        WeaponData weaponData = m_WeaponManager.EquippedWeaponData;

        if (weaponData == null || weaponData.FireRate <= 0f)
            return;

        if (Time.time < m_NextLocalFireTime)
            return;

        Vector3 aimDirection = GetAimDirection();

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        m_NextLocalFireTime = Time.time + weaponData.FireRate;

        ApplyFiringMovementResponse(weaponData);

        ShootServerRpc(aimDirection);
    }

    private void ApplyFiringMovementResponse(WeaponData weaponData)
    {
        if (m_PlayerMovement == null)
            return;

        m_PlayerMovement.ApplyFiringMovementResponse(
            weaponData.FireMovementLockDuration,
            weaponData.FireMovementSpeedMultiplier
        );
    }

    #endregion

    #region Server Shooting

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

        if (!m_WeaponManager.TryConsumeEquippedAmmo())
            return;

        aimDirection.y = 0f;
        aimDirection.Normalize();

        m_NextServerFireTime = Time.time + weaponData.FireRate;

        // Emit gunshot noise using this weapon's configuration.
        GunshotNoise.Emit(
            GetShootOrigin(),
            weaponData.NoiseRadius
        );

        Vector3 shootOrigin = GetShootOrigin();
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

            hitTarget = ProcessHit(hit, aimDirection, weaponData);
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

    private Vector3 GetShootOrigin()
    {
        WeaponVisual weaponVisual =
            m_WeaponManager.EquippedWeaponVisual;

        if (weaponVisual != null && weaponVisual.MuzzlePoint != null)
            return weaponVisual.MuzzlePoint.position;

        return transform.position + Vector3.up * m_ShootHeight;
    }


    private bool ProcessHit(
        RaycastHit hit,
        Vector3 aimDirection,
        WeaponData weaponData)
    {
        IDamageable damageable =
            hit.collider.GetComponentInParent<IDamageable>();

        IKnockbackReceiver knockback =
            hit.collider.GetComponentInParent<IKnockbackReceiver>();

        if (damageable == null && knockback == null)
            return false;

        // Apply damage immediately.
        if (damageable != null)
        {
            int damage = Mathf.RoundToInt(weaponData.Damage);
            damageable.TakeDamage(damage);
        }

        // Apply knockback independently of damage.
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

    #region Shot Effects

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
        WeaponData weaponData = m_WeaponManager != null
            ? m_WeaponManager.GetWeaponData(weaponIndex)
            : null;

        SpawnMuzzleFlash(startPosition, aimDirection, weaponData);
        SpawnTracer(startPosition, endPosition);

        if (weaponData != null)
        {
            SpawnImpactEffect(
                endPosition,
                hitNormal,
                hitTarget,
                weaponData
            );
        }

        PlayWeaponRecoil(recoilDistance);

        if (IsOwner && weaponData != null)
        {
            if (m_CameraFollow == null)
                CacheCameraReferences();

            m_CameraFollow?.Shake(
                weaponData.CameraShakeAmplitude,
                weaponData.CameraShakeDuration,
                weaponData.CameraShakeFrequency
            );
        }

    }

    private void SpawnMuzzleFlash(
        Vector3 position,
        Vector3 aimDirection,
        WeaponData weaponData)
    {
        GameObject prefab = weaponData != null &&
                            weaponData.MuzzleFlashPrefab != null
            ? weaponData.MuzzleFlashPrefab
            : m_DefaultMuzzleFlashPrefab;

        if (prefab == null)
            return;

        Instantiate(
            prefab,
            position,
            Quaternion.LookRotation(aimDirection)
        );
    }

    private void SpawnTracer(Vector3 startPosition, Vector3 endPosition)
    {
        if (m_TracerPrefab == null)
            return;

        GameObject tracerObject = Instantiate(
            m_TracerPrefab,
            Vector3.zero,
            Quaternion.identity
        );

        TracerEffect tracer = tracerObject.GetComponent<TracerEffect>();

        if (tracer == null)
        {
            Destroy(tracerObject);
            Debug.LogWarning(
                "Tracer prefab is missing the TracerEffect component."
            );
            return;
        }

        tracer.Initialize(startPosition, endPosition);
    }

    private void SpawnImpactEffect(
        Vector3 position,
        Vector3 hitNormal,
        bool hitTarget,
        WeaponData weaponData)
    {
        if (!hitTarget ||
            hitNormal.sqrMagnitude < 0.001f ||
            weaponData.ImpactEffectPrefab == null)
        {
            return;
        }

        Instantiate(
            weaponData.ImpactEffectPrefab,
            position,
            Quaternion.LookRotation(hitNormal)
        );
    }

    private void PlayWeaponRecoil(float recoilDistance)
    {
        if (m_WeaponManager == null)
            return;

        m_WeaponManager.EquippedWeaponVisual?.PlayRecoil(recoilDistance);
    }

    #endregion
}
