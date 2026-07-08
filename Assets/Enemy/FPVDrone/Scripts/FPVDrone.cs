using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class FPVDrone : MonoBehaviour
{
    [Header("Targeting")]
    [SerializeField] private string targetTag = "Player";
    private Transform target;

    [SerializeField] private float activateDistance = 150f;
    
    [Tooltip("The distance where the drone drops its altitude ceiling and begins diving/lining up its shot with FULL turning speed.")]
    [SerializeField] private float descendDistance = 45f;
    
    [SerializeField] private float chargeDistance = 20f;
    [SerializeField] private float heightOffset = 5f; 

    [Header("Flight Physics")]
    [SerializeField] private float thrustPower = 45f; 
    [SerializeField] private float rotationSpeed = 8f;
    [SerializeField] private float maxTiltAngle = 45f;

    [Header("Inertia & Weight Settings")]
    [Tooltip("The absolute maximum degrees per second the drone can turn its body. Prevents instant 180 flips.")]
    [SerializeField] private float maxTurnDegreesPerSec = 90f;
    
    [Tooltip("Lower values mean MORE drift/slide. Higher values mean more robotic/sharp stops.")]
    [SerializeField] private float airResistance = 1.2f; 

    [Header("Kamikaze Mechanics")]
    [Range(0f, 1f)]
    [SerializeField] private float chargeTurningMultiplier = 0.15f;
    [SerializeField] private float chargeThrustMultiplier = 1.6f;

    [Header("Blades and FX")]
    [SerializeField] private GameObject[] bladeVisuals;
    [SerializeField] private float bladeSpinSpeed = 720f; 

    private AudioSource audioSource;
    private Rigidbody rb;
    private Vector3 currentLookDirection;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false; 
        
        rb.linearDamping = airResistance; 
        rb.angularDamping = 4f;

        currentLookDirection = transform.forward;

        if (target == null)
        {
            FindTargetByTag();
        }
    }

    private void FindTargetByTag()
    {
        GameObject playerObj = GameObject.FindWithTag(targetTag);
        if (playerObj != null)
        {
            target = playerObj.transform;
            currentLookDirection = (target.position - transform.position).normalized;
        }
    }

    void Update()
    {
        foreach (GameObject blade in bladeVisuals)
        {
            if (blade != null)
                blade.transform.Rotate(Vector3.forward, bladeSpinSpeed * Time.deltaTime);
        }
    }

    void FixedUpdate()
    {
        if (target == null)
        {
            FindTargetByTag();
            return; 
        }

        float distance3D = Vector3.Distance(transform.position, target.position);
        
        // Use flat horizontal distance to calculate staging thresholds cleanly
        Vector3 flatTarget = new Vector3(target.position.x, 0f, target.position.z);
        Vector3 flatDrone = new Vector3(transform.position.x, 0f, transform.position.z);
        float horizontalDistance = Vector3.Distance(flatDrone, flatTarget);

        // Determine where the drone is aiming based on flight phase
        Vector3 targetPosition = target.position;
        if (horizontalDistance > descendDistance)
        {
            // Cruise Target: local side offset + altitude offset
            targetPosition += -target.right + (Vector3.up * heightOffset);
        }

        UpdateTrackingVector(targetPosition, horizontalDistance);
        HandleMovement(distance3D, horizontalDistance);
        HandleFPVTilt(horizontalDistance);
    }

    private void UpdateTrackingVector(Vector3 targetPosition, float horizontalDistance)
    {
        Vector3 targetLookDir = (targetPosition - transform.position).normalized;
        
        if (targetLookDir != Vector3.zero)
        {
            float dynamicDegPerSec = maxTurnDegreesPerSec;
            
            // CRUCIAL: Only nerf turning speed during the absolute final charge phase
            if (horizontalDistance <= chargeDistance)
            {
                dynamicDegPerSec = maxTurnDegreesPerSec * chargeTurningMultiplier;
            }

            float maxRadiansDelta = (dynamicDegPerSec * Mathf.Deg2Rad) * Time.fixedDeltaTime;
            currentLookDirection = Vector3.RotateTowards(currentLookDirection, targetLookDir, maxRadiansDelta, 0f);
        }
    }

    private void HandleMovement(float distance3D, float horizontalDistance)
    {
        if (distance3D >= activateDistance) return;

        if (horizontalDistance > descendDistance)
        {
            // --- PHASE 1: CRUISE & HOLD CEILING ---
            rb.AddForce(currentLookDirection * thrustPower, ForceMode.Acceleration);

            float desiredAltitude = target.position.y + heightOffset;
            float altitudeError = desiredAltitude - transform.position.y;
            float verticalCorrection = (altitudeError * 10f) - (rb.linearVelocity.y * 4f);
            
            rb.AddForce(Vector3.up * verticalCorrection, ForceMode.Acceleration);
            if (audioSource != null) audioSource.pitch = 1f;
        }
        else if (horizontalDistance > chargeDistance)
        {
            // --- PHASE 2: DESCEND & LINE UP (Full Turn Speed, Normal Thrust) ---
            // Altitude hold is gone. The drone uses its full physics maneuverability 
            // to smoothly dive down and square up its tracking vector with the target.
            rb.AddForce(currentLookDirection * thrustPower, ForceMode.Acceleration);
            if (audioSource != null) audioSource.pitch = 1.3f;
        }
        else
        {
            // --- PHASE 3: KAMIKAZE COMMIT (Restricted Turn Speed, Max Thrust) ---
            rb.AddForce(currentLookDirection * (thrustPower * chargeThrustMultiplier), ForceMode.Acceleration);
            if (audioSource != null)
            {
                audioSource.pitch = Mathf.Lerp(audioSource.pitch, 2f, Time.fixedDeltaTime * 2f);
            }
        }
    }

    private void HandleFPVTilt(float horizontalDistance)
    {
        Vector3 horizontalHeading = currentLookDirection;
        horizontalHeading.y = 0;
        
        if (horizontalHeading != Vector3.zero)
        {
            Quaternion baseRotation = Quaternion.LookRotation(horizontalHeading);
            
            float forwardVelocity = Vector3.Dot(rb.linearVelocity, transform.forward);
            float speedPitchAngle = -Mathf.Clamp(-forwardVelocity * 2.5f, -maxTiltAngle, maxTiltAngle);
            float verticalLookAngle = Mathf.Asin(currentLookDirection.y) * Mathf.Rad2Deg;
            
            Quaternion tiltRotation = Quaternion.Euler(speedPitchAngle - verticalLookAngle, 0, 0);
            Quaternion finalRotation = baseRotation * tiltRotation;

            // Only nerf body orientation interpolation during the final commit phase
            float currentTurningSpeed = (horizontalDistance <= chargeDistance) ? (rotationSpeed * chargeTurningMultiplier) : rotationSpeed;
            transform.rotation = Quaternion.Slerp(transform.rotation, finalRotation, Time.fixedDeltaTime * currentTurningSpeed);
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }
}