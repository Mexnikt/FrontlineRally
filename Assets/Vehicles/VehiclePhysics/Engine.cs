using UnityEngine;

public class Engine : MonoBehaviour
{
    public EngineSettings settings;
    public Transmission transmission;

    [Header("Audio Sources (Assign in Inspector)")]
    public AudioSource[] unloadedSources;
    public AudioSource[] loadedSources;

    [Header("Real-time Telemetry (Read Only)")]
    public float currentRPM;
    public float currentTorque;
    public float currentPower;

    [Header("Engine State")]
    [Range(0f, 1f)]
    public float throttleInput = 0f;
    [Range(0f, 1f)]
    public float currentLoadVolume = 0f;
    [Range(0f, 1f)]
    public float simulatedLoad = 1f;

    private PlayerControls controls;
    private bool isRevLimiting = false;
    private float activeMaxRPM; // <-- ADDED: Tracks the true redline for the current gear

    void Awake()
    {
        controls = new PlayerControls();
    }

    void OnEnable() => controls.Driver.Enable();
    void OnDisable() => controls.Driver.Disable();

    void Start()
    {
        currentRPM = settings.idleRPM;

        StartAudioBank(unloadedSources);
        StartAudioBank(loadedSources);
    }

    void Update()
    {
        if (settings == null) return;

        Vector2 moveInput = controls.Driver.Move.ReadValue<Vector2>();
        float targetThrottle = Mathf.Clamp01(moveInput.y);

        if (transmission != null && transmission.isShifting)
        {
            targetThrottle = 0f;
        }

        float mappedResponseSpeed = Mathf.Lerp(2f, 15f, settings.pedalResponse);
        throttleInput = Mathf.MoveTowards(throttleInput, targetThrottle, Time.deltaTime * mappedResponseSpeed);

        UpdateEngineAudio();
    }

    void FixedUpdate()
    {
        if (settings == null) return;

        SimulateEngineDynamics();
        CalculatePerformance();
    }

    private void SimulateEngineDynamics()
    {
        // 1. Establish the redline
        activeMaxRPM = settings.maxRPM;
        if (transmission != null && transmission.currentGear == -1)
        {
            activeMaxRPM = Mathf.Min(settings.maxRPM, 2800f);
        }

        float targetRPM = Mathf.Lerp(settings.idleRPM, activeMaxRPM + 100f, throttleInput);
        float baseRevSpeed = settings.engineInertia * settings.pedalResponse * Time.fixedDeltaTime;
        float revSpeed = Mathf.Lerp(baseRevSpeed * 2.5f, baseRevSpeed, simulatedLoad);

        // --- REV LIMITER LOGIC ---
        if (isRevLimiting)
        {
            currentRPM -= (settings.engineInertia * Time.fixedDeltaTime * 1.5f);

            if (currentRPM <= activeMaxRPM - settings.revLimiterDrop)
            {
                isRevLimiting = false;
            }
        }
        else
        {
            // Only naturally rev if the transmission isn't fully locking our speed
            if (simulatedLoad < 1f)
            {
                currentRPM = Mathf.MoveTowards(currentRPM, targetRPM, revSpeed);
            }

            // If the wheels OR the natural revving push us over the limit, trigger the limiter!
            if (currentRPM >= activeMaxRPM)
            {
                isRevLimiting = true;
            }
        }

        if (currentRPM < settings.idleRPM) currentRPM = settings.idleRPM;
    }

    private void CalculatePerformance()
    {
        // --- 1. ENGINE BRAKING ---
        // When throttle is 0, the engine acts as a giant air pump and resists rotation.
        // We apply 15% of max torque as a negative drag force.
        float engineBrakingTorque;
        if (currentRPM > settings.idleRPM + 250)
        {
            engineBrakingTorque = -settings.torque * 0.15f;
        }
        else
        {
            engineBrakingTorque = 0f;
        }
        // --- 2. PHYSICAL FUEL CUT ---
        // If we hit the rev limiter, immediately drop torque to simulate a fuel cut.
        if (isRevLimiting || currentRPM > activeMaxRPM)
        {
            currentTorque = engineBrakingTorque;
        }
        else
        {
            // Blend smoothly between engine braking (0 throttle) and applied power (1 throttle)
            float rpmPercentage = currentRPM / settings.maxRPM;
            float torqueCapacity = settings.torqueCurve != null ? settings.torqueCurve.Evaluate(rpmPercentage) * settings.torque : settings.torque;

            currentTorque = Mathf.Lerp(engineBrakingTorque, torqueCapacity, throttleInput);
        }

        currentPower = (currentTorque * currentRPM) / 5252f;
    }

    #region Custom Mapped Audio System

    private void StartAudioBank(AudioSource[] sources)
    {
        foreach (var src in sources)
        {
            if (src != null)
            {
                src.loop = true;
                src.volume = 0f;
                if (!src.isPlaying) src.Play();
            }
        }
    }

    private void UpdateEngineAudio()
    {
        if (settings.clipRPMs == null || settings.clipRPMs.Length < 2) return;

        currentLoadVolume = throttleInput;

        int lowerIndex = 0;
        int upperIndex = 0;
        float blendFactor = 0f;

        for (int i = 0; i < settings.clipRPMs.Length - 1; i++)
        {
            if (currentRPM >= settings.clipRPMs[i] && currentRPM <= settings.clipRPMs[i + 1])
            {
                lowerIndex = i;
                upperIndex = i + 1;

                float rpmRange = settings.clipRPMs[upperIndex] - settings.clipRPMs[lowerIndex];
                blendFactor = (currentRPM - settings.clipRPMs[lowerIndex]) / Mathf.Max(1f, rpmRange);
                break;
            }
        }

        if (currentRPM >= settings.clipRPMs[settings.clipRPMs.Length - 1])
        {
            lowerIndex = settings.clipRPMs.Length - 1;
            upperIndex = lowerIndex;
            blendFactor = 0f;
        }

        ProcessAudioBank(unloadedSources, lowerIndex, upperIndex, blendFactor, 1f - currentLoadVolume);
        ProcessAudioBank(loadedSources, lowerIndex, upperIndex, blendFactor, currentLoadVolume);
    }

    private void ProcessAudioBank(AudioSource[] sources, int lowerIndex, int upperIndex, float blendFactor, float masterBankVolume)
    {
        if (sources == null || sources.Length == 0) return;

        for (int i = 0; i < sources.Length; i++)
        {
            if (sources[i] == null) continue;

            float targetVolume = 0f;

            if (i == lowerIndex) targetVolume = (1f - blendFactor) * masterBankVolume;
            else if (i == upperIndex) targetVolume = blendFactor * masterBankVolume;

            float clipNativeRPM = (i < settings.clipRPMs.Length) ? settings.clipRPMs[i] : settings.idleRPM;
            float targetPitch = currentRPM / Mathf.Max(1f, clipNativeRPM);

            sources[i].volume = targetVolume;
            sources[i].pitch = Mathf.Clamp(targetPitch, 0.6f, 2f);
        }
    }

    #endregion

    public float GetCurrentTorque() => currentTorque;

    // --- REMOVED HARD CLAMP --- 
    // Allow the true wheel speed to reflect on the engine so the fuel cut logic can catch over-revving
    public void ForceRPM(float transmissionRPM) => currentRPM = transmissionRPM;
}