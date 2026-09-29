using System.Collections;
using UnityEngine;

public class CutsceneMenuController : MonoBehaviour
{
    [Header("UI Dependencies")]
    [SerializeField] private CanvasGroup menuCanvasGroup;

    [Header("Timing Configuration")]
    [SerializeField] private float delayBeforeFade = 2.0f; 
    [SerializeField] private float fadeDuration = 1.5f;     

    public void TriggerMenuSequence()
    {
        // THIS WILL SHOW IN YOUR CONSOLE IF THE TIMELINE SIGNAL WORKS
        Debug.Log("[MenuController] Signal received from Timeline! Starting fade sequence...");
        
        StartCoroutine(DelayedFadeInRoutine());
    }

    private IEnumerator DelayedFadeInRoutine()
    {
        yield return new WaitForSeconds(delayBeforeFade);

        float elapsedTime = 0f;
        while (elapsedTime < fadeDuration)
        {
            elapsedTime += Time.deltaTime;
            if (menuCanvasGroup != null)
            {
                menuCanvasGroup.alpha = Mathf.Clamp01(elapsedTime / fadeDuration);
            }
            yield return null;
        }

        if (menuCanvasGroup != null)
        {
            menuCanvasGroup.alpha = 1f;
            menuCanvasGroup.interactable = true;
            menuCanvasGroup.blocksRaycasts = true;
        }
        
        Debug.Log("[MenuController] Fade complete. Menu is now fully visible.");
    }
}