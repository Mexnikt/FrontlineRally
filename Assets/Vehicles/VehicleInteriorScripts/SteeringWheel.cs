using UnityEngine;

public class InteriorSteeringWheel : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The main vehicle drive script to read the steering angle from.")]
    [SerializeField] private VehicleWheelDrive vehicleDrive;

    [Header("Steering Wheel Settings")]
    [Tooltip("How much further the cockpit wheel turns compared to the road wheels. (e.g., road wheel turns 35°, multiplier 10 = 350° steering wheel turn)")]
    [SerializeField] private float steeringMultiplier = 10f;

    [Tooltip("The local axis the wheel rotates around. Usually Z (Forward) or Y (Up) depending on your 3D model's import orientation.")]
    [SerializeField] private Vector3 rotationAxis = Vector3.forward;

    [Tooltip("How fast the visual wheel matches the physical wheel angle.")]
    [SerializeField] private float smoothSpeed = 25f;

    private Quaternion initialLocalRotation;

    void Start()
    {
        // Automatically attempt to find the drive script in parent objects if left blank
        if (vehicleDrive == null)
        {
            vehicleDrive = GetComponentInParent<VehicleWheelDrive>();
        }

        if (vehicleDrive == null)
        {
            Debug.LogError($"[InteriorSteeringWheel] Missing VehicleWheelDrive reference on {gameObject.name} or its parents!", this);
        }

        // Cache the default imported orientation of the steering wheel mesh
        initialLocalRotation = transform.localRotation;
    }

    void Update()
    {
        if (vehicleDrive == null) return;

        // Calculate the target angle based on real-time physics telemetry
        float targetAngle = vehicleDrive.currentSteerAngle * steeringMultiplier;

        // Generate the target rotation offset relative to its resting pose
        Quaternion targetRotation = initialLocalRotation * Quaternion.AngleAxis(targetAngle, rotationAxis);

        // Smoothly interpolate to eliminate any single-frame visual jitters
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRotation, smoothSpeed * Time.deltaTime);
    }
}