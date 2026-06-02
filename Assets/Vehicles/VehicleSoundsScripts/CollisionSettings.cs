using UnityEngine;

[CreateAssetMenu(fileName = "CollisionSettings", menuName = "Scriptable Objects/CollisionSettings")]
public class CollisionSettings : ScriptableObject
{
    public AudioClip[] lowImpact;
    public AudioClip[] mediumImpact;
    public AudioClip[] highImpact;
    public float lowImpactSpeed = 10f;
    public float highImpactSpeed = 40f;
}
