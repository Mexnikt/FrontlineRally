using UnityEngine;

public class Transmission : MonoBehaviour
{
    public TransmissionSettings settings;
    public Engine engine;
    public AudioSource audioSource;

    [Header("Real-time Telemetry")]
    public int currentGear = 1; // -1 = Reverse, 0 = Neutral, 1+ = Forward Gears
    public float outputTorque;
    public bool isShifting = false;

    [Header("Clutch Simulation")]
    [Range(0f, 1f)]
    public float clutchEngagement = 1f;
    public float clutchReengageSpeed = 5f;

    [Header("Drivetrain Smoothing (Anti-Jitter)")]
    [Tooltip("Lower = Smoother but looser. Higher = Tighter but more prone to physics jitter.")]
    public float drivetrainDamping = 12f;
    private float smoothedWheelRPM;

    [Header("Two-Way RPM Tracking")]
    public float currentInRPM;
    public float currentOutRPM;

    private PlayerControls controls;
    private float shiftTimer = 0f;
    private float autoShiftCooldownTimer = 0f;

    void Awake()
    {
        controls = new PlayerControls();
    }

    void OnEnable() => controls.Driver.Enable();
    void OnDisable() => controls.Driver.Disable();

    void Update()
    {
        if (settings == null || engine == null) return;
        if (audioSource != null)
        {
            audioSource.pitch = Mathf.Lerp(0.8f, 1.2f, (float)currentGear / settings.gearRatios.Length) * (engine.currentRPM / engine.settings.maxRPM);
            audioSource.volume = currentOutRPM > 0f ? 1f : 0f;
        }

        HandleManualShiftingInput();
        ProcessShiftingTimer();
    }

    void FixedUpdate()
    {
        if (settings == null || engine == null) return;

        CalculateTorqueOutput();

        // Tick down the automatic shift cooldown
        if (autoShiftCooldownTimer > 0f) autoShiftCooldownTimer -= Time.fixedDeltaTime;

        if (settings.automatic && !isShifting && currentGear > 0 && autoShiftCooldownTimer <= 0f)
        {
            ProcessAutomaticShifting();
        }
    }

    public void SupportWheelRPMFeedback(float averageWheelRPM)
    {
        // 1. DRIVETRAIN DAMPER: Smooth the incoming RPM to eliminate physics jitter
        smoothedWheelRPM = Mathf.Lerp(smoothedWheelRPM, averageWheelRPM, Time.fixedDeltaTime * drivetrainDamping);
        currentOutRPM = smoothedWheelRPM;

        // NEUTRAL: Disconnected from wheels. Engine handles its own idle/rev mechanics
        if (currentGear == 0)
        {
            engine.simulatedLoad = 0f;
            currentInRPM = engine.currentRPM;
            clutchEngagement = 0f;
            return;
        }

        float activeGearRatio = (currentGear == -1) ? settings.reverseGearRatio : settings.gearRatios[currentGear - 1];
        float totalRatio = activeGearRatio * settings.finalDriveRatio;

        // This calculates exactly what RPM the engine NEEDS to be at for the current (new) gear
        float calculatedEngineRPM = Mathf.Abs(currentOutRPM * totalRatio);

        // --- FIXED: HARD CLAMP ---
        // Prevent the calculated RPM from dropping below idle or exploding past the redline
        calculatedEngineRPM = Mathf.Clamp(calculatedEngineRPM, engine.settings.idleRPM, engine.settings.maxRPM);

        // MID-SHIFT: Clutch is pulled open
        if (isShifting)
        {
            engine.simulatedLoad = 0f;
            clutchEngagement = 0f;

            // --- ACTIVE REV MATCHING ---
            engine.ForceRPM(Mathf.MoveTowards(engine.currentRPM, calculatedEngineRPM, 8000f * Time.fixedDeltaTime));

            currentInRPM = engine.currentRPM;
            return;
        }

        // CLUTCH RE-ENGAGEMENT: Blends engine speed with drivetrain speed smoothly
        if (clutchEngagement < 1f)
        {
            clutchEngagement = Mathf.MoveTowards(clutchEngagement, 1f, Time.fixedDeltaTime * clutchReengageSpeed);

            // 2. NON-LINEAR CLUTCH: Use SmoothStep to simulate a realistic clutch "bite point"
            float clutchBiteCurve = Mathf.SmoothStep(0f, 1f, clutchEngagement);

            float blendedRPM = Mathf.Lerp(engine.currentRPM, calculatedEngineRPM, clutchBiteCurve);

            engine.simulatedLoad = clutchBiteCurve;
            currentInRPM = blendedRPM;
            engine.ForceRPM(currentInRPM);
        }
        else
        {
            engine.simulatedLoad = 1f;
            currentInRPM = calculatedEngineRPM;
            engine.ForceRPM(currentInRPM);
        }
    }

    private void CalculateTorqueOutput()
    {
        float rawEngineTorque = engine.GetCurrentTorque();

        if (currentGear == 0 || isShifting)
        {
            outputTorque = 0f;
            return;
        }

        float activeGearRatio = (currentGear == -1) ? settings.reverseGearRatio : settings.gearRatios[currentGear - 1];
        float totalRatio = activeGearRatio * settings.finalDriveRatio;

        // Apply the SmoothStep curve here as well so torque doesn't snap instantly
        float clutchBiteCurve = Mathf.SmoothStep(0f, 1f, clutchEngagement);
        outputTorque = rawEngineTorque * totalRatio * clutchBiteCurve;
    }

    private void HandleManualShiftingInput()
    {
        if (isShifting) return;

        if (controls.Driver.ShiftUp.triggered)
        {
            InitiateShift(1);
        }
        else if (controls.Driver.ShiftDown.triggered)
        {
            InitiateShift(-1);
        }
    }

    private void ProcessAutomaticShifting()
    {
        float currentShiftPoint = Mathf.Lerp(settings.ecoShiftRPM, settings.sportShiftRPM, engine.throttleInput);

        if (engine.currentRPM > currentShiftPoint)
        {
            InitiateShift(1);
        }
        else if (engine.currentRPM < settings.downshiftRPM && currentGear > 1)
        {
            InitiateShift(-1);
        }
    }

    private void InitiateShift(int direction)
    {
        int targetGear = currentGear + direction;

        // Safeguard bounds check (-1 is Reverse, 0 is Neutral, max is top gear)
        if (targetGear > settings.gearRatios.Length || targetGear < -1) return;

        currentGear = targetGear;
        isShifting = true;
        clutchEngagement = 0f;
        shiftTimer = settings.shiftTime;

        // 3. SHIFT COOLDOWN: Prevent the auto-gearbox from instantly shifting again for 1 second
        autoShiftCooldownTimer = settings.shiftTime + 1.0f;
    }

    private void ProcessShiftingTimer()
    {
        if (!isShifting) return;

        shiftTimer -= Time.deltaTime;
        if (shiftTimer <= 0f)
        {
            isShifting = false;
        }
    }
}