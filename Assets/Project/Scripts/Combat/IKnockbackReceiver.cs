
using System;
using UnityEngine;

public interface IKnockbackReceiver
{
    void ApplyKnockback(Vector3 direction, float force = -1f);

    void ApplyKnockback(
        Vector3 direction,
        float force,
        float duration,
        Action onComplete
    );
}
