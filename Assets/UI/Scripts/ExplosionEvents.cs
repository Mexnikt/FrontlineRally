using System;
using UnityEngine;

public static class ExplosionEvents
{
    // The Event passes: (Vector3 worldPosition, float blastRadius)
    public static event Action<Vector3, float> OnExplosionOccurred;

    public static void TriggerExplosion(Vector3 position, float radius)
    {
        // If anyone is listening (subscribers), notify them instantly
        OnExplosionOccurred?.Invoke(position, radius);
    }
}