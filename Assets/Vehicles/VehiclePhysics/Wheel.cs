using UnityEngine;
using UnityEngine.InputSystem;

public class VehicleWheelDrive : MonoBehaviour
{
    [Header("Dependencies")]
    public Transmission transmission;
    public FannedRaycastSuspension suspension;
    public WheelSettings settings;

    [Header("Audio Configurations")]
    [Tooltip("Add a dedicated AudioSource here for the tyre screech. It should have 'Loop' checked and 'Play On Awake' unchecked.")]
    [SerializeField] private AudioSource screechSource;
    [SerializeField] private float screechFadeSpeed = 5f;

    [Header("Wheel Configuration")]
    [Tooltip("Check these boxes to decide which wheels can steer")]
    public bool[] steerableWheels;
    [Tooltip("Check these boxes to decide which wheels receive engine power")]
    public bool[] drivableWheels;

    [Header("Friction Memory (Integration)")]
    public bool useIntegration = true;
    public float relaxLng = 0.1f;
    public float relaxLat = 0.1f;
    public float vLow = 0.2f;
    public float lngMu = 1.0f;
    public float latMu = 1.0f;

    [Tooltip("X-axis: Slip Ratio (0 to 1). Y-axis: Friction Multiplier (0 to 1)")]
    public AnimationCurve lngSlipCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);
    public AnimationCurve latSlipCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    public float[] lngSlips;
    public float[] latSlips;

    [Header("Real-time Telemetry")]
    public float currentVehicleSpeedKPH;
    public float totalCalculatedWheelRPM;
    public float currentSteerAngle;

    [Header("Individual Wheel Data")]
    public float[] wheelRPMs;
    public bool[] wheelSlippingStates;

    private Rigidbody rb;
    private PlayerControls controls;
    private float[] visualRotationAngles;
    private bool[] wasGroundedLastFrame;
    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        controls = new PlayerControls();
    }

    void OnEnable() => controls.Driver.Enable();
    void OnDisable() => controls.Driver.Disable();

    void Start()
    {
        if (suspension != null && suspension.rayAnchors != null)
        {
            int numWheels = suspension.rayAnchors.Length;
            wheelSlippingStates = new bool[numWheels];
            visualRotationAngles = new float[numWheels];
            wheelRPMs = new float[numWheels];

            lngSlips = new float[numWheels];
            latSlips = new float[numWheels];

            wasGroundedLastFrame = new bool[numWheels];

            if (steerableWheels.Length != numWheels) steerableWheels = new bool[numWheels];
            if (drivableWheels.Length != numWheels)
            {
                drivableWheels = new bool[numWheels];
                for (int i = 0; i < numWheels; i++) drivableWheels[i] = true;
            }
        }
        if (screechSource != null && settings != null && settings.screech != null)
        {
            screechSource.clip = settings.screech;
            screechSource.loop = true;
            screechSource.volume = 0f;
        }
    }

    void Update()
    {
        if (suspension == null || suspension.visualWheels == null || settings == null) return;
        HandleVisualWheelTransforms();
        HandleScreechAudio();
    }

    void FixedUpdate()
    {
        if (transmission == null || suspension == null || suspension.rayAnchors == null || settings == null) return;

        Vector3 localVelocity = transform.InverseTransformDirection(rb.linearVelocity);
        currentVehicleSpeedKPH = localVelocity.z * 3.6f;

        ProcessSteering();

        Vector2 moveInput = controls.Driver.Move.ReadValue<Vector2>();
        float brakeInput = Mathf.Clamp01(-moveInput.y);

        float totalTorque = transmission.outputTorque;
        int drivenWheelCount = 0;
        foreach (bool isDriven in drivableWheels) { if (isDriven) drivenWheelCount++; }
        float torquePerDrivenWheel = (drivenWheelCount > 0) ? totalTorque / drivenWheelCount : 0f;

        for (int i = 0; i < suspension.rayAnchors.Length; i++)
        {
            ProcessWheelForces(suspension.rayAnchors[i], i, torquePerDrivenWheel, brakeInput);
        }

        float avgDrivenRPM = 0f;
        for (int i = 0; i < suspension.rayAnchors.Length; i++)
        {
            if (drivableWheels[i]) avgDrivenRPM += wheelRPMs[i];
        }
        if (drivenWheelCount > 0) avgDrivenRPM /= drivenWheelCount;

        totalCalculatedWheelRPM = Mathf.Abs(avgDrivenRPM);
        transmission.SupportWheelRPMFeedback(totalCalculatedWheelRPM);
    }

    private void ProcessSteering()
    {
        Vector2 moveInput = controls.Driver.Move.ReadValue<Vector2>();
        float steerInput = moveInput.x;

        float targetAngle = steerInput * settings.maxSteeringAngle;
        currentSteerAngle = Mathf.MoveTowardsAngle(currentSteerAngle, targetAngle, settings.steerSpeed * Time.fixedDeltaTime);

        for (int i = 0; i < suspension.rayAnchors.Length; i++)
        {
            if (steerableWheels[i])
            {
                // Simple Ackermann approximation
                // If turning right (positive angle), the left wheel (x < 0) is on the outside, so it turns slightly less.
                float localX = suspension.rayAnchors[i].localPosition.x;
                float ackermannMultiplier = 1f;

                if (currentSteerAngle > 0.1f && localX < 0) ackermannMultiplier = 0.85f; // Outside wheel turns 15% less
                else if (currentSteerAngle < -0.1f && localX > 0) ackermannMultiplier = 0.85f; 

                float finalAngle = currentSteerAngle * ackermannMultiplier;
                suspension.rayAnchors[i].localRotation = Quaternion.Euler(0f, finalAngle, 0f);
            }
            else
            {
                suspension.rayAnchors[i].localRotation = Quaternion.identity;
            }
        }
    }

    private void ProcessWheelForces(Transform anchor, int index, float availableTorque, float brakeInput)
    {
        Vector3 wheelVelocity = rb.GetPointVelocity(anchor.position);
        float contactLngVelocity = Vector3.Dot(wheelVelocity, anchor.forward);
        float contactLatVelocity = Vector3.Dot(wheelVelocity, anchor.right);

        bool isGrounded = Physics.Raycast(anchor.position, -anchor.up, out RaycastHit hit, suspension.settings.maxLength);

        // Move Torque calculation UP so airborne wheels can use it
        float gearDir = (transmission.currentGear == -1) ? -1f : (transmission.currentGear == 0) ? 0f : 1f;
        float appliedTorque = drivableWheels[index] ? availableTorque * gearDir : 0f;

        if (!isGrounded)
        {
            lngSlips[index] = 0f;
            latSlips[index] = 0f;
            wheelSlippingStates[index] = false;

            if (brakeInput > 0.05f)
            {
                wheelRPMs[index] = Mathf.MoveTowards(wheelRPMs[index], 0f, 1000f * Time.fixedDeltaTime);
            }
            else
            {
                // Apply Engine Torque in the air
                float wheelInertia = 2.5f;
                float angularAcceleration = appliedTorque / wheelInertia;
                float targetRPM = wheelRPMs[index] + (angularAcceleration * Time.fixedDeltaTime) * 9.55f;

                if (Mathf.Abs(appliedTorque) > 0.1f)
                    wheelRPMs[index] = Mathf.Lerp(wheelRPMs[index], targetRPM, 15f * Time.fixedDeltaTime);
                else
                    wheelRPMs[index] = Mathf.MoveTowards(wheelRPMs[index], 0f, 15f * Time.fixedDeltaTime); // bearing drag
            }
            wasGroundedLastFrame[index] = false;
            return;
        }

        // TOUCHDOWN MOMENTUM DAMPENING
        if (!wasGroundedLastFrame[index])
        {
            float targetGroundRPM = (contactLngVelocity / (2f * Mathf.PI * settings.wheelRadius)) * 60f;
            wheelRPMs[index] = Mathf.Lerp(wheelRPMs[index], targetGroundRPM, 0.85f);
        }
        wasGroundedLastFrame[index] = true;

        float wheelSurfaceSpeed = (wheelRPMs[index] / 60f) * (2f * Mathf.PI * settings.wheelRadius);
        float vWheelDelta = wheelSurfaceSpeed - contactLngVelocity;

        // --- FIX 1: Split Denominators ---
        // denomLng stays small (0.2f) so you get sharp tire bite when launching.
        // denomLat is raised (1.5f) to completely suppress the low-speed Y-axis wobble.
        float denomLng = Mathf.Max(Mathf.Abs(contactLngVelocity), 0.2f);
        float denomLat = Mathf.Max(Mathf.Abs(contactLngVelocity), 1.5f);
        
        float lngSlipRatio = Mathf.Clamp(vWheelDelta / denomLng, -1f, 1f);
        float latSlipRatio = Mathf.Clamp(contactLatVelocity / denomLat, -1f, 1f);

        float smoothLngSign = Mathf.Clamp(lngSlipRatio / 0.05f, -1f, 1f);
        float smoothLatSign = Mathf.Clamp(contactLatVelocity / 0.1f, -1f, 1f);

        // Calculate Longitudinal Target
        float lngSlipTarget = lngSlipCurve.Evaluate(Mathf.Abs(lngSlipRatio)) * smoothLngSign * lngMu;
        if (Mathf.Abs(contactLngVelocity) < vLow && brakeInput > 0f)
        {
            lngSlipTarget = -contactLngVelocity / vLow;
        }

        // Calculate Lateral Target
        float latSlipTarget = latSlipCurve.Evaluate(Mathf.Abs(latSlipRatio)) * -smoothLatSign * latMu;

        // --- FIX 2: Prevent Integrator Freeze ---
        if (useIntegration)
        {
            // Enforcing a minimum 0.5f threshold ensures that even at a dead stop, 
            // trapped lateral forces can bleed out to 0, stopping the wobble.
            float integrationSpeed = Mathf.Max(Mathf.Abs(contactLngVelocity), Mathf.Abs(wheelSurfaceSpeed), 0.5f);
            
            float lngCoeff = Mathf.Clamp01(integrationSpeed / relaxLng * Time.fixedDeltaTime);
            lngSlips[index] += (lngSlipTarget - lngSlips[index]) * lngCoeff;

            float latCoeff = Mathf.Clamp01(integrationSpeed / relaxLat * Time.fixedDeltaTime);
            latSlips[index] += (latSlipTarget - latSlips[index]) * latCoeff;
        }
        else
        {
            lngSlips[index] = lngSlipTarget;
            latSlips[index] = latSlipTarget;
        }

        float massPerWheel = rb.mass / suspension.rayAnchors.Length;
        float normalForce = massPerWheel * 9.81f;

        float finalLngForce = lngSlips[index] * normalForce * (settings.longetudenalGripStiffness * 0.1f);
        float finalLatForce = latSlips[index] * normalForce * (settings.lateralGripStiffness * 0.1f);

        rb.AddForceAtPosition(anchor.forward * finalLngForce + anchor.right * finalLatForce, anchor.position);

        // UPDATE WHEEL RPM
        float rawFrictionTorque = finalLngForce * settings.wheelRadius;
        float maxFrictionLimit = Mathf.Abs(appliedTorque) + 200f;
        float frictionTorque = Mathf.Clamp(rawFrictionTorque, -maxFrictionLimit, maxFrictionLimit);

        float netTorque = appliedTorque - frictionTorque;

        if (brakeInput > 0.05f && Mathf.Abs(contactLngVelocity) < 0.2f)
        {
            wheelRPMs[index] = 0f;
        }
        else if (brakeInput > 0.05f)
        {
            wheelRPMs[index] = Mathf.MoveTowards(wheelRPMs[index], 0f, 1000f * Time.fixedDeltaTime);
        }
        else
        {
            float wheelInertia = 2.5f;
            float angularAcceleration = netTorque / wheelInertia;

            float targetRPM = wheelRPMs[index] + (angularAcceleration * Time.fixedDeltaTime) * 9.55f;
            wheelRPMs[index] = Mathf.Lerp(wheelRPMs[index], targetRPM, 15f * Time.fixedDeltaTime);
        }

        wheelSlippingStates[index] = Mathf.Abs(lngSlipRatio) > 0.15f || Mathf.Abs(latSlipRatio) > 0.15f;
    }

    private void HandleVisualWheelTransforms()
{
    // Find the safest loop boundary to prevent out-of-range crashes
    int wheelCount = Mathf.Min(suspension.visualWheels.Length, suspension.rayAnchors.Length);

    for (int i = 0; i < wheelCount; i++)
    {
        GameObject visualW = suspension.visualWheels[i];
        Transform anchor = suspension.rayAnchors[i];

        if (visualW == null || anchor == null) continue;

        // Calculate and clamp the rolling rotation angle
        float degreesPerSecond = wheelRPMs[i] * 6f;
        visualRotationAngles[i] += degreesPerSecond * Time.deltaTime;
        visualRotationAngles[i] %= 360f;

        visualW.transform.rotation = anchor.rotation * Quaternion.Euler(visualRotationAngles[i], 0f, 0f);
    }
}

    private void HandleScreechAudio()
    {
        if (screechSource == null || settings == null || settings.screech == null) return;

        bool anyWheelSlipping = false;
        float maximumSlipValue = 0f;

        for (int i = 0; i < wheelSlippingStates.Length; i++)
        {
            if (wheelSlippingStates[i])
            {
                anyWheelSlipping = true;

                float combinedSlip = Mathf.Max(Mathf.Abs(lngSlips[i]), Mathf.Abs(latSlips[i]));
                if (combinedSlip > maximumSlipValue) maximumSlipValue = combinedSlip;
            }
        }

        if (anyWheelSlipping && currentVehicleSpeedKPH > 3f)
        {
            if (!screechSource.isPlaying) screechSource.Play();

            float targetVolume = Mathf.Clamp(maximumSlipValue, 0.1f, 1.0f);
            screechSource.volume = Mathf.MoveTowards(screechSource.volume, targetVolume, screechFadeSpeed * Time.deltaTime);
            screechSource.pitch = Mathf.Lerp(0.9f, 1.1f, currentVehicleSpeedKPH / 120f);
        }
        else
        {
            screechSource.volume = Mathf.MoveTowards(screechSource.volume, 0f, screechFadeSpeed * 1.5f * Time.deltaTime);

            if (screechSource.volume <= 0.01f && screechSource.isPlaying)
            {
                screechSource.Stop();
            }
        }
    }
}