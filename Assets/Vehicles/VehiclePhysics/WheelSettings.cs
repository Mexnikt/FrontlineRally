using UnityEngine;

[CreateAssetMenu(fileName = "WheelSettings", menuName = "ScriptableObjects/WheelSettings")]
public class WheelSettings : ScriptableObject
{
    [Header("Wheel Settings")]
    public float wheelRadius = 0.46f;
    public float maxBrakeTorque = 4000f;
    public float maxSteeringAngle = 30f;
    public float steerSpeed = 5f;


    [Header("Traction Tuning")]
    [Tooltip("How hard the tires grip the road")]
    public float lateralGripStiffness = 15f;
    public float longetudenalGripStiffness = 20f;

    [Header("Tyre screech")]
    public AudioClip screech;
}