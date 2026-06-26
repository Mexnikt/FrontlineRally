using UnityEngine;

public class DroneExplosive : MonoBehaviour
{
    [Header("Explosion Settings")]
    [Tooltip("Drag your explosion particle system prefab here.")]
    [SerializeField] private GameObject explosionVFXPrefab;

    [Tooltip("How long the explosion particles should stay in the scene before being cleaned up.")]
    [SerializeField] private float vfxLifetime = 3f;

    [Header("Target Filtering (Optional)")]
    [Tooltip("If true, it will explode on anything it touches. If false, it only explodes on the specified tag.")]
    [SerializeField] private bool explodeOnAnything = true;
    [SerializeField] private string targetTag = "Player";

    private bool hasExploded = false; // Prevents double-triggering in a single physics frame

    private void OnCollisionEnter(Collision collision)
    {
        // Safety check to ensure we only run the explosion logic once
        if (hasExploded) return;

        // Check if we should explode based on our target filters
        if (explodeOnAnything || collision.gameObject.CompareTag(targetTag))
        {
            Explode();
        }
    }

    private void Explode()
    {
        hasExploded = true;

        // 1. Spawn the explosion visual effects if one is assigned
        if (explosionVFXPrefab != null)
        {
            // Spawn the VFX exactly where the drone is, matching its current rotation
            GameObject spawnedVFX = Instantiate(explosionVFXPrefab, transform.position, transform.rotation);
            
            // Automatically destroy the VFX object after a few seconds so it doesn't clutter the scene
            Destroy(spawnedVFX, vfxLifetime);
        }
        else
        {
            Debug.LogWarning($"[Explosive] No explosion VFX prefab assigned on {gameObject.name}!");
        }

        // 2. Deal damage here if you have a health system implemented on your car!
        // Example: 
        // if (collision.gameObject.TryGetComponent(out CarHealth health)) { health.TakeDamage(50); }

        // 3. Delete the drone entirely
        Destroy(gameObject);
    }
}