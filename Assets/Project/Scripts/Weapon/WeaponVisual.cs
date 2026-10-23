
using UnityEngine;

public class WeaponVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform m_MuzzlePoint;
    [SerializeField] private Transform m_RecoilPivot;

    [Header("Recoil")]
    [SerializeField] private float m_RecoilDistance = 0.08f;
    [SerializeField] private float m_RecoilRecoverySpeed = 12f;

    private Vector3 m_OriginalLocalPosition;
    private Vector3 m_TargetLocalPosition;

    public Transform MuzzlePoint => m_MuzzlePoint;

    private void Awake()
    {
        if (m_RecoilPivot == null)
            m_RecoilPivot = transform;

        m_OriginalLocalPosition = m_RecoilPivot.localPosition;
        m_TargetLocalPosition = m_OriginalLocalPosition;
    }

    private void Update()
    {
        if (m_RecoilPivot == null) return;

        m_RecoilPivot.localPosition = Vector3.Lerp(
            m_RecoilPivot.localPosition,
            m_TargetLocalPosition,
            1f - Mathf.Exp(m_RecoilRecoverySpeed * -Time.deltaTime)
        );

        if (Vector3.Distance(
            m_RecoilPivot.localPosition,
            m_TargetLocalPosition) < 0.001f)
        {
            m_TargetLocalPosition = m_OriginalLocalPosition;
        }
    }

    public void PlayRecoil(float recoilDistance)
    {
        m_TargetLocalPosition =
            m_OriginalLocalPosition - Vector3.forward * recoilDistance;
    }
}
