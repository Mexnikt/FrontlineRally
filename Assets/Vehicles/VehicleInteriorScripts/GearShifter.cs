using UnityEngine;

public class GearShifter : MonoBehaviour, IInteractable
{
    private bool isInReverse = false;

    public void OnInteract()
    {
        isInReverse = !isInReverse;
        
        if (isInReverse)
        {
            Debug.Log("Shifted into Reverse!");
            // Tell your car controller to reverse
        }
        else
        {
            Debug.Log("Shifted into Drive!");
            // Tell your car controller to drive
        }

        // Optional: Play a sound or animate the shifter mesh here
    }
}