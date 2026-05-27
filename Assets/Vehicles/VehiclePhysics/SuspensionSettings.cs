using UnityEngine;

[CreateAssetMenu(fileName = "FannedSuspensionSettings", menuName = "ScriptableObjects/FannedSuspensionSettings")]
public class SuspensionSettings : ScriptableObject
{
    [Header("Spring Settings")]
    public float minLength = 0.4f;
    public float neutralLength = 0.5f;
    public float maxLength = 0.6f;
    public float springStrength = 30000f;
    public float springDamper = 2000f;

    [Header("Smoothing Settings")]
    [Tooltip("Lower = smoother, Higher = more responsive")]
    public float extensionSpeed = 4f;
    [Tooltip("Keep high (>50)")]
    public float compressionSpeed = 50f;

    [Header("Fan Settings")]
    [Range(0f, 45f)]
    public float fanAngle = 15f;
    [Range(0f, 1f)]
    public float angledRayWeight = 0.3f;

    [Header("Sound settings")]
    public AudioClip[] suspensionClips;
    public float audioCooldown = 1.5f;
    [Range(0f, 1f)]
    public float compressionSoundThreshold = 0.5f;

}