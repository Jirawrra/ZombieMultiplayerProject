
using System.Collections;
using Unity.Netcode;
using UnityEngine;

public class BossAttackTelegraph : NetworkBehaviour
{
    [Header("Melee Indicator")]
    [SerializeField] private GameObject m_MeleeIndicatorPrefab;

    [Header("Throwable Indicator")]
    [SerializeField] private GameObject m_ThrowIndicatorPrefab;

    [Header("Charge Indicator")]
    [SerializeField]
    private GameObject m_ChargeIndicatorPrefab;

    private GameObject m_ChargeIndicatorInstance;
    private Coroutine m_ChargeIndicatorRoutine;

    private GameObject m_ThrowIndicatorInstance;
    private Coroutine m_ThrowIndicatorRoutine;

    private GameObject m_MeleeIndicatorInstance;
    private Coroutine m_MeleeIndicatorRoutine;
    public override void OnNetworkSpawn()
    {
        if (m_MeleeIndicatorPrefab != null)
        {
            m_MeleeIndicatorInstance =
                Instantiate(m_MeleeIndicatorPrefab);

            m_MeleeIndicatorInstance.SetActive(false);
        }
        else
        {
            Debug.LogWarning(
                "[BossAttackTelegraph] Missing melee indicator prefab."
            );
        }

        if (m_ThrowIndicatorPrefab != null)
        {
            m_ThrowIndicatorInstance =
                Instantiate(m_ThrowIndicatorPrefab);

            m_ThrowIndicatorInstance.SetActive(false);
        }
        else
        {
            Debug.LogWarning(
                "[BossAttackTelegraph] Missing throw indicator prefab."
            );
        }
        if (m_ChargeIndicatorPrefab != null)
        {
            m_ChargeIndicatorInstance =
                Instantiate(m_ChargeIndicatorPrefab);

            m_ChargeIndicatorInstance.SetActive(false);
        }
        else
        {
            Debug.LogWarning(
                "[BossAttackTelegraph] Missing charge indicator prefab."
            );
        }
    }

    public override void OnNetworkDespawn()
    {
        if (m_MeleeIndicatorRoutine != null)
            StopCoroutine(m_MeleeIndicatorRoutine);

        if (m_MeleeIndicatorInstance != null)
            Destroy(m_MeleeIndicatorInstance);

        if (m_ThrowIndicatorRoutine != null)
            StopCoroutine(m_ThrowIndicatorRoutine);

        if (m_ThrowIndicatorInstance != null)
            Destroy(m_ThrowIndicatorInstance);

        if (m_ChargeIndicatorRoutine != null)
            StopCoroutine(m_ChargeIndicatorRoutine);

        if (m_ChargeIndicatorInstance != null)
            Destroy(m_ChargeIndicatorInstance);
    }

    [ClientRpc]
    public void ShowMeleeCircleClientRpc(
        Vector3 worldPosition,
        float radius,
        float duration)
    {
        if (m_MeleeIndicatorInstance == null)
            return;

        if (m_MeleeIndicatorRoutine != null)
            StopCoroutine(m_MeleeIndicatorRoutine);

        m_MeleeIndicatorRoutine = StartCoroutine(
            MeleeIndicatorRoutine(worldPosition, radius, duration)
        );
    }

    private IEnumerator MeleeIndicatorRoutine(
        Vector3 worldPosition,
        float radius,
        float duration)
    {
        Transform indicator =
            m_MeleeIndicatorInstance.transform;

        indicator.position = worldPosition;
        indicator.rotation = Quaternion.identity;
        indicator.localScale = new Vector3(
            radius * 2f,
            1f,
            radius * 2f
        );

        m_MeleeIndicatorInstance.SetActive(true);

        yield return new WaitForSeconds(duration);

        m_MeleeIndicatorInstance.SetActive(false);
        m_MeleeIndicatorRoutine = null;
    }

    [ClientRpc]
    public void ShowThrowCircleClientRpc(
    Vector3 worldPosition,
    float radius,
    float duration)
    {
        if (m_ThrowIndicatorInstance == null)
            return;

        if (m_ThrowIndicatorRoutine != null)
            StopCoroutine(m_ThrowIndicatorRoutine);

        m_ThrowIndicatorRoutine = StartCoroutine(
            ThrowIndicatorRoutine(worldPosition, radius, duration)
        );
    }

    private IEnumerator ThrowIndicatorRoutine(
        Vector3 worldPosition,
        float radius,
        float duration)
    {
        Transform indicator = m_ThrowIndicatorInstance.transform;

        indicator.position = worldPosition;
        indicator.rotation = Quaternion.identity;
        indicator.localScale = new Vector3(
            radius * 2f,
            1f,
            radius * 2f
        );

        m_ThrowIndicatorInstance.SetActive(true);

        yield return new WaitForSeconds(duration);

        m_ThrowIndicatorInstance.SetActive(false);
        m_ThrowIndicatorRoutine = null;
    }

    [ClientRpc]
    public void ShowChargeIndicatorClientRpc(
    Vector3 startPosition,
    Vector3 targetPosition,
    float width,
    float duration)
    {
        if (m_ChargeIndicatorInstance == null)
            return;

        if (m_ChargeIndicatorRoutine != null)
            StopCoroutine(m_ChargeIndicatorRoutine);

        m_ChargeIndicatorRoutine = StartCoroutine(
            ChargeIndicatorRoutine(
                startPosition,
                targetPosition,
                width,
                duration
            )
        );
    }

    private IEnumerator ChargeIndicatorRoutine(
    Vector3 startPosition,
    Vector3 targetPosition,
    float width,
    float duration)
    {
        Vector3 direction = targetPosition - startPosition;
        direction.y = 0f;

        float length = direction.magnitude;

        if (length <= 0.01f)
            yield break;

        Transform indicator = m_ChargeIndicatorInstance.transform;

        indicator.position =
        startPosition +
        direction.normalized * (length * 0.5f) +
        Vector3.up * 0.03f;

        indicator.rotation = Quaternion.LookRotation(direction.normalized);

        indicator.localScale = new Vector3(
            width,
            1f,
            length
        );

        m_ChargeIndicatorInstance.SetActive(true);

        yield return new WaitForSeconds(duration);

        m_ChargeIndicatorInstance.SetActive(false);
        m_ChargeIndicatorRoutine = null;
    }
}
