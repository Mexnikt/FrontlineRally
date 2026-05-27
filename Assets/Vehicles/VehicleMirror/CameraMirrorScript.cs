using UnityEngine;

[RequireComponent(typeof(Camera))]
public class CameraMirrorScript : MonoBehaviour
{
    [Header("Performance Settings")]
    [Tooltip("How many times per second the mirror should update.")]
    [Range(1f, 500f)] public float targetFPS = 30f;

    [Tooltip("Max distance from the player where the mirror will still render.")]
    public float maxActivationDistance = 25f;

    [Header("References")]
    [Tooltip("The main player camera. Used to check if the player can see the mirror.")]
    public Camera playerCamera;

    [Tooltip("The mesh renderer of the mirror glass plane/object.")]
    public Renderer mirrorRenderer;

    private Camera mirrorCamera;
    private float timer;
    private float interval;

    void Start()
    {
        // Get the camera attached to this GameObject
        mirrorCamera = GetComponent<Camera>();

        // Disable the default automatic rendering so we can control it manually
        mirrorCamera.enabled = false;

        // If player camera isn't assigned, try to find the main camera automatically
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        // If the mirror renderer isn't assigned, try to get it from the same object
        if (mirrorRenderer == null)
        {
            mirrorRenderer = GetComponent<Renderer>();
        }

        CalculateInterval();
    }

    void OnValidate()
    {
        // Updates the interval immediately if you tweak the FPS slider during play mode
        CalculateInterval();
    }

    void CalculateInterval()
    {
        interval = 1f / targetFPS;
    }

    void Update()
    {
        if (playerCamera == null || mirrorRenderer == null) return;

        // 1. Distance Optimization: Skip if player is too far away
        float distanceToPlayer = Vector3.Distance(transform.position, playerCamera.transform.position);
        if (distanceToPlayer > maxActivationDistance)
        {
            return;
        }

        // 2. Frustum Culling Optimization: Skip if the mirror isn't even on the player's screen
        Plane[] planes = GeometryUtility.CalculateFrustumPlanes(playerCamera);
        if (!GeometryUtility.TestPlanesAABB(planes, mirrorRenderer.bounds))
        {
            return;
        }

        // 3. Frame Rate Throttling: Only render at the specified interval
        timer += Time.deltaTime;
        if (timer >= interval)
        {
            mirrorCamera.Render();
            timer = 0f;
        }
    }
}