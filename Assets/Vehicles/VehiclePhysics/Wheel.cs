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

    // --- INTEGRATION FIELDS (From Snippet) ---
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
                suspension.rayAnchors[i].localRotation = Quaternion.Euler(0f, currentSteerAngle, 0f);
            else
                suspension.rayAnchors[i].localRotation = Quaternion.identity;
        }
    }

    private void ProcessWheelForces(Transform anchor, int index, float availableTorque, float brakeInput)
    {
        Vector3 wheelVelocity = rb.GetPointVelocity(anchor.position);
        float contactLngVelocity = Vector3.Dot(wheelVelocity, anchor.forward);
        float contactLatVelocity = Vector3.Dot(wheelVelocity, anchor.right);

        bool isGrounded = Physics.Raycast(anchor.position, -anchor.up, out RaycastHit hit, suspension.settings.maxLength);

        if (!isGrounded)
        {
            lngSlips[index] = 0f;
            latSlips[index] = 0f;
            wheelSlippingStates[index] = false;

            if (brakeInput > 0.05f) wheelRPMs[index] = Mathf.MoveTowards(wheelRPMs[index], 0f, 1000f * Time.fixedDeltaTime);
            else wheelRPMs[index] = Mathf.MoveTowards(wheelRPMs[index], 0f, 15f * Time.fixedDeltaTime);
            return;
        }

        float wheelSurfaceSpeed = (wheelRPMs[index] / 60f) * (2f * Mathf.PI * settings.wheelRadius);
        float vWheelDelta = wheelSurfaceSpeed - contactLngVelocity;

        float denom = Mathf.Max(Mathf.Abs(contactLngVelocity), 0.1f);
        float lngSlipRatio = Mathf.Clamp(vWheelDelta / denom, -1f, 1f);
        float latSlipRatio = Mathf.Clamp(contactLatVelocity / denom, -1f, 1f);

        float smoothLngSign = Mathf.Clamp(lngSlipRatio / 0.05f, -1f, 1f);
        float smoothLatSign = Mathf.Clamp(contactLatVelocity / 0.1f, -1f, 1f);

        float lngSlipTarget = lngSlipCurve.Evaluate(Mathf.Abs(lngSlipRatio)) * smoothLngSign * lngMu;
        if (Mathf.Abs(contactLngVelocity) < vLow && brakeInput > 0f)
        {
            lngSlipTarget = -contactLngVelocity / vLow;
        }

        if (useIntegration)
        {
            float lngCoeff = Mathf.Clamp01(Mathf.Abs(vWheelDelta) / relaxLng * Time.fixedDeltaTime);
            lngSlips[index] += (lngSlipTarget - lngSlips[index]) * lngCoeff;
        }
        else lngSlips[index] = lngSlipTarget;

        float latSlipTarget = latSlipCurve.Evaluate(Mathf.Abs(latSlipRatio)) * -smoothLatSign * latMu;
        if (useIntegration)
        {
            float latCoeff = Mathf.Clamp01(Mathf.Abs(contactLatVelocity) / relaxLat * Time.fixedDeltaTime);
            latSlips[index] += (latSlipTarget - latSlips[index]) * latCoeff;
        }
        else latSlips[index] = latSlipTarget;

        float massPerWheel = rb.mass / suspension.rayAnchors.Length;
        float normalForce = massPerWheel * 9.81f;

        float finalLngForce = lngSlips[index] * normalForce * (settings.longetudenalGripStiffness * 0.1f);
        float finalLatForce = latSlips[index] * normalForce * (settings.lateralGripStiffness * 0.1f);

        rb.AddForceAtPosition(anchor.forward * finalLngForce + anchor.right * finalLatForce, anchor.position);

        // --- 4. UPDATE WHEEL RPM ---
        float gearDir = (transmission.currentGear == -1) ? -1f : (transmission.currentGear == 0) ? 0f : 1f;
        float appliedTorque = drivableWheels[index] ? availableTorque * gearDir : 0f;

        // FIX 1: Clamp the friction torque. This prevents the physics engine from calculating 
        // an impossibly high friction force that instantly stops the wheel and causes RPM jitter.
        float rawFrictionTorque = finalLngForce * settings.wheelRadius;
        float maxFrictionLimit = Mathf.Abs(appliedTorque) + 200f; // Allow some overhead, but cap it
        float frictionTorque = Mathf.Clamp(rawFrictionTorque, -maxFrictionLimit, maxFrictionLimit);

        float netTorque = appliedTorque - frictionTorque;

        // FIX 2: Total rest stabilization
        if (brakeInput > 0.05f && Mathf.Abs(contactLngVelocity) < 0.2f)
        {
            wheelRPMs[index] = 0f;

            // If we are braked, nearly stopped, and not applying gas, forcefully bleed 
            // the Rigidbody's velocity. This acts like an electronic parking brake and kills the resting shake.
            if (appliedTorque == 0)
            {
                rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, Vector3.zero, Time.fixedDeltaTime * 2.5f);
                rb.angularVelocity = Vector3.Lerp(rb.angularVelocity, Vector3.zero, Time.fixedDeltaTime * 2.5f);
            }
        }
        else if (brakeInput > 0.05f)
        {
            wheelRPMs[index] = Mathf.MoveTowards(wheelRPMs[index], 0f, 1000f * Time.fixedDeltaTime);
        }
        else
        {
            float wheelInertia = 2.5f;
            float angularAcceleration = netTorque / wheelInertia;

            // FIX 3: Low-Pass Filter on Acceleration. 
            // Instead of instantly adding the delta RPM, we Lerp towards it. 
            // This completely smooths out the high-frequency ping-pong jitter on the UI and visual wheels.
            float targetRPM = wheelRPMs[index] + (angularAcceleration * Time.fixedDeltaTime) * 9.55f;
            wheelRPMs[index] = Mathf.Lerp(wheelRPMs[index], targetRPM, 15f * Time.fixedDeltaTime);
        }

        wheelSlippingStates[index] = Mathf.Abs(lngSlipRatio) > 0.15f || Mathf.Abs(latSlipRatio) > 0.15f;
    }

    private void HandleVisualWheelTransforms()
    {
        for (int i = 0; i < suspension.visualWheels.Length; i++)
        {
            GameObject visualW = suspension.visualWheels[i];
            Transform anchor = suspension.rayAnchors[i];

            if (visualW == null || anchor == null) continue;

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

        // Loop through all wheels to verify if any are sliding and record the worst slide
        for (int i = 0; i < wheelSlippingStates.Length; i++)
        {
            if (wheelSlippingStates[i])
            {
                anyWheelSlipping = true;

                // Track how bad the slip is to modulate the volume dynamically
                float combinedSlip = Mathf.Max(Mathf.Abs(lngSlips[i]), Mathf.Abs(latSlips[i]));
                if (combinedSlip > maximumSlipValue) maximumSlipValue = combinedSlip;
            }
        }

        if (anyWheelSlipping && currentVehicleSpeedKPH > 3f)
        {
            // If it's not playing, start looping it
            if (!screechSource.isPlaying) screechSource.Play();

            // Modulate volume based on how hard the tires are breaking traction
            float targetVolume = Mathf.Clamp(maximumSlipValue, 0.1f, 1.0f);
            screechSource.volume = Mathf.MoveTowards(screechSource.volume, targetVolume, screechFadeSpeed * Time.deltaTime);

            // Slightly alter pitch based on speed to give it a realistic dynamic response
            screechSource.pitch = Mathf.Lerp(0.9f, 1.1f, currentVehicleSpeedKPH / 120f);
        }
        else
        {
            // No wheels are sliding. Smoothly fade audio out to prevent annoying instant clip cuts.
            screechSource.volume = Mathf.MoveTowards(screechSource.volume, 0f, screechFadeSpeed * 1.5f * Time.deltaTime);

            if (screechSource.volume <= 0.01f && screechSource.isPlaying)
            {
                screechSource.Stop();
            }
        }
    }
}