using UnityEngine;

public class RoadPiece : MonoBehaviour
{
    [Tooltip("The socket where this piece attaches to the previous one.")]
    public Transform startNode;

    [Tooltip("The socket where the next piece will attach.")]
    public Transform endNode;

    [Tooltip("Where the road leads.")]
    public bool rigthTurn = false;
    public bool leftTurn = false;
}