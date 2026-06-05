using UnityEngine;

public class DestructibleGuardrail : MonoBehaviour
{
    [SerializeField] private float breakImpulseThreshold = 45000f;
    private Rigidbody rb;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (rb == null) return;
        // collision.impulse is the total energy applied to resolve the collision
        if (collision.impulse.magnitude > breakImpulseThreshold)
        {
            BreakGuardrail();
        }
    }

    void BreakGuardrail()
    {
        rb.isKinematic = false; // Let it react to physics now
        // Optional: Add a bit of the car's momentum to make it fly beautifully
        Destroy(this); // Remove this script so it only triggers once
    }
}