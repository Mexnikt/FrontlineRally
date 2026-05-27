using UnityEngine;

[CreateAssetMenu(fileName = "ScriptedCameraSettings", menuName = "ScriptableObjects/ScriptedCameraSettings")]
public class DriverCameraSettings : ScriptableObject
{
    [Header("Mouse Sensitivity")]
    public float mouseSensitivityX = 0.1f;
    public float mouseSensitivityY = 0.1f;

    [Header("Vertical Constraints (Pitch)")]
    public float minimumY = -60f; 
    public float maximumY = 60f;  

    [Header("Horizontal Constraints (Yaw)")]   
    public float minimumX = -90f;    
    public float maximumX = 90f;

    [Header("Virtual Physics Spring")]
    public float stiffness = 120f;
    public float damping = 12f;

    [Header("G-Force Sensitivities")]
    public float lateralG = 0.04f;
    public float verticalG = 0.03f;
    public float longitudinalG = 0.04f;
    public float maxDisplacement = 0.15f;

}