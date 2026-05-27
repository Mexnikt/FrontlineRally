using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class FannedRaycastSuspension : MonoBehaviour
{
    public SuspensionSettings settings;
    public Transform[] rayAnchors;
    public GameObject[] visualWheels;
    [SerializeField] private AudioSource audioSource;

    private Rigidbody rb;
    private float[] wheelTravelDistances;
    private Vector3[] initialLocalPositions;

    private float nextAllowedSoundTime = 0f;    

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        if (audioSource == null)
        {
            audioSource = new AudioSource();
        }
        

        if (rayAnchors != null)
        {
            wheelTravelDistances = new float[rayAnchors.Length];
            for (int i = 0; i < wheelTravelDistances.Length; i++)
            {
                wheelTravelDistances[i] = settings.neutralLength;
            }
        }
        if (visualWheels != null)
        {
            initialLocalPositions = new Vector3[visualWheels.Length];
            for (int i = 0; i < visualWheels.Length; i++)
            {
                if (visualWheels[i] != null)
                {
                    initialLocalPositions[i] = transform.InverseTransformPoint(visualWheels[i].transform.position);
                }
            }
        }
    }

    void Update()
    {
        if (visualWheels == null || rayAnchors == null || visualWheels.Length != rayAnchors.Length)
            return;

        for (int i = 0; i < visualWheels.Length; i++)
        {
            UpdateVisuals(visualWheels[i], rayAnchors[i], wheelTravelDistances[i], initialLocalPositions[i]);
        }
    }

    void FixedUpdate()
    {
        for (int i = 0; i < rayAnchors.Length; i++)
        {
            float calculatedSuspensionForce = ApplyFannedSuspensionForce(rayAnchors[i], i);
        }
    }

    void UpdateVisuals(GameObject visualW, Transform anchor, float travelDistance, Vector3 initialLocalPos)
    {
        if (visualW == null || anchor == null) return;

        float travelDelta = travelDistance - settings.neutralLength;
        Vector3 baseWorldPos = transform.TransformPoint(initialLocalPos);
        visualW.transform.position = baseWorldPos - (anchor.up * travelDelta);
    }

    float ApplyFannedSuspensionForce(Transform anchor, int index)
    {
        Vector3 origin = anchor.position;
        Vector3 centerDir = -anchor.up;

        Vector3 forwardDir = Quaternion.AngleAxis(settings.fanAngle, anchor.right) * -anchor.up;
        Vector3 backwardDir = Quaternion.AngleAxis(-settings.fanAngle, anchor.right) * -anchor.up;

        Vector3[] rayDirections = { centerDir, forwardDir, backwardDir };

        float totalWeightedDistance = 0f;
        float totalWeight = 0f;
        bool anyRayHit = false;

        foreach (Vector3 dir in rayDirections)
        {
            float maxRayDistance = settings.maxLength;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, maxRayDistance))
            {
                Vector3 hitVector = hit.point - origin;
                float verticalDistance = Vector3.Dot(hitVector, -anchor.up);

                float currentRayWeight = (dir == centerDir) ? 1.0f : settings.angledRayWeight;

                totalWeightedDistance += (verticalDistance * currentRayWeight);
                totalWeight += currentRayWeight;
                anyRayHit = true;

                Debug.DrawLine(origin, hit.point, Color.green);
            }
            else
            {
                Debug.DrawRay(origin, dir * maxRayDistance, Color.red);
            }
        }

        float targetVerticalDistance = settings.maxLength;

        if (totalWeight > 0f)
        {
            targetVerticalDistance = totalWeightedDistance / totalWeight;
            targetVerticalDistance = Mathf.Clamp(targetVerticalDistance, settings.minLength, settings.maxLength);
        }

        float currentDistance = wheelTravelDistances[index];
        float chosenStepSpeed = (targetVerticalDistance < currentDistance) ? settings.compressionSpeed : settings.extensionSpeed;
        float smoothedVerticalDistance = Mathf.MoveTowards(currentDistance, targetVerticalDistance, chosenStepSpeed * Time.fixedDeltaTime);
        wheelTravelDistances[index] = smoothedVerticalDistance;

        float totalForce = 0f;

        if (anyRayHit)
        {
            float avgCompression = settings.maxLength - smoothedVerticalDistance;
            float springForce = avgCompression * settings.springStrength;

            float upwardVelocity = Vector3.Dot(rb.GetPointVelocity(anchor.position), anchor.up);
            float damperForce = upwardVelocity * settings.springDamper;

            totalForce = Mathf.Max(0f, springForce - damperForce);

            rb.AddForceAtPosition(anchor.up * totalForce, anchor.position);

            // --- SIMPLIFIED AUDIO TRIGGER ENGINE ---
            float totalPossibleTravel = settings.maxLength - settings.minLength;
            float currentCompressionPercent = (totalPossibleTravel > 0f) ? (avgCompression / totalPossibleTravel) : 0f;

            if (currentCompressionPercent >= settings.compressionSoundThreshold && Time.time >= nextAllowedSoundTime)
            {
                PlayRandomSuspensionSound(anchor.position);

                // Set the global timestamp for when the next sound is allowed to play
                nextAllowedSoundTime = Time.time + settings.audioCooldown;
            }
        }

        return totalForce;
    }

    void PlayRandomSuspensionSound(Vector3 worldPosition)
    {
        if (settings.suspensionClips == null || settings.suspensionClips.Length == 0 || audioSource == null)
            return;

        int randomIndex = Random.Range(0, settings.suspensionClips.Length);
        AudioClip chosenClip = settings.suspensionClips[randomIndex];

        if (chosenClip != null)
        {
            // Plays dynamically at the exact wheel's world position using the AudioSource's current volume settings
            AudioSource.PlayClipAtPoint(chosenClip, worldPosition, audioSource.volume);
        }
    }
}