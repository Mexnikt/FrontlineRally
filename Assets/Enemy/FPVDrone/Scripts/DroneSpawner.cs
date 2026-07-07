using System.Collections;
using UnityEngine;

public class DroneSpawner : MonoBehaviour
{
    [Header("Configuration")]
    public DroneSpawnerSettings settings;

    [Header("State")]
    public bool isSpawning = true;

    private void Start()
    {
        if (settings == null)
        {
            Debug.LogError("DroneSpawner: Please assign a Settings ScriptableObject in the inspector!", this);
            return;
        }

        StartCoroutine(SpawnRoutine());
    }

    private IEnumerator SpawnRoutine()
    {
        while (true)
        {
            // Wait for the defined interval before making an attempt
            yield return new WaitForSeconds(settings.spawnInterval);

            if (!isSpawning) continue;

            AttemptSpawn();
        }
    }

    private void AttemptSpawn()
    {
        if (settings.dronePrefabs == null || settings.dronePrefabs.Length == 0)
        {
            Debug.LogWarning("DroneSpawner: No drone prefabs assigned in the settings!");
            return;
        }

        // Roll the dice against the spawn chance probability
        if (Random.value <= settings.spawnChance)
        {
            SpawnDrone();
        }
    }

    private void SpawnDrone()
    {
        // 1. Calculate random height
        float randomHeight = Random.Range(settings.minSpawnHeight, settings.maxSpawnHeight);

        // 2. Calculate a random flat direction, then scale it by a random radius distance
        Vector2 randomFlatDir = Random.insideUnitCircle.normalized;
        float randomDistance = Random.Range(settings.minSpawnRadius, settings.maxSpawnRadius);

        // 3. Assemble the local offset vector (X and Z for radius, Y for height)
        Vector3 spawnOffset = new Vector3(randomFlatDir.x * randomDistance, randomHeight, randomFlatDir.y * randomDistance);
        
        // 4. Add the offset to the car's current world position
        Vector3 spawnPosition = transform.position + spawnOffset;

        // Pick a random drone prefab from the array
        GameObject selectedDrone = settings.dronePrefabs[Random.Range(0, settings.dronePrefabs.Length)];

        // Spawn it
        Instantiate(selectedDrone, spawnPosition, Quaternion.identity);
    }

    // This draws visual debugging lines in the Unity Editor so you can see your spawn volume
    private void OnDrawGizmosSelected()
    {
        if (settings == null) return;

        Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
        
        // Draw bottom radius
        Vector3 bottomCenter = transform.position + Vector3.up * settings.minSpawnHeight;
        Gizmos.DrawWireSphere(bottomCenter, settings.minSpawnRadius);
        Gizmos.DrawWireSphere(bottomCenter, settings.maxSpawnRadius);

        // Draw top radius
        Vector3 topCenter = transform.position + Vector3.up * settings.maxSpawnHeight;
        Gizmos.DrawWireSphere(topCenter, settings.minSpawnRadius);
        Gizmos.DrawWireSphere(topCenter, settings.maxSpawnRadius);
    }
}