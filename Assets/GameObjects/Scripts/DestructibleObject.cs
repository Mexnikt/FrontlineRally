using System.Collections;
using UnityEngine;

public class DestructibleObject : MonoBehaviour
{
    [Header("Proximity Settings")]
    [Tooltip("The distance (in meters) from the car's center to the wall that triggers the physics.")]
    public float shatterDistance = 6f;

    [Header("Fade & Cleanup Settings")]
    [Tooltip("How many seconds the debris stays fully visible on the ground before starting to fade.")]
    [SerializeField] private float fadeDelay = 3f;
    [Tooltip("How long the fading animation takes in seconds.")]
    [SerializeField] private float fadeDuration = 2f;

    private Rigidbody[] bricks;
    private Renderer[] brickRenderers;
    private Color[] originalColors;
    private bool isBroken = false;

    private Transform playerTransform;
    private float sqrShatterDistance;
    
    // Shader property identifiers cached for maximum performance
    private int colorShaderPropertyId;
    private MaterialPropertyBlock propertyBlock;

    void Start()
    {
        bricks = GetComponentsInChildren<Rigidbody>();
        brickRenderers = new Renderer[bricks.Length];
        originalColors = new Color[bricks.Length];
        propertyBlock = new MaterialPropertyBlock();

        // Detect if the project is using URP (_BaseColor) or Built-in (_Color) pipeline shaders
        if (bricks.Length > 0 && bricks[0].TryGetComponent(out Renderer firstRenderer))
        {
            colorShaderPropertyId = firstRenderer.sharedMaterial.HasProperty("_BaseColor") 
                ? Shader.PropertyToID("_BaseColor") 
                : Shader.PropertyToID("_Color");
        }

        // Cache components and freeze physics instantly
        for (int i = 0; i < bricks.Length; i++)
        {
            bricks[i].isKinematic = true;

            if (bricks[i].TryGetComponent(out Renderer rendererComponent))
            {
                brickRenderers[i] = rendererComponent;
                // Grab the original structural color so we don't accidentally turn colorful objects white during fade
                originalColors[i] = rendererComponent.sharedMaterial.GetColor(colorShaderPropertyId);
            }
        }

        sqrShatterDistance = shatterDistance * shatterDistance;

        GameObject playerObj = GameObject.FindWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
        else
        {
            Debug.LogWarning($"DestructibleWall on {gameObject.name} couldn't find an object tagged 'Player' in the scene!");
        }
    }

    void Update()
    {
        if (isBroken || playerTransform == null) return;

        float sqrDistanceToPlayer = (transform.position - playerTransform.position).sqrMagnitude;

        if (sqrDistanceToPlayer <= sqrShatterDistance)
        {
            ShatterWall();
        }
    }

    void ShatterWall()
    {
        isBroken = true;

        foreach (Rigidbody brick in bricks)
        {
            brick.isKinematic = false;
        }

        // Fire off the high-performance fade loop
        StartCoroutine(FadeAndDestroyRoutine());
    }

    private IEnumerator FadeAndDestroyRoutine()
    {
        // 1. Wait out the initial delay while debris flies around
        yield return new WaitForSeconds(fadeDelay);

        float elapsedTime = 0f;

        // 2. Smoothly step down the alpha channel over time
        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.deltaTime;
            float alpha = Mathf.Lerp(1f, 0f, elapsedTime / fadeDuration);

            for (int i = 0; i < brickRenderers.Length; i++)
            {
                if (brickRenderers[i] == null) continue;

                // Create a modified copy of the element's original color with the new alpha
                Color targetColor = originalColors[i];
                targetColor.a = alpha;

                // Push the color property change directly to the GPU instancing stack
                propertyBlock.SetColor(colorShaderPropertyId, targetColor);
                brickRenderers[i].SetPropertyBlock(propertyBlock);
            }

            yield return null;
        }

        // 3. Completely scrub the parent object and its children out of the memory tree
        Destroy(gameObject);
    }
}