using UnityEngine;

public class Billboard : MonoBehaviour
{
    public enum BillboardMode { FullRotation, YAxisOnly }

    [Header("Settings")]
    [SerializeField] private BillboardMode mode = BillboardMode.FullRotation;
    
    [Tooltip("Check this if your sprite asset was drawn facing backwards.")]
    [SerializeField] private bool invertForward = false;

    private Transform mainCameraTransform;

    void Start()
    {
        // Cache the main camera transform to avoid expensive Camera.main calls in LateUpdate
        if (Camera.main != null)
        {
            mainCameraTransform = Camera.main.transform;
        }
        else
        {
            Debug.LogError("Billboard: No Main Camera found in the scene!", this);
        }
    }

    // LateUpdate runs after all regular Update movement scripts have finished.
    // This prevents the sprite from stuttering or jittering while chasing a moving camera.
    void LateUpdate()
    {
        if (mainCameraTransform == null) return;

        switch (mode)
        {
            case BillboardMode.FullRotation:
                // Matches the camera's exact orientation perfectly
                if (invertForward)
                {
                    transform.rotation = mainCameraTransform.rotation * Quaternion.Euler(0, 180, 0);
                }
                else
                {
                    transform.rotation = mainCameraTransform.rotation;
                }
                break;

            case BillboardMode.YAxisOnly:
                // Calculates the direction to the camera but forces the Y orientation to stay completely upright
                Vector3 lookDir = mainCameraTransform.position - transform.position;
                lookDir.y = 0; // Flatten the vector to prevent vertical tilting

                if (lookDir != Vector3.zero)
                {
                    Quaternion targetRotation = Quaternion.LookRotation(invertForward ? lookDir : -lookDir);
                    transform.rotation = targetRotation;
                }
                break;
        }
    }
}