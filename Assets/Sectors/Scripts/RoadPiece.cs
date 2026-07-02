using UnityEngine;

public class RoadPiece : MonoBehaviour
{
    [Tooltip("The socket where this piece attaches to the previous one.")]
    public Transform startNode;

    [Tooltip("The socket where the next piece will attach.")]
    public Transform endNode;

    [Tooltip("The height level")]
    public int startHeightLevel = 0;
    public int endHeightLevel = 0;

    [Tooltip("Where the road leads.")]
    public bool rightTurn = false;
    public bool leftTurn = false;
}