using UnityEngine;

[CreateAssetMenu(fileName = "TransmissionSettings", menuName = "ScriptableObjects/TransmissionSettings")]
public class TransmissionSettings : ScriptableObject
{
    [Header("Gearing")]
    public float reverseGearRatio = -3.5f;
    [Tooltip("Gear 0 is Neutral. Gear 1 is 1st Gear, etc.")]
    public float[] gearRatios = { 0f, 3.2f, 2.1f, 1.5f, 1.1f, 0.85f };
    public float finalDriveRatio = 3.5f; // Multiplies all gears for final wheel torque

    [Header("Shift Dynamics")]
    public float shiftTime = 0.25f; // How long the clutch is pressed during a shift
    public bool automatic = true;

    [Header("Automatic Shift Schedule")]
    public float ecoShiftRPM = 2500f;   // Shifts here if barely pressing the gas
    public float sportShiftRPM = 5500f; // Shifts here if W key is floored
    public float downshiftRPM = 1500f;  // Drops a gear if RPM falls below this

    [Header("Transmission Sound")]
    public AudioClip whine;
}