using UnityEngine;

public class Engine : MonoBehaviour
{
    public EngineSettings settings;
    public Transmission transmission;

    [Header("Reverse Speed Limiter")]
    [Tooltip("Assign the main car Rigidbody here")]
    public Rigidbody vehicleRb; 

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
    private float activeMaxRPM;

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
        // --- CHANGE 1: REMOVED BACKWARD RPM LIMIT ---
        // The engine is now allowed to freely rev to its true maxRPM even in reverse.
        // We will restrict the speed via torque in the CalculatePerformance method instead.
        activeMaxRPM = settings.maxRPM;

        float targetRPM = Mathf.Lerp(settings.idleRPM, activeMaxRPM + 100f, throttleInput);
        float baseRevSpeed = settings.engineInertia * settings.pedalResponse * Time.fixedDeltaTime;
        float revSpeed = Mathf.Lerp(baseRevSpeed * 2.5f, baseRevSpeed, simulatedLoad);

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
            if (simulatedLoad < 1f)
            {
                currentRPM = Mathf.MoveTowards(currentRPM, targetRPM, revSpeed);
            }

            if (currentRPM >= activeMaxRPM)
            {
                isRevLimiting = true;
            }
        }

        if (currentRPM < settings.idleRPM) currentRPM = settings.idleRPM;
    }

    private void CalculatePerformance()
    {
        float engineBrakingTorque;
        if (currentRPM > settings.idleRPM + 250)
        {
            engineBrakingTorque = -settings.torque * 0.15f;
        }
        else
        {
            engineBrakingTorque = 0f;
        }

        if (isRevLimiting || currentRPM > activeMaxRPM)
        {
            currentTorque = engineBrakingTorque;
        }
        else
        {
            float rpmPercentage = currentRPM / settings.maxRPM;
            float torqueCapacity = settings.torqueCurve != null ? settings.torqueCurve.Evaluate(rpmPercentage) * settings.torque : settings.torque;

            currentTorque = Mathf.Lerp(engineBrakingTorque, torqueCapacity, throttleInput);

            // --- CHANGE 2: SOFT SPEED-BASED REVERSE LIMITER ---
            if (transmission != null && transmission.currentGear == -1 && vehicleRb != null)
            {
                // Get the physical speed of the car moving backward
                Vector3 localVelocity = vehicleRb.transform.InverseTransformDirection(vehicleRb.linearVelocity);
                float reverseSpeedKPH = -localVelocity.z * 3.6f; 

                if (reverseSpeedKPH > 0f)
                {
                    // Start fading out the torque 5 KPH before we hit the max speed.
                    // This prevents the bang-bang jerk and holds the car at a steady velocity.
                    float fadeStart = settings.backwardMaxSpeed - 5f;
                    float reversePowerMux = 1f - Mathf.Clamp01((reverseSpeedKPH - fadeStart) / 5f);
                    
                    // Only restrict positive driving torque; leave engine braking fully intact
                    if (currentTorque > 0f)
                    {
                        currentTorque *= reversePowerMux;
                    }
                }
            }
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

    public void ForceRPM(float transmissionRPM) => currentRPM = transmissionRPM;
}