using UnityEngine;

public class PlayerInteractor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private GameObject interactUI; // Drag your Hand UI Image here

    [Header("Settings")]
    [SerializeField] private float interactRange = 2.5f;
    [SerializeField] private LayerMask interactableLayer; // Optional: Put interactables on a specific layer for performance

    private PlayerControls controls;
    private IInteractable currentTarget;

    private void Awake()
    {
        // Initialize the generated C# input class directly
        controls = new PlayerControls();
        
        // Subscribe to the interact action
        controls.Driver.Interact.performed += ctx => TryInteract();
    }

    private void OnEnable() => controls.Enable();
    private void OnDisable() => controls.Disable();

    private void Update()
    {
        CheckForInteractables();
    }

    private void CheckForInteractables()
    {
        // Shoot a ray from the center of the camera
        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        
        if (Physics.Raycast(ray, out RaycastHit hit, interactRange, interactableLayer))
        {
            IInteractable interactable = hit.collider.GetComponent<IInteractable>();
            
            if (interactable != null)
            {
                currentTarget = interactable;
                interactUI.SetActive(true); // Show the hand icon
                Debug.DrawRay(ray.origin, ray.direction * 2.5f, Color.green);
                return;
            }
        }
        
        Debug.DrawRay(ray.origin, ray.direction * 2.5f, Color.red);
        // If we hit nothing, or hit something that isn't interactable
        currentTarget = null;
        interactUI.SetActive(false); // Hide the hand icon
    }

    private void TryInteract()
    {
        // If we are currently looking at something, trigger its action
        currentTarget?.OnInteract();
    }
}