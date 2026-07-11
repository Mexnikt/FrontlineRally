using UnityEngine;

public class Transmission : MonoBehaviour
{
    public TransmissionSettings settings;
    public Engine engine;
    public AudioSource audioSource;

    [Header("Real-time Telemetry")]
    public int currentGear = 1;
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

        if (autoShiftCooldownTimer > 0f) autoShiftCooldownTimer -= Time.fixedDeltaTime;

        if (settings.automatic && !isShifting && currentGear > 0 && autoShiftCooldownTimer <= 0f)
        {
            ProcessAutomaticShifting();
        }
    }

    public void SupportWheelRPMFeedback(float averageWheelRPM)
    {
        smoothedWheelRPM = Mathf.Lerp(smoothedWheelRPM, averageWheelRPM, Time.fixedDeltaTime * drivetrainDamping);
        currentOutRPM = smoothedWheelRPM;

        if (currentGear == 0)
        {
            engine.simulatedLoad = 0f;
            currentInRPM = engine.currentRPM;
            clutchEngagement = 0f;
            return;
        }

        float activeGearRatio = (currentGear == -1) ? settings.reverseGearRatio : settings.gearRatios[currentGear - 1];
        float totalRatio = activeGearRatio * settings.finalDriveRatio;

        float calculatedEngineRPM = Mathf.Abs(currentOutRPM * totalRatio);
        calculatedEngineRPM = Mathf.Clamp(calculatedEngineRPM, engine.settings.idleRPM, engine.settings.maxRPM);

        if (isShifting)
        {
            engine.simulatedLoad = 0f;
            clutchEngagement = 0f;
            engine.ForceRPM(Mathf.MoveTowards(engine.currentRPM, calculatedEngineRPM, 8000f * Time.fixedDeltaTime));
            currentInRPM = engine.currentRPM;
            return;
        }

        if (clutchEngagement < 1f)
        {
            clutchEngagement = Mathf.MoveTowards(clutchEngagement, 1f, Time.fixedDeltaTime * clutchReengageSpeed);
            float clutchBiteCurve = Mathf.SmoothStep(0f, 1f, clutchEngagement);
            float blendedRPM = Mathf.Lerp(engine.currentRPM, calculatedEngineRPM, clutchBiteCurve);

            engine.simulatedLoad = clutchBiteCurve;
            currentInRPM = blendedRPM;
            engine.ForceRPM(currentInRPM);
        }
        else
        {
            // FIX: Allow the engine load to back off if we aren't applying heavy throttle,
            // preventing the engine from sounding "bogged down" when free-spinning in the air.
            float targetLoad = engine.throttleInput > 0.1f ? 1f : 0.1f;
            engine.simulatedLoad = Mathf.Lerp(engine.simulatedLoad, targetLoad, Time.fixedDeltaTime * 5f);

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

        float clutchBiteCurve = Mathf.SmoothStep(0f, 1f, clutchEngagement);
        outputTorque = rawEngineTorque * totalRatio * clutchBiteCurve;
    }

    private void HandleManualShiftingInput()
    {
        if (isShifting) return;

        if (controls.Driver.ShiftUp.triggered) ShiftToDrive();
        else if (controls.Driver.ShiftDown.triggered) ShiftToReverse();
    }

    private void ProcessAutomaticShifting()
    {
        float currentShiftPoint = Mathf.Lerp(settings.ecoShiftRPM, settings.sportShiftRPM, engine.throttleInput);

        if (engine.currentRPM > currentShiftPoint) InitiateShift(1);
        else if (engine.currentRPM < settings.downshiftRPM && currentGear > 1) InitiateShift(-1);
    }

    private void InitiateShift(int direction)
    {
        int targetGear = currentGear + direction;

        if (targetGear > settings.gearRatios.Length || targetGear < -1) return;

        currentGear = targetGear;
        isShifting = true;
        clutchEngagement = 0f;
        shiftTimer = settings.shiftTime;

        autoShiftCooldownTimer = settings.shiftTime + 1.0f;
    }

    private void ShiftToDrive()
    {
        if (currentGear >= 1) return;

        currentGear = 1;
        isShifting = true;
        clutchEngagement = 0f;
        shiftTimer = settings.shiftTime;

        autoShiftCooldownTimer = settings.shiftTime + 1.0f;
    }
    private void ShiftToReverse()
    {
        if (currentGear == -1) return;

        currentGear = -1;
        isShifting = true;
        clutchEngagement = 0f;
        shiftTimer = settings.shiftTime;

        autoShiftCooldownTimer = settings.shiftTime + 1.0f;
    }

    private void ProcessShiftingTimer()
    {
        if (!isShifting) return;

        shiftTimer -= Time.deltaTime;
        if (shiftTimer <= 0f) isShifting = false;
    }
}