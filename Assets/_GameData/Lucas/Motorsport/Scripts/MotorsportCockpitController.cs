using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

/// <summary>
/// Quest 2 stationary cockpit experience for the existing UBCO Motorsport booth.
/// RIGHT GRIP enters/exits. B also exits. While seated: right trigger = throttle,
/// left trigger = brake. No vehicle motion or additional XR camera is created.
/// Uses the existing Abraham GameManager/InputManager without modifying them.
/// </summary>
public class MotorsportCockpitController : MonoBehaviour
{
    [Header("Car / Seat")]
    [SerializeField] private Transform raceCarRoot;
    [Tooltip("Move and rotate this empty Transform until the marker is at the driver's eye position.")]
    [SerializeField] private Transform driverSeatPoint;
    [SerializeField] private MotorsportCockpitDashboard dashboard;
    [SerializeField] private GameObject enterPrompt;

    [Header("Existing VR Rig")]
    [SerializeField] private Transform xrOrigin;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private PlayerLocomotion playerLocomotion;
    [SerializeField] private MotorsportPartInfoPanel partInfoPanel;

    [Header("Enter / Exit")]
    [SerializeField] private float enterRangeMeters = 4f;
    [SerializeField] private bool allowEnterFromAnywhere = false;
    [Tooltip("Editor: press E to enter, Esc to exit, R for throttle, F for brake.")]
    [SerializeField] private bool keyboardTestingInEditor = true;
    [SerializeField] private bool allowBToExit = true;

    [Header("Illustrative Engine RPM (not real MK4 specifications)")]
    [SerializeField, Min(0)] private float idleRpm = 900f;
    [SerializeField, Min(500)] private float maximumRpm = 8000f;
    [SerializeField, Min(1)] private float rpmRisePerSecond = 6500f;
    [SerializeField, Min(1)] private float rpmFallPerSecond = 4000f;

    public bool IsSeated { get; private set; }

    private InputManager vrInput;
    private Vector3 previousOriginPosition;
    private Quaternion previousOriginRotation;
    private float rpm;
    private bool isSubscribed;
    private readonly Dictionary<Collider, bool> savedColliders = new Dictionary<Collider, bool>();
    private readonly Dictionary<GameObject, bool> savedRayObjects = new Dictionary<GameObject, bool>();

    private void Awake()
    {
        // Both cockpit UIs must be hidden before the player enters the car.
        if (dashboard != null) dashboard.gameObject.SetActive(false);
        if (enterPrompt != null) enterPrompt.SetActive(false);
    }

    private void Start()
    {
        if (playerLocomotion == null && GameManager.Instance != null)
            playerLocomotion = GameManager.Instance.player;
        if (xrOrigin == null && playerLocomotion != null)
            xrOrigin = playerLocomotion.transform;
        if (playerCamera == null) playerCamera = Camera.main;
        if (partInfoPanel == null) partInfoPanel = GetComponentInChildren<MotorsportPartInfoPanel>(true);
        if (raceCarRoot == null && driverSeatPoint != null) raceCarRoot = driverSeatPoint.parent;
        if (dashboard != null) dashboard.gameObject.SetActive(false);
        ConfigureSeatedControlsPrompt();
        if (enterPrompt != null) enterPrompt.SetActive(false);
        rpm = idleRpm;
        TrySubscribe();
    }

    private void OnEnable() => TrySubscribe();

    // The existing EnterCarPrompt is now a seated-only pedal instruction sign.
    // Keep its hierarchy/Transform untouched so the user's Scene layout is preserved.
    private void ConfigureSeatedControlsPrompt()
    {
        if (enterPrompt == null) return;
        TMP_Text label = enterPrompt.GetComponentInChildren<TMP_Text>(true);
        if (label == null) return;
        label.text = "RIGHT TRIGGER  =  THROTTLE\nLEFT TRIGGER  =  BRAKE";
        label.enableAutoSizing = true;
        label.fontSize = 24f;
        label.fontSizeMin = 17f;
        label.fontSizeMax = 24f;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private void TrySubscribe()
    {
        if (isSubscribed || GameManager.Instance == null || GameManager.Instance.VRInput == null)
            return;
        vrInput = GameManager.Instance.VRInput;
        vrInput.RightGripPressed += ToggleSeat;
        vrInput.RightSecondaryPressed += ExitViaB;
        isSubscribed = true;
    }

    private void OnDisable()
    {
        if (IsSeated) ExitCar();
        if (!isSubscribed) return;
        if (vrInput != null)
        {
            vrInput.RightGripPressed -= ToggleSeat;
            vrInput.RightSecondaryPressed -= ExitViaB;
        }
        isSubscribed = false;
        vrInput = null;
    }

    private void Update()
    {
        if (!isSubscribed) TrySubscribe();

#if UNITY_EDITOR
        if (keyboardTestingInEditor && Keyboard.current != null)
        {
            if (Keyboard.current.eKey.wasPressedThisFrame) ToggleSeat();
            if (IsSeated && Keyboard.current.escapeKey.wasPressedThisFrame) ExitCar();
        }
#endif
        if (!IsSeated || dashboard == null) return;

        float throttle = vrInput != null ? Mathf.Clamp01(vrInput.RightTrigger) : 0f;
        float brake = vrInput != null ? Mathf.Clamp01(vrInput.LeftTrigger) : 0f;
#if UNITY_EDITOR
        if (keyboardTestingInEditor && Keyboard.current != null)
        {
            throttle = Mathf.Max(throttle, Keyboard.current.rKey.isPressed ? 1f : 0f);
            brake = Mathf.Max(brake, Keyboard.current.fKey.isPressed ? 1f : 0f);
        }
#endif
        // No actual engine simulation here: brake affects only its bar, not engine RPM.
        float targetRpm = Mathf.Lerp(idleRpm, maximumRpm, throttle);
        float speed = targetRpm > rpm ? rpmRisePerSecond : rpmFallPerSecond;
        rpm = Mathf.MoveTowards(rpm, targetRpm, speed * Time.deltaTime);
        dashboard.SetReadings(throttle, brake, rpm, idleRpm, maximumRpm);
    }

    private void ToggleSeat()
    {
        if (IsSeated) ExitCar();
        else EnterCar();
    }

    private void ExitViaB()
    {
        if (allowBToExit && IsSeated) ExitCar();
    }

    public void EnterCar()
    {
        if (IsSeated) return;
        if (xrOrigin == null || playerCamera == null || driverSeatPoint == null || dashboard == null)
        {
            Debug.LogWarning("Motorsport Cockpit: missing XR Origin, Main Camera, DriverSeatPoint, or Dashboard reference.");
            return;
        }

        bool ignoreDistance = allowEnterFromAnywhere;
#if UNITY_EDITOR
        ignoreDistance |= keyboardTestingInEditor;
#endif
        if (!ignoreDistance && Vector3.Distance(playerCamera.transform.position, driverSeatPoint.position) > enterRangeMeters)
        {
            Debug.Log("Motorsport Cockpit: move nearer to the car, then press RIGHT GRIP to sit down.");
            return;
        }

        previousOriginPosition = xrOrigin.position;
        previousOriginRotation = xrOrigin.rotation;

        // Avoid active teleport aiming and accidental part-selection while seated.
        if (playerLocomotion != null) playerLocomotion.DisableMovement();
        if (partInfoPanel != null) partInfoPanel.Hide();
        SaveAndDisableCarPartColliders();
        SaveAndHideRayLines();

        // Rotate the XR Origin around the *tracked head*, then align the actual
        // camera/head to the fixed driver seat. We never animate the camera itself.
        float deltaYaw = Mathf.DeltaAngle(playerCamera.transform.eulerAngles.y,
                                          driverSeatPoint.eulerAngles.y);
        xrOrigin.RotateAround(playerCamera.transform.position, Vector3.up, deltaYaw);
        xrOrigin.position += driverSeatPoint.position - playerCamera.transform.position;

        rpm = idleRpm;
        dashboard.gameObject.SetActive(true);
        if (enterPrompt != null) enterPrompt.SetActive(true);
        dashboard.SetReadings(0f, 0f, rpm, idleRpm, maximumRpm);
        IsSeated = true;
        Debug.Log("Motorsport Cockpit: seated. RIGHT trigger=throttle, LEFT trigger=brake. RIGHT GRIP or B=exit.");
    }

    public void ExitCar()
    {
        if (!IsSeated) return;
        IsSeated = false;
        if (dashboard != null) dashboard.gameObject.SetActive(false);
        if (enterPrompt != null) enterPrompt.SetActive(false);
        if (xrOrigin != null)
        {
            xrOrigin.SetPositionAndRotation(previousOriginPosition, previousOriginRotation);
        }
        RestoreCarPartColliders();
        RestoreRayLines();
        if (playerLocomotion != null) playerLocomotion.EnableMovement();
        Debug.Log("Motorsport Cockpit: exited; locomotion and car selection restored.");
    }

    private void SaveAndDisableCarPartColliders()
    {
        savedColliders.Clear();
        if (raceCarRoot == null) return;
        MotorsportPart[] parts = raceCarRoot.GetComponentsInChildren<MotorsportPart>(true);
        foreach (MotorsportPart part in parts)
        {
            Collider[] colliders = part.GetComponentsInChildren<Collider>(true);
            foreach (Collider collider in colliders)
            {
                if (collider == null || savedColliders.ContainsKey(collider)) continue;
                savedColliders[collider] = collider.enabled;
                collider.enabled = false;
            }
        }
    }

    private void RestoreCarPartColliders()
    {
        foreach (KeyValuePair<Collider, bool> item in savedColliders)
            if (item.Key != null) item.Key.enabled = item.Value;
        savedColliders.Clear();
    }

    private void SaveAndHideRayLines()
    {
        savedRayObjects.Clear();
        if (xrOrigin == null) return;
        foreach (LineRenderer line in xrOrigin.GetComponentsInChildren<LineRenderer>(true))
        {
            if (line == null || line.gameObject == xrOrigin.gameObject) continue;
            string label = line.gameObject.name;
            if (label.IndexOf("Line", StringComparison.OrdinalIgnoreCase) < 0) continue;
            GameObject go = line.gameObject;
            if (savedRayObjects.ContainsKey(go)) continue;
            savedRayObjects[go] = go.activeSelf;
            go.SetActive(false);
        }
    }

    private void RestoreRayLines()
    {
        foreach (KeyValuePair<GameObject, bool> item in savedRayObjects)
            if (item.Key != null) item.Key.SetActive(item.Value);
        savedRayObjects.Clear();
    }
}
