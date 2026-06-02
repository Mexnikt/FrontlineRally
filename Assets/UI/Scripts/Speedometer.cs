using UnityEngine;
using TMPro;

public class SpeedometerUI : MonoBehaviour
{
    public TextMeshProUGUI speedText;
    public TextMeshProUGUI gearText;
    [SerializeField] private float wheelRadius;
    [SerializeField] private Transmission transmission;
    [Range(0, 2)]
    public int decimalPlaces = 0;
    void Update()
    {
        if (transmission == null || speedText == null) return;

        float speedMps = transmission.currentOutRPM * (2 * Mathf.PI * wheelRadius) / 60f;
        float speedKmh = speedMps * 3.6f;

        speedText.text = $"{speedKmh.ToString("F" + decimalPlaces)} km/h";

        if (gearText == null) return;
        int displayGear = transmission.currentGear;
        gearText.text = displayGear == -1 ? "R" : displayGear == 0 ? "N" : displayGear.ToString();
    }
}