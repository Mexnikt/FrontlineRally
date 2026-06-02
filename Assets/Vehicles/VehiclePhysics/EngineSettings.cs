using UnityEngine;

[CreateAssetMenu(fileName = "EngineSettings", menuName = "ScriptableObjects/EngineSettings")]
public class EngineSettings : ScriptableObject
{
    [Header("Engine Settings")]
    public float power = 200f; //In horsepower
    public float torque = 300f; //In Nm
    public float idleRPM = 800f;
    public float maxRPM = 6000f;
    public float backwardRPM = 1500f; //Max RPM when in reverse
    public float backwardMaxSpeed = 20.0f; 
    [Range(0f, 1f)]
    public float pedalResponse = 0.5f;
    public AnimationCurve torqueCurve; //Torque curve based on RPM
    [Tooltip("How far the RPM drops during a fuel-cut bounce (e.g., 200)")]
    public float revLimiterDrop = 200f;
    public float engineInertia = 200f;

    [Header("Sound settings")]
    public float[] clipRPMs; 
}