using System.Collections.Generic;
using UnityEngine;

public class LinearRoadManager : MonoBehaviour
{
    [Header("Settings")]
    public RoadPiece startPiece;
    public RoadPiece endPiece;
    public RoadPiece[] roadPrefabs;

    public bool isEndlessMode = false;
    [Tooltip("Length of the track")]
    public int maxRoadPieces = 25;
    [Tooltip("Total number of road pieces that should exist at once.")]
    public int concurrentRoads = 8;
    public bool buildBackwards = true;
    [Tooltip("How many road pieces should exist behind the player at the start.")]
    public int roadBuffer = 2;
    [Header("Generation Rules")]
    public int maxTurnDeviation = 2;
    public int minStraightAfterTurn = 2;

    private Queue<RoadPiece> activeRoads = new Queue<RoadPiece>();
    private Vector3 nextSpawnPosition;
    private Quaternion nextSpawnRotation;
    private int turnBalanceScore = 0;
    private int straightsNeededBeforeNextTurn = 0;

    // Tracks total pieces instantiated forward to know when to spawn the finish line
    private int totalSpawnedPiecesCount = 0;
    private bool hasSpawnedEndPiece = false;
    private RoadPiece lastSpawnedPrefab = null;

    void Start()
    {
        BuildInitialTrackWithBuffer();
    }

    public void OnPlayerEnteredNewRoad()
    {
        // Only attempt to spawn if the track hasn't officially concluded with an end piece
        if (isEndlessMode || !hasSpawnedEndPiece)
        {
            SpawnNextRoad();
        }
        RemoveOldestRoad();
    }

    void BuildInitialTrackWithBuffer()
    {
        RoadPiece startingPrefab;
        if (startPiece != null) startingPrefab = startPiece;
        else startingPrefab = GetStraightRoadPrefab();

        RoadPiece playerTile = Instantiate(startingPrefab, transform.position, transform.rotation);
        totalSpawnedPiecesCount++;

        List<RoadPiece> initialTrackList = new List<RoadPiece>();
        initialTrackList.Add(playerTile);

        Vector3 backAlignPosition = playerTile.transform.TransformPoint(playerTile.startNode.localPosition);
        Quaternion backAlignRotation = playerTile.transform.rotation * playerTile.startNode.localRotation;

        if (buildBackwards)
        {
            for (int i = 0; i < roadBuffer; i++)
            {
                RoadPiece bufferPrefab = GetStraightRoadPrefab();

                Quaternion spawnRotation = backAlignRotation * Quaternion.Inverse(bufferPrefab.endNode.localRotation);
                Vector3 offsetFromEndToRoot = spawnRotation * (Vector3.zero - bufferPrefab.endNode.localPosition);
                Vector3 spawnPosition = backAlignPosition + offsetFromEndToRoot;

                RoadPiece backwardRoad = Instantiate(bufferPrefab, spawnPosition, spawnRotation);
                initialTrackList.Insert(0, backwardRoad);

                backAlignRotation = spawnRotation * bufferPrefab.startNode.localRotation;
                backAlignPosition = backwardRoad.transform.TransformPoint(bufferPrefab.startNode.localPosition);
            }
        }

        foreach (RoadPiece road in initialTrackList)
        {
            activeRoads.Enqueue(road);
        }

        nextSpawnRotation = playerTile.transform.rotation * playerTile.endNode.localRotation;
        nextSpawnPosition = playerTile.transform.TransformPoint(playerTile.endNode.localPosition);
        UpdateTurnTrackers(playerTile);

        int remainingForwardTracks = concurrentRoads - activeRoads.Count;
        for (int i = 0; i < remainingForwardTracks; i++)
        {
            if (!isEndlessMode && totalSpawnedPiecesCount >= maxRoadPieces)
            {
                SpawnEndPiece();
                break;
            }
            SpawnNextRoad();
        }
    }

    void SpawnNextRoad()
    {
        if (!isEndlessMode && totalSpawnedPiecesCount >= maxRoadPieces - 1)
        {
            SpawnEndPiece();
            return;
        }

        RoadPiece selectedPrefab = GetValidRoadPrefab();

        // SAVE IT HERE: Update our tracker to remember this choice for the next turn loop
        lastSpawnedPrefab = selectedPrefab;

        Quaternion spawnRotation = nextSpawnRotation * Quaternion.Inverse(selectedPrefab.startNode.localRotation);
        Vector3 spawnPosition = nextSpawnPosition - (spawnRotation * selectedPrefab.startNode.localPosition);

        RoadPiece newRoad = Instantiate(selectedPrefab, spawnPosition, spawnRotation);
        activeRoads.Enqueue(newRoad);
        totalSpawnedPiecesCount++;

        UpdateTurnTrackers(selectedPrefab);

        nextSpawnRotation = spawnRotation * newRoad.endNode.localRotation;
        nextSpawnPosition = spawnPosition + (spawnRotation * newRoad.endNode.localPosition);
    }

    void SpawnEndPiece()
    {
        if (hasSpawnedEndPiece || endPiece == null) return;

        RoadPiece selectedPrefab = endPiece;

        Quaternion spawnRotation = nextSpawnRotation * Quaternion.Inverse(selectedPrefab.startNode.localRotation);
        Vector3 spawnPosition = nextSpawnPosition - (spawnRotation * selectedPrefab.startNode.localPosition);

        RoadPiece newRoad = Instantiate(selectedPrefab, spawnPosition, spawnRotation);
        activeRoads.Enqueue(newRoad);

        hasSpawnedEndPiece = true;

        nextSpawnRotation = spawnRotation * newRoad.endNode.localRotation;
        nextSpawnPosition = spawnPosition + (spawnRotation * newRoad.endNode.localPosition);
    }

    RoadPiece GetStraightRoadPrefab()
    {
        List<RoadPiece> straights = new List<RoadPiece>();
        foreach (RoadPiece prefab in roadPrefabs)
        {
            if (prefab == startPiece || prefab == endPiece) continue;

            // Avoid spawning the exact same prefab twice in a row if there are alternatives
            if (prefab == lastSpawnedPrefab && roadPrefabs.Length > 3) continue;

            if (!prefab.rigthTurn && !prefab.leftTurn)
                straights.Add(prefab);
        }

        // If filtering left us with nothing, try again without the anti-repeat rule
        if (straights.Count == 0)
        {
            foreach (RoadPiece prefab in roadPrefabs)
            {
                if (prefab == startPiece || prefab == endPiece) continue;
                if (!prefab.rigthTurn && !prefab.leftTurn) straights.Add(prefab);
            }
        }

        if (straights.Count > 0) return straights[Random.Range(0, straights.Count)];
        return GetSafeFallback();
    }

    RoadPiece GetValidRoadPrefab()
    {
        // --- ADDED: Rule Enforcement ---
        // If we still owe straight sections following a turn, force a straight piece immediately
        if (straightsNeededBeforeNextTurn > 0)
        {
            return GetStraightRoadPrefab();
        }

        List<RoadPiece> validPieces = new List<RoadPiece>();
        foreach (RoadPiece prefab in roadPrefabs)
        {
            if (prefab == startPiece || prefab == endPiece) continue;

            // CRUCIAL FIX: Skip this asset if it matches the one we spawned last frame
            if (prefab == lastSpawnedPrefab && roadPrefabs.Length > 2) continue;

            int potentialScore = turnBalanceScore;
            if (prefab.rigthTurn) potentialScore++;
            else if (prefab.leftTurn) potentialScore--;

            if (potentialScore > maxTurnDeviation && prefab.rigthTurn) continue;
            if (potentialScore < -maxTurnDeviation && prefab.leftTurn) continue;

            validPieces.Add(prefab);
        }

        // Fallback: If strict anti-repeat filtering leaves the list completely empty, 
        // relax the rule and allow the repetition rather than breaking the map generation.
        if (validPieces.Count == 0)
        {
            foreach (RoadPiece prefab in roadPrefabs)
            {
                if (prefab == startPiece || prefab == endPiece) continue;

                int potentialScore = turnBalanceScore;
                if (prefab.rigthTurn) potentialScore++;
                else if (prefab.leftTurn) potentialScore--;

                if (potentialScore > maxTurnDeviation && prefab.rigthTurn) continue;
                if (potentialScore < -maxTurnDeviation && prefab.leftTurn) continue;

                validPieces.Add(prefab);
            }
        }

        if (validPieces.Count == 0) return GetStraightRoadPrefab();
        return validPieces[Random.Range(0, validPieces.Count)];
    }

    RoadPiece GetSafeFallback()
    {
        foreach (RoadPiece prefab in roadPrefabs)
        {
            if (prefab != startPiece && prefab != endPiece) return prefab;
        }
        return roadPrefabs[Random.Range(0, roadPrefabs.Length)];
    }

    void UpdateTurnTrackers(RoadPiece piece)
    {
        // --- ADDED: Manage Straight Tracking Logic ---
        if (piece.rigthTurn || piece.leftTurn)
        {
            // Reset the debt counter back to your inspector setting
            straightsNeededBeforeNextTurn = minStraightAfterTurn;
        }
        else
        {
            // Successfully spawned a straight piece, decrement the counter down to zero
            if (straightsNeededBeforeNextTurn > 0) straightsNeededBeforeNextTurn--;
        }

        if (piece.rigthTurn) turnBalanceScore++;
        else if (piece.leftTurn) turnBalanceScore--;
        else
        {
            if (turnBalanceScore > 0) turnBalanceScore--;
            else if (turnBalanceScore < 0) turnBalanceScore++;
        }
    }

    void RemoveOldestRoad()
    {
        if (activeRoads.Count > concurrentRoads)
        {
            RoadPiece oldestRoad = activeRoads.Dequeue();
            Destroy(oldestRoad.gameObject);
        }
    }
}