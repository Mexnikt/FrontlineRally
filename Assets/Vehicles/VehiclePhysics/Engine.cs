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

    [Header("Cutscene Override")]
    [Tooltip("Check this during Timeline cutscenes to animate throttle manually")]
    public bool isCutscene = false;
    [Range(0f, 1f)]
    public float cutsceneThrottle = 0f;

    private PlayerControls controls;
    private bool isRevLimiting = false;
    private float activeMaxRPM;
    private bool wasCutscene = false; // Tracks cutscene state switches to toggle input maps

    void Awake()
    {
        controls = new PlayerControls();
    }

    void OnEnable()
    {
        // Only enable player inputs at start if we aren't starting in a cutscene
        if (!isCutscene)
        {
            controls.Driver.Enable();
        }
    }

    void OnDisable()
    {
        controls.Driver.Disable();
    }

    void Start()
    {
        currentRPM = settings.idleRPM;
        wasCutscene = isCutscene;

        StartAudioBank(unloadedSources);
        StartAudioBank(loadedSources);
    }

    void Update()
    {
        if (settings == null) return;

        // Dynamically enable/disable control map if the cutscene state changes
        HandleCutsceneInputState();

        float targetThrottle = 0f;

        if (isCutscene)
        {
            // Set throttle strictly from our Timeline keyframe slider
            targetThrottle = cutsceneThrottle;
        }
        else
        {
            // Normal player control input
            Vector2 moveInput = controls.Driver.Move.ReadValue<Vector2>();
            targetThrottle = Mathf.Clamp01(moveInput.y);
        }

        if (transmission != null && transmission.isShifting)
        {
            targetThrottle = 0f;
        }

        float mappedResponseSpeed = Mathf.Lerp(2f, 15f, settings.pedalResponse);
        throttleInput = Mathf.MoveTowards(throttleInput, targetThrottle, Time.deltaTime * mappedResponseSpeed);

        UpdateEngineAudio();
    }

    /// <summary>
    /// Actively shuts down or spins up the action map depending on isCutscene.
    /// </summary>
    private void HandleCutsceneInputState()
    {
        if (isCutscene != wasCutscene)
        {
            if (isCutscene)
            {
                controls.Driver.Disable();
                Debug.Log($"[{gameObject.name}] Cutscene Active: Disabling all driver input maps.");
            }
            else
            {
                controls.Driver.Enable();
                Debug.Log($"[{gameObject.name}] Cutscene Ended: Restoring driver control maps.");
            }
            wasCutscene = isCutscene;
        }
    }

    void FixedUpdate()
    {
        if (settings == null) return;

        SimulateEngineDynamics();
        CalculatePerformance();
    }

    private void SimulateEngineDynamics()
    {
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

            if (transmission != null && transmission.currentGear == -1 && vehicleRb != null)
            {
                Vector3 localVelocity = vehicleRb.transform.InverseTransformDirection(vehicleRb.linearVelocity);
                float reverseSpeedKPH = -localVelocity.z * 3.6f; 

                if (reverseSpeedKPH > 0f)
                {
                    float fadeStart = settings.backwardMaxSpeed - 5f;
                    float reversePowerMux = 1f - Mathf.Clamp01((reverseSpeedKPH - fadeStart) / 5f);
                    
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
                src.mute = true; 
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

            if (targetVolume <= 0.001f)
            {
                if (!sources[i].mute)
                {
                    sources[i].mute = true;
                    sources[i].volume = 0f;
                }
                continue; 
            }

            if (sources[i].mute)
            {
                sources[i].mute = false;
            }

            float clipNativeRPM = (i < settings.clipRPMs.Length) ? settings.clipRPMs[i] : settings.idleRPM;
            float targetPitch = Mathf.Clamp(currentRPM / Mathf.Max(1f, clipNativeRPM), 0.6f, 2f);

            if (Mathf.Abs(sources[i].volume - targetVolume) > 0.001f)
            {
                sources[i].volume = targetVolume;
            }

            if (Mathf.Abs(sources[i].pitch - targetPitch) > 0.001f)
            {
                sources[i].pitch = targetPitch;
            }
        }
    }

    #endregion

    public float GetCurrentTorque() => currentTorque;

    public void ForceRPM(float transmissionRPM) => currentRPM = transmissionRPM;
}