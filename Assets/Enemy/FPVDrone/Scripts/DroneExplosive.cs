using UnityEngine;

public class DroneExplosive : MonoBehaviour
{
    [Header("Visual FX Settings")]
    [Tooltip("Drag your explosion particle system prefab here.")]
    [SerializeField] private GameObject explosionVFXPrefab;

    [Tooltip("How long the explosion particles should stay in the scene before being cleaned up.")]
    [SerializeField] private float vfxLifetime = 3f;

    [Header("Audio FX Settings")]
    [Tooltip("Drag your explosion audio clip (.wav / .mp3) here.")]
    [SerializeField] private AudioClip explosionSFX;
    
    [Range(0f, 1f)]
    [SerializeField] private float explosionVolume = 1f;

    [Header("Explosion Blast Settings")]
    [SerializeField] private float blastRadius = 35f;

    [Header("Target Filtering (Optional)")]
    [Tooltip("If true, it will explode on anything it touches. If false, it only explodes on the specified tag.")]
    [SerializeField] private bool explodeOnAnything = true;
    [SerializeField] private string targetTag = "Player";

    private bool hasExploded = false; 

    private void OnCollisionEnter(Collision collision)
    {
        if (hasExploded) return;

        if (explodeOnAnything || collision.gameObject.CompareTag(targetTag))
        {
            Explode();
        }
    }

    private void Explode()
    {
        hasExploded = true;
        ExplosionEvents.TriggerExplosion(transform.position, blastRadius);
        
        // 1. Spawning Visual FX (Survives drone destruction automatically)
        if (explosionVFXPrefab != null)
        {
            GameObject spawnedVFX = Instantiate(explosionVFXPrefab, transform.position, transform.rotation);
            Destroy(spawnedVFX, vfxLifetime);
        }
        else
        {
            Debug.LogWarning($"[Explosive] No explosion VFX prefab assigned on {gameObject.name}!");
        }

        // 2. Spawning Audio FX (Creates an independent sound object that won't cut off)
        if (explosionSFX != null)
        {
            // This spawns a temporary audio player at the explosion coordinates 
            // that cleans itself up once the sound clip is finished playing.
            AudioSource.PlayClipAtPoint(explosionSFX, transform.position, explosionVolume);
        }

        // 3. Delete the drone entirely
        Destroy(gameObject);
    }
}