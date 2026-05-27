using UnityEngine;

public class ColllisionScript : MonoBehaviour
{
    [SerializeField] private AudioClip[] lowImpact;
    [SerializeField] private AudioClip[] mediumImpact;
    [SerializeField] private AudioClip[] highImpact;
    [SerializeField] private AudioSource source;

    [SerializeField] private float lowImpactSpeed = 10f;
    [SerializeField] private float highImpactSpeed = 40f;

    private void OnCollisionEnter(Collision collision)
    {
        if (source == null || source.isPlaying) return;

        float impactSpeed = collision.relativeVelocity.magnitude;

        if (impactSpeed < lowImpactSpeed && impactSpeed > 1f)
        {
            if (lowImpact.Length == 0) return;

            int randomIndex = Random.Range(0, lowImpact.Length);
            AudioClip chosenClip = lowImpact[randomIndex];
            source.PlayOneShot(chosenClip, 1);                
        }
        else if (impactSpeed > lowImpactSpeed && impactSpeed < highImpactSpeed)
        {
            if (mediumImpact.Length == 0) return;

            int randomIndex = Random.Range(0, mediumImpact.Length);
            AudioClip chosenClip = mediumImpact[randomIndex];
            source.PlayOneShot(chosenClip, 1);
        }
        else if (impactSpeed > highImpactSpeed)
        {
            if (highImpact.Length == 0) return;

            int randomIndex = Random.Range(0, highImpact.Length);
            AudioClip chosenClip = highImpact[randomIndex];
            source.PlayOneShot(chosenClip, 1);
        }
    }
}