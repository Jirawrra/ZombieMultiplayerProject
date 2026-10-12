
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class NetworkPlayerShooting : NetworkBehaviour
{
    [Header("Shooting")]
    [SerializeField] private float m_ShootRange = 20f;
    [SerializeField] private float m_FireRate = 0.25f;
    [SerializeField] private float m_ShootHeight = 0.8f;
    [SerializeField] private LayerMask m_ShootMask;


    [Header("Aiming")]
    [SerializeField] private LayerMask m_GroundMask;

    [Header("Visual Effects")]
    [SerializeField] private GameObject m_TracerPrefab;
    [SerializeField] private GameObject m_MuzzleFlashPrefab;

    [Header("Weapon")]
    [SerializeField] private WeaponVisual m_WeaponVisual;

    private Camera m_MainCamera;
    private float m_NextLocalFireTime;
    private float m_NextServerFireTime;

    private void Awake()
    {
        m_MainCamera = Camera.main;
    }

    private void Update()
    {
        if (!IsSpawned || !IsOwner)
            return;

        if (Mouse.current == null)
            return;

        if (m_MainCamera == null)
            m_MainCamera = Camera.main;

        if (m_MainCamera == null)
            return;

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
            return;
        }

        Vector3 aimDirection = groundHit.point - transform.position;
        aimDirection.y = 0f;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        transform.rotation = Quaternion.LookRotation(aimDirection);

        if (Mouse.current.leftButton.wasPressedThisFrame &&
            Time.time >= m_NextLocalFireTime)
        {
            m_NextLocalFireTime = Time.time + m_FireRate;
            ShootServerRpc(aimDirection.normalized);
        }
    }

    [Rpc(SendTo.Server)]
    private void ShootServerRpc(Vector3 aimDirection)
    {
        if (Time.time < m_NextServerFireTime)
            return;

        if (aimDirection.sqrMagnitude < 0.001f)
            return;

        aimDirection.y = 0f;
        aimDirection.Normalize();

        m_NextServerFireTime = Time.time + m_FireRate;

        // Get the weapon's muzzle position.
        Vector3 shootOrigin = GetShootOrigin(aimDirection);

        if (m_WeaponVisual != null &&
            m_WeaponVisual.MuzzlePoint != null)
        {
            shootOrigin = m_WeaponVisual.MuzzlePoint.position;
        }
        else
        {
            shootOrigin =
                transform.position + Vector3.up * m_ShootHeight;
        }

        Vector3 endPosition =
             shootOrigin + aimDirection * m_ShootRange;

        // Server performs hit detection.

        if (Physics.Raycast(
                shootOrigin,
                aimDirection,
                out RaycastHit hit,
                m_ShootRange,
                m_ShootMask,
                QueryTriggerInteraction.Ignore))
        {
            endPosition = hit.point;

            IDamageable damageable =
                hit.collider.GetComponentInParent<IDamageable>();

            IKnockbackReceiver knockback =
                hit.collider.GetComponentInParent<IKnockbackReceiver>();

            if (knockback != null)
            {
                knockback.ApplyKnockback(aimDirection);
            }

            if (damageable != null)
            {
                damageable.TakeDamage(25);
            }

            if (damageable != null || knockback != null)
            {
                Debug.Log($"Player {OwnerClientId} hit a damageable target.");
            }
            else
            {
                Debug.Log($"Player {OwnerClientId} hit: {hit.collider.name}");
            }
        }
        else
        {
            Debug.Log($"Player {OwnerClientId} fired and missed.");
        }

        // Broadcast visual effects to all clients.
        ShowShotEffectsRpc(
            shootOrigin,
            endPosition,
            aimDirection
        );
    }

    [Rpc(SendTo.ClientsAndHost)]
    private void ShowShotEffectsRpc(
        Vector3 startPosition,
        Vector3 endPosition,
        Vector3 aimDirection)
    {
        // Spawn muzzle flash at the weapon barrel.
        if (m_MuzzleFlashPrefab != null)
        {
            Instantiate(
                m_MuzzleFlashPrefab,
                startPosition,
                Quaternion.LookRotation(aimDirection)
            );
        }

        // Spawn tracer from the weapon barrel to the hit point.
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
                    "BulletTracer prefab is missing TracerEffect."
                );
            }
        }
    }


    private Vector3 GetShootOrigin(Vector3 aimDirection)
    {
        if (m_WeaponVisual == null ||
            m_WeaponVisual.MuzzlePoint == null)
        {
            return transform.position +
                Vector3.up * m_ShootHeight;
        }

        // Convert the muzzle position into player-local space.
        Vector3 localMuzzlePosition =
            transform.InverseTransformPoint(
                m_WeaponVisual.MuzzlePoint.position
            );

        // Reconstruct the muzzle position using the shot direction.
        Quaternion aimRotation =
            Quaternion.LookRotation(aimDirection);

        return transform.position +
            aimRotation * localMuzzlePosition;
    }

}
