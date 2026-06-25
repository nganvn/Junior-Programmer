using TMPro;
using UnityEngine;

public class CarStatsUI : MonoBehaviour
{
    [Header("Engine Reference")]
    [SerializeField] private CarEngine carEngine;

    [Header("UI References")]
    [SerializeField] private TextMeshProUGUI speedometerText;
    [SerializeField] private TextMeshProUGUI rpmText;
    [SerializeField] private TextMeshProUGUI gearText;

    private void Start()
    {
        UpdateUi();
    }

    private void Update()
    {
        UpdateUi();
    }

    private void UpdateUi()
    {
        speedometerText.SetText($"Speed: {carEngine.SpeedKmh:0} km/h");

        rpmText.SetText($"RPM: {carEngine.Rpm:0}");

        gearText.SetText($"Gear: {carEngine.CurrentGear}");
    }
}
