using UnityEngine;

[CreateAssetMenu(fileName = "NewDroneSpawnerSettings", menuName = "Spawners/Drone Spawner Settings")]
public class DroneSpawnerSettings : ScriptableObject
{
    [Header("Spawn Heights")]
    public float minSpawnHeight = 10f;
    public float maxSpawnHeight = 25f;

    [Header("Spawn Radius")]
    public float minSpawnRadius = 5f;
    public float maxSpawnRadius = 20f;

    [Header("Timing & Probability")]
    [Tooltip("Seconds to wait before the next spawn attempt.")]
    public float spawnInterval = 3f;
    
    [Range(0f, 1f)]
    [Tooltip("Chance to spawn a drone per attempt (0 = 0%, 1 = 100%).")]
    public float spawnChance = 0.5f;

    [Header("Drone Assets")]
    public GameObject[] dronePrefabs;
}