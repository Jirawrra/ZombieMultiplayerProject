
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(NetworkObject))]
public class PlayerShooting : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerWeaponManager m_WeaponManager;
    [SerializeField] private NetworkPlayerMovement m_PlayerMovement;
    [SerializeField] private PlayerCombatNetwork m_CombatNetwork;
    [SerializeField] private NetworkPlayerAnimation m_PlayerAnimation;

    [Header("Aiming")]
    [SerializeField] private LayerMask m_GroundMask;
    [SerializeField] private Transform m_AimVisual;

    [Header("Visual Effects")]
    [SerializeField] private GameObject m_TracerPrefab;
    [SerializeField] private GameObject m_DefaultMuzzleFlashPrefab;

    [SerializeField] private PlayerInput m_PlayerInput;

    private NetworkObject m_NetworkObject;
    private PlayerCameraFollow m_CameraFollow;
    private Camera m_MainCamera;

    private float m_NextLocalFireTime;

    #region Unity Lifecycle

    private void Awake()
    {
        m_NetworkObject = GetComponent<NetworkObject>();

        if (m_WeaponManager == null)
            m_WeaponManager = GetComponent<PlayerWeaponManager>();

        if (m_PlayerMovement == null)
            m_PlayerMovement = GetComponent<NetworkPlayerMovement>();

        if (m_CombatNetwork == null)
            m_CombatNetwork = GetComponent<PlayerCombatNetwork>();

        if (m_AimVisual == null)
            m_AimVisual = transform.Find("VisualRoot/PlayerModel");

        if (m_PlayerInput == null)
            m_PlayerInput = GetComponent<PlayerInput>();

        if (m_PlayerAnimation == null)
            m_PlayerAnimation = GetComponentInChildren<NetworkPlayerAnimation>();

        CacheCameraReferences();
    }

    private void Update()
    {
        if (!m_NetworkObject.IsSpawned || !m_NetworkObject.IsOwner)
            return;

        if (Mouse.current == null || m_WeaponManager == null)
            return;

        if (m_MainCamera == null)
            CacheCameraReferences();

        if (m_MainCamera == null)
            return;

        UpdateAim();

        if (Mouse.current.leftButton.isPressed)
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

        // Immediate local visual rotation.
        if (m_AimVisual != null)
        {
            m_AimVisual.rotation =
                Quaternion.LookRotation(aimDirection);
        }

        if (m_PlayerInput != null && m_PlayerInput.DashPressed)
            TryDash();

        // Server-authoritative aim synchronization.
        m_CombatNetwork?.SendAimDirection(aimDirection);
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

        Vector3 direction =
            groundHit.point - transform.position;

        direction.y = 0f;

        return direction.normalized;
    }

    #endregion

    #region Shooting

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

        m_NextLocalFireTime =
            Time.time + weaponData.FireRate;

        // Apply local firing movement response request.
        m_PlayerMovement?.ApplyFiringMovementResponse(
            weaponData.FireMovementLockDuration,
            weaponData.FireMovementSpeedMultiplier
        );

        // Send shooting request to the network component.
        m_CombatNetwork?.RequestShoot(aimDirection);
    }

    #endregion

    #region Shot Effects

    public void PlayShotEffects(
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

        // Play upper-body shooting animation.
        m_PlayerAnimation?.PlayShootAnimation();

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

        if (m_NetworkObject.IsOwner && weaponData != null)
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

    private void SpawnTracer(
        Vector3 startPosition,
        Vector3 endPosition)
    {
        if (m_TracerPrefab == null)
            return;

        GameObject tracerObject = Instantiate(
            m_TracerPrefab,
            Vector3.zero,
            Quaternion.identity
        );

        TracerEffect tracer =
            tracerObject.GetComponent<TracerEffect>();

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

        m_WeaponManager.EquippedWeaponVisual?.PlayRecoil(
            recoilDistance
        );
    }

    #endregion

    private void TryDash()
    {
        Vector3 aimDirection = GetAimDirection();

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        m_PlayerMovement?.RequestDash(aimDirection);
    }
}
