using UnityEngine;

public class RoadTrigger : MonoBehaviour
{
    private LinearRoadManager manager;
    private bool hasBeenTriggered = false;

    void Start()
    {
        // Find the manager in the scene
        manager = FindAnyObjectByType<LinearRoadManager>();
    }

    void OnTriggerEnter(Collider other)
    {
        if (hasBeenTriggered) return;

        // Search the object or ANY of its parents for the car's Rigidbody component
        Rigidbody carRigidbody = other.GetComponentInParent<Rigidbody>();

        // If a Rigidbody is found, verify it belongs to the player (and not an AI car or a prop)
        if (carRigidbody != null && carRigidbody.CompareTag("Player"))
        {
            hasBeenTriggered = true;

            if (manager != null)
            {
                manager.OnPlayerEnteredNewRoad();
            }
        }
    }
}