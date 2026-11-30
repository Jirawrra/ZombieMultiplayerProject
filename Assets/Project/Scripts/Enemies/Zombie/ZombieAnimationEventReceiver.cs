
using UnityEngine;

public class ZombieAnimationEventReceiver : MonoBehaviour
{
    [SerializeField] private ZombieAnimation m_ZombieAnimation;

    public void ApplyPunchDamage()
    {
        if (m_ZombieAnimation == null)
            return;

        m_ZombieAnimation.ApplyPunchDamage();
    }

    public void FinishPunch()
    {
        if (m_ZombieAnimation == null)
            return;

        m_ZombieAnimation.FinishPunch();
    }

    public void FinishHitReaction()
    {
        if (m_ZombieAnimation == null)
            return;

        m_ZombieAnimation.FinishHitReaction();
    }
    public void FinishDeath()
    {
        if (m_ZombieAnimation == null)
            return;

        m_ZombieAnimation.FinishDeath();
    }
}
