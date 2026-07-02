using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Audio; // REQUIRED for Audio Mixer control

public class ConcussionEffect : MonoBehaviour
{
    [Header("Visual References")]
    [SerializeField] private Volume concussionVolume;
    [SerializeField] private Camera mainCamera;

    [Header("Audio References")]
    [Tooltip("The AudioSource holding your looping ear-ringing sound clip.")]
    [SerializeField] private AudioSource earRingingSource;
    
    [Tooltip("Your game's Master or World Audio Mixer.")]
    [SerializeField] private AudioMixer gameMixer;

    [Header("Tuning Settings")]
    [SerializeField] private float recoverySpeed = 2.5f;

    private UniversalAdditionalCameraData cameraData;
    private float currentIntensity = 0f;

    // These string names MUST exactly match the exposed parameters in your Audio Mixer
    private const string MIXER_VOLUME_PARAM = "WorldVolume";
    private const string MIXER_LOWPASS_PARAM = "WorldLowPass";

    private void OnEnable()
    {
        ExplosionEvents.OnExplosionOccurred += ProcessConcussion;
    }

    private void OnDisable()
    {
        ExplosionEvents.OnExplosionOccurred -= ProcessConcussion;
    }

    private void Start()
    {
        if (mainCamera != null)
        {
            cameraData = mainCamera.GetComponent<UniversalAdditionalCameraData>();
        }
        if (concussionVolume != null) concussionVolume.enabled = false;

        // Ensure ear ringing starts completely silent and looping
        if (earRingingSource != null)
        {
            earRingingSource.volume = 0f;
            earRingingSource.loop = true;
            earRingingSource.Stop();
        }
    }

    private void ProcessConcussion(Vector3 explosionPos, float maxRadius)
    {
        float distance = Vector3.Distance(transform.position, explosionPos);

        if (distance < maxRadius)
        {
            currentIntensity = Mathf.Clamp01(currentIntensity + Mathf.Pow(1f - (distance / maxRadius), 2));

            if (currentIntensity > 0f)
            {
                if (concussionVolume != null) concussionVolume.enabled = true;
                
                // Wake up the ear ringing loop if it isn't playing
                if (earRingingSource != null && !earRingingSource.isPlaying)
                {
                    earRingingSource.Play();
                }
            }
        }
    }

    private void Update()
    {
        if (currentIntensity > 0f)
        {
            // Smooth exponential decay exit
            currentIntensity = Mathf.Lerp(currentIntensity, 0f, Time.deltaTime * recoverySpeed);

            if (currentIntensity < 0.005f)
            {
                currentIntensity = 0f;
                ResetSystemState();
            }
            else
            {
                ApplyConcussionOutputs();
            }
        }
    }

    private void ApplyConcussionOutputs()
    {
        // 1. Drive Post-Processing Weight
        if (concussionVolume != null) concussionVolume.weight = currentIntensity;

        // 2. Drive Ear Ringing Volume (Direct 0 to 1 mapping)
        if (earRingingSource != null) earRingingSource.volume = currentIntensity;

        // 3. Drive Mixer World Volume Ducking (Convert 0-1 into Decibels)
        if (gameMixer != null)
        {
            // Audio mixers use a logarithmic scale. 0dB is full volume, -80dB is dead silent.
            // When intensity is 1, world volume drops to a severely muffled -40dB.
            float targetVolume = Mathf.Lerp(0f, -40f, currentIntensity);
            gameMixer.SetFloat(MIXER_VOLUME_PARAM, targetVolume);

            // 4. Drive Mixer Low-Pass Filter (Muffle effect)
            // Sweeps the cutoff from a crystal clear 22,000Hz down to a heavy, underwater 400Hz.
            float targetCutoff = Mathf.Lerp(22000f, 400f, currentIntensity);
            gameMixer.SetFloat(MIXER_LOWPASS_PARAM, targetCutoff);
        }
    }

    private void ResetSystemState()
    {
        if (concussionVolume != null) concussionVolume.enabled = false;

        // Stop the tinnitus sound loop
        if (earRingingSource != null)
        {
            earRingingSource.volume = 0f;
            earRingingSource.Stop();
        }

        // Restore mixer settings back to perfect crystal-clear normal defaults
        if (gameMixer != null)
        {
            gameMixer.SetFloat(MIXER_VOLUME_PARAM, 0f);
            gameMixer.SetFloat(MIXER_LOWPASS_PARAM, 22000f);
        }
    }
}