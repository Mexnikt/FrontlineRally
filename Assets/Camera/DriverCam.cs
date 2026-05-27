using UnityEngine;

public class DriverCamera : MonoBehaviour
{
    public DriverCameraSettings settings;
    public Transform headAnchor;


    private PlayerControls controls;
    private Rigidbody carRigidbody;
    private float rotationX = 0f;
    private float rotationY = 0f;
    private Vector3 virtualHeadPosition = Vector3.zero; 
    private Vector3 virtualVelocity = Vector3.zero;       
    private Vector3 lastCarVelocity = Vector3.zero;
    private void Awake()
    {
        controls = new PlayerControls();
    }

    private void OnEnable() => controls.Driver.Enable();
    private void OnDisable() => controls.Driver.Disable();

    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (headAnchor != null)
        {
            carRigidbody = headAnchor.GetComponentInParent<Rigidbody>();
            transform.position = headAnchor.position;
            transform.rotation = headAnchor.rotation;

            if (carRigidbody != null)
            {
                lastCarVelocity = carRigidbody.linearVelocity;
            }
        }

    }
    void LateUpdate()
    {
        if (headAnchor == null || settings == null || carRigidbody == null) return;

        HandleMouseLook();
        CalculateVirtualSpringPhysics();
    }

    void HandleMouseLook()
    {
        Vector2 lookDelta = controls.Driver.Look.ReadValue<Vector2>();

        rotationY += lookDelta.x * settings.mouseSensitivityX;
        rotationX -= lookDelta.y * settings.mouseSensitivityY;

        rotationX = Mathf.Clamp(rotationX, settings.minimumY, settings.maximumY);
        rotationY = Mathf.Clamp(rotationY, settings.minimumX, settings.maximumX);
    }

    void CalculateVirtualSpringPhysics()
    {
        Vector3 currentCarVelocity = carRigidbody.linearVelocity;

        Vector3 carAcceleration = (currentCarVelocity - lastCarVelocity) / Time.deltaTime;
        lastCarVelocity = currentCarVelocity;

        Vector3 localAcceleration = headAnchor.InverseTransformDirection(carAcceleration);

        Vector3 gForceForceInput = new Vector3(
            -localAcceleration.x * settings.lateralG,
            -localAcceleration.y * settings.verticalG,
            -localAcceleration.z * settings.longitudinalG
        );

        // Hooke's Law + Damping Equation
        Vector3 springForce = -settings.stiffness * virtualHeadPosition;
        Vector3 dampingForce = -settings.damping * virtualVelocity;
        Vector3 netAcceleration = springForce + dampingForce + gForceForceInput;

        virtualVelocity += netAcceleration * Time.deltaTime;
        virtualHeadPosition += virtualVelocity * Time.deltaTime;

        virtualHeadPosition = Vector3.ClampMagnitude(virtualHeadPosition, settings.maxDisplacement);

        Vector3 worldHeadOffset = headAnchor.TransformDirection(virtualHeadPosition);
        transform.position = headAnchor.position + worldHeadOffset;

        // Apply base car orientation combined with clamped mouse look axes
        Quaternion baseCarRotation = headAnchor.rotation;
        Quaternion mouseLookRotation = Quaternion.Euler(rotationX, rotationY, 0f);
        transform.rotation = baseCarRotation * mouseLookRotation;
    }
}