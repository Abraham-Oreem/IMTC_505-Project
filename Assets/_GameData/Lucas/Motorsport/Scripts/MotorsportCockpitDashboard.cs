using TMPro;
using UnityEngine;

/// <summary>
/// References the world-space Canvas created by the Motorsport Cockpit setup.
/// The canvas is parented to the CAR, never to the VR camera.
/// </summary>
public class MotorsportCockpitDashboard : MonoBehaviour
{
    [SerializeField] private RectTransform rpmNeedle;
    [SerializeField] private TMP_Text rpmValue;
    [SerializeField] private TMP_Text throttlePercent;
    [SerializeField] private TMP_Text brakePercent;
    [SerializeField] private RectTransform throttleFill;
    [SerializeField] private RectTransform brakeFill;
    [SerializeField] private float barMaxWidth = 274f;
    [SerializeField] private float needleLowAngle = 75f;
    [SerializeField] private float needleHighAngle = -75f;

    public void SetReadings(float throttle, float brake, float rpm, float idleRpm, float maxRpm)
    {
        throttle = Mathf.Clamp01(throttle);
        brake = Mathf.Clamp01(brake);
        float t = Mathf.InverseLerp(idleRpm, maxRpm, rpm);
        if (rpmNeedle != null)
            rpmNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(needleLowAngle, needleHighAngle, t));
        if (rpmValue != null) rpmValue.text = Mathf.RoundToInt(rpm).ToString("N0");
        if (throttlePercent != null) throttlePercent.text = Mathf.RoundToInt(throttle * 100f) + "%";
        if (brakePercent != null) brakePercent.text = Mathf.RoundToInt(brake * 100f) + "%";
        if (throttleFill != null) throttleFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, barMaxWidth * throttle);
        if (brakeFill != null) brakeFill.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, barMaxWidth * brake);
    }
}
