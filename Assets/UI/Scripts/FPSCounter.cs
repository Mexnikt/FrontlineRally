using TMPro;
using UnityEngine;

public class FPSCounter : MonoBehaviour
{
    public TextMeshProUGUI fpsText;

    [Tooltip("How often the visual text updates (in seconds).")]
    public float updateInterval = 0.5f;

    private float deltaTime = 0.0f;
    private float timer = 0.0f;

    void Update()
    {
        deltaTime += (Time.unscaledDeltaTime - deltaTime) * 0.1f;
        timer += Time.unscaledDeltaTime;
        if (timer >= updateInterval)
        {
            float fps = 1.0f / deltaTime;
            fpsText.text = $"{fps:0.} fps";
            timer = 0.0f;
        }
    }
}