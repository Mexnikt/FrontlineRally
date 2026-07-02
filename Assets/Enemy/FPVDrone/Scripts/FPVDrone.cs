using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class FPVDrone : MonoBehaviour
{
    [Header("Targeting")]
    [SerializeField] private string targetTag = "Player";
    private Transform target;

    [SerializeField] private float activateDistance = 150f;
    [SerializeField] private float chargeDistance = 20f;
    [SerializeField] private float heightOffset = 3f;
    [SerializeField] private float centerOffset = 3f;

    [Header("Flight Physics")]
    [SerializeField] private float thrustPower = 45f; // Normalized force requires higher base thrust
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
    [SerializeField] private float bladeSpinSpeed = 720f; // Degrees per second

    private AudioSource audioSource;
    private Rigidbody rb;
    private Vector3 currentLookDirection;

    void Start()
    {
        audioSource = GetComponent<AudioSource>();
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false; 
        
        // REDUCED: Lower damping lets the drone slide and overshoot realistically when the player dodges
        rb.linearDamping = airResistance; 
        rb.angularDamping = 4f;

        // Initialize the look direction along our starting forward vector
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
            currentLookDirection.y = 0;
            Debug.Log($"[Drone] Successfully localized and locked onto target with tag: {targetTag}");
        }
    }

    void Update()
    {
        foreach (GameObject blade in bladeVisuals)
        {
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

        float distanceToTarget = Vector3.Distance(transform.position, target.position);

        HandleMovement(distanceToTarget);
        HandleFPVTilt(distanceToTarget);
    }

    private void HandleMovement(float distance)
    {
        if (distance < activateDistance){
            if (distance > chargeDistance)
            {
                Vector3 targetPosition = target.position + (Vector3.left * centerOffset) + (Vector3.up * heightOffset);    
                Vector3 moveDirection = (targetPosition - transform.position).normalized;        
                rb.AddForce(moveDirection * thrustPower, ForceMode.Acceleration);
                if (audioSource != null)
                {
                    audioSource.pitch = 1f;
                }
            }
            else
            {
                Vector3 targetPosition = target.position;            
                Vector3 moveDirection = (targetPosition - transform.position).normalized;
                rb.AddForce(moveDirection * (thrustPower * chargeThrustMultiplier), ForceMode.Acceleration);
                if (audioSource != null)
                {
                    audioSource.pitch = Mathf.Lerp(audioSource.pitch, 2f, Time.fixedDeltaTime * 2f);
               }
            }       
        }
    }

    private void HandleFPVTilt(float distance)
    {
        // 1. Calculate where the drone *wants* to look
        Vector3 targetLookDir = (target.position - transform.position).normalized;
        targetLookDir.y = 0; 
        
        if (targetLookDir != Vector3.zero)
        {
            // --- ROTATIONAL INERTIA ENGINE ---
            // Determine dynamic turn limit based on whether we are charging or tracking
            float dynamicDegPerSec = maxTurnDegreesPerSec;
            if (distance <= chargeDistance)
            {
                dynamicDegPerSec = maxTurnDegreesPerSec * chargeTurningMultiplier;
            }

            // Convert degrees per second to radians per physics step
            float maxRadiansDelta = (dynamicDegPerSec * Mathf.Deg2Rad) * Time.fixedDeltaTime;

            // Smoothly rotate the LOOK VECTOR itself instead of snapping it.
            // This forces the drone's 'eyes' to sweep across the horizon rather than teleporting 180.
            currentLookDirection = Vector3.RotateTowards(currentLookDirection, targetLookDir, maxRadiansDelta, 0f);
            
            Quaternion baseRotation = Quaternion.LookRotation(currentLookDirection);
            
            // 2. FPV Pitch simulation based on forward speed
            float forwardVelocity = Vector3.Dot(rb.linearVelocity, transform.forward);
            float pitchAngle = -Mathf.Clamp(-forwardVelocity * 2.5f, -maxTiltAngle, maxTiltAngle);
            
            Quaternion tiltRotation = Quaternion.Euler(pitchAngle, 0, 0);
            Quaternion finalRotation = baseRotation * tiltRotation;

            // 3. Match tracking velocity alignment
            float currentTurningSpeed = (distance <= chargeDistance) ? (rotationSpeed * chargeTurningMultiplier) : rotationSpeed;

            transform.rotation = Quaternion.Slerp(transform.rotation, finalRotation, Time.fixedDeltaTime * currentTurningSpeed);
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }
}