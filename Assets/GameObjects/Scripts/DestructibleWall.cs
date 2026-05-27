using UnityEngine;

public class DestructibleWall : MonoBehaviour
{
    [Header("Proximity Settings")]
    [Tooltip("The distance (in meters) from the car's center to the wall that triggers the physics.")]
    public float shatterDistance = 6f;

    private Rigidbody[] bricks;
    private bool isBroken = false;

    private Transform playerTransform;
    private float sqrShatterDistance;

    void Start()
    {
        // Gather all the individual brick rigidbodies in this wall
        bricks = GetComponentsInChildren<Rigidbody>();

        // Freeze them instantly so they cannot explode on spawn
        foreach (Rigidbody brick in bricks)
        {
            brick.isKinematic = true;
        }

        // Cache the squared distance calculation to protect your 250+ FPS target
        sqrShatterDistance = shatterDistance * shatterDistance;

        // Automatically locate the player root in the scene since this prefab is spawned procedurally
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
        // Exit early if already broken or if the player doesn't exist yet
        if (isBroken || playerTransform == null) return;

        // Calculate squared distance (avoids heavy square-root calculations every frame)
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
            // Unfreeze the physics right before contact
            brick.isKinematic = false;
        }
    }
}