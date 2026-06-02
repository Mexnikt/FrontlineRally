using UnityEngine;

public class ColllisionScript : MonoBehaviour
{
    public CollisionSettings settings;
    public AudioSource source;
    
    private void OnCollisionEnter(Collision collision)
    {
        if (source == null || source.isPlaying) return;

        float impactSpeed = collision.relativeVelocity.magnitude;

        if (impactSpeed < settings.lowImpactSpeed && impactSpeed > 1f)
        {
            if (settings.lowImpact.Length == 0) return;

            int randomIndex = Random.Range(0, settings.lowImpact.Length);
            AudioClip chosenClip = settings.lowImpact[randomIndex];
            source.PlayOneShot(chosenClip, 1);                
        }
        else if (impactSpeed > settings.lowImpactSpeed && impactSpeed < settings.highImpactSpeed)
        {
            if (settings.mediumImpact.Length == 0) return;

            int randomIndex = Random.Range(0, settings.mediumImpact.Length);
            AudioClip chosenClip = settings.mediumImpact[randomIndex];
            source.PlayOneShot(chosenClip, 1);
        }
        else if (impactSpeed > settings.highImpactSpeed)
        {
            if (settings.highImpact.Length == 0) return;

            int randomIndex = Random.Range(0, settings.highImpact.Length);
            AudioClip chosenClip = settings.highImpact[randomIndex];
            source.PlayOneShot(chosenClip, 1);
        }
    }
}