using UnityEngine;
using System.Reflection;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Motorsport-only static-part selection. Does not modify HandInteractor,
/// IGrabbable, ClubBase or the shared InputManager.
/// Hold right Trigger for the existing ray, then press right A to select.
/// Editor: hover with the mouse in Game view and left-click.
/// </summary>
public sealed class MotorsportPartSelector : MonoBehaviour
{
    [Header("The six children of RaceCarRoot")]
    [SerializeField] private MotorsportPart[] parts;
    [SerializeField] private MotorsportPartInfoPanel infoPanel;
    [SerializeField] private MotorsportClub club;

    [Header("VR ray (ideally the same Ray Origin used by right HandInteractor)")]
    [SerializeField] private Transform controllerRayOrigin;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float maxDistance = 8f;
    [SerializeField] private LayerMask raycastLayers = ~0;
    [SerializeField] private bool requireTriggerToHover = true;
    [Tooltip("Disable this when you want to restrict the exhibit to a started Club.")]
    [SerializeField] private bool allowBeforeClubActive = true;

    [Header("Visuals")]
    [SerializeField, Range(0.05f, 1f)] private float otherPartsAlpha = 0.22f;
    [SerializeField] private Color selectedGlow = new Color(0.15f, 0.45f, 1f);
    [SerializeField, Range(0f, 2f)] private float glowStrength = 0.85f;
    [Tooltip("Auto-assigned by Setup Wizard. Independent URP highlight supports textured OBJ parts and Quest 2.")]
    [SerializeField] private Material highlightMaterialTemplate;
    [Tooltip("Auto-assigned by Motorsport Setup Wizard; needed for reliable URP transparency on Quest.")]
    [SerializeField] private Material fadeMaterialTemplate;

    [Header("Overlapping nose/front-wing meshes")]
    [Tooltip("When Body and Front Wing both lie under the same ray, prefer Front Wing only when its hit is very close behind Body.")]
    [SerializeField] private bool preferFrontWingInOverlap = true;
    [SerializeField, Range(0f, 0.5f)] private float frontWingToleranceMeters = 0.22f;
    [SerializeField] private bool logSelectionsToConsole = true;

    private bool rightTriggerHeld;
    private bool subscribed;
    private MotorsportPart hovered;
    private MotorsportPart selected;
    private MotorsportPart visualFocus;
    // After closing a part's Intro, do not immediately re-highlight that same
    // part while the controller ray is still pointing at it.
    private MotorsportPart hoverSuppressedPart;
    private readonly RaycastHit[] hits = new RaycastHit[128];
    private Collider lastHoverCollider;

    private void Awake()
    {
        if (parts == null || parts.Length == 0)
            parts = GetComponentsInChildren<MotorsportPart>(true);
        if (club == null) club = GetComponent<MotorsportClub>();
        if (infoPanel == null) infoPanel = GetComponentInChildren<MotorsportPartInfoPanel>(true);
        if (playerCamera == null) playerCamera = Camera.main;
        if (parts != null)
            foreach (MotorsportPart part in parts)
                if (part != null)
                {
                    part.SetFadeTemplate(fadeMaterialTemplate);
                    part.SetHighlightTemplate(highlightMaterialTemplate);
                }
    }

    private void Start()
    {
        if (GameManager.Instance == null || GameManager.Instance.VRInput == null)
        {
            Debug.LogWarning("Motorsport: VR input is unavailable. Editor mouse testing still works.");
            return;
        }
        InputManager input = GameManager.Instance.VRInput;
        input.RightTriggerPressed += OnRightTriggerPressed;
        input.RightTriggerReleased += OnRightTriggerReleased;
        input.RightPrimaryPressed += SelectHovered;
        input.RightSecondaryPressed += CloseInfo;
        subscribed = true;

        if (controllerRayOrigin == null)
        {
            HandInteractor[] hands = FindObjectsByType<HandInteractor>(FindObjectsSortMode.None);
            foreach (HandInteractor hand in hands)
                if (hand.Hand == Hand.Right)
                {
                    // Read-only fallback for Prefab instances: teammate's rayOrigin
                    // is private, but we can use the same Transform at runtime.
                    FieldInfo field = typeof(HandInteractor).GetField("rayOrigin",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                    controllerRayOrigin = field != null ? field.GetValue(hand) as Transform : null;
                    if (controllerRayOrigin == null) controllerRayOrigin = hand.transform;
                    break;
                }
        }
        if (controllerRayOrigin == null)
            Debug.LogWarning("Motorsport: assign Controller Ray Origin from the right HandInteractor in Inspector.");
    }

    private void Update()
    {
        if (!allowBeforeClubActive && (club == null || club.State != ClubState.Active))
        {
            ApplyHover(null);
            return;
        }

        MotorsportPart next = null;
#if UNITY_EDITOR
        // The mouse makes it possible to test without rebuilding for Quest 2.
        if (!rightTriggerHeld && Mouse.current != null && playerCamera != null)
        {
            Vector2 cursor = Mouse.current.position.ReadValue();
            if (cursor.x >= 0 && cursor.x < Screen.width && cursor.y >= 0 && cursor.y < Screen.height)
            {
                next = FindHit(playerCamera.ScreenPointToRay(cursor));
                if (Mouse.current.leftButton.wasPressedThisFrame)
                {
                    ApplyHover(next);
                    SelectHovered();
                }
                if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                    CloseInfo();
            }
        }
        else
#endif
        if ((!requireTriggerToHover || rightTriggerHeld) && controllerRayOrigin != null)
        {
            // Matches Abraham's HandInteractor.UpdateRay(): -rayOrigin.forward.
            next = FindHit(new Ray(controllerRayOrigin.position, -controllerRayOrigin.forward));
        }

        // A closed Intro should leave the car in its normal appearance.
        // Hover becomes available again when the ray leaves that part,
        // moves to a different part, or the trigger is released.
        if (hoverSuppressedPart != null)
        {
            if (next == hoverSuppressedPart)
                next = null;
            else
                hoverSuppressedPart = null;
        }

        ApplyHover(next);
    }

    private MotorsportPart FindHit(Ray ray)
    {
        int count = Physics.RaycastNonAlloc(ray, hits, maxDistance, raycastLayers,
                                            QueryTriggerInteraction.Ignore);
        float bestDistance = float.PositiveInfinity;
        float frontWingDistance = float.PositiveInfinity;
        MotorsportPart bestPart = null;
        MotorsportPart frontWing = null;
        Collider bestCollider = null;
        Collider frontWingCollider = null;

        // IMPORTANT: inspect ALL intersections belonging to the six groups. A
        // collider on a booth or another object should not silently replace a car hit.
        for (int i = 0; i < count; i++)
        {
            Collider collider = hits[i].collider;
            if (collider == null) continue;
            MotorsportPart candidate = collider.GetComponentInParent<MotorsportPart>();
            if (!IsConfiguredPart(candidate)) continue;

            float distance = hits[i].distance;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestPart = candidate;
                bestCollider = collider;
            }
            if (candidate.PartId == "02_Front_Wing" && distance < frontWingDistance)
            {
                frontWingDistance = distance;
                frontWing = candidate;
                frontWingCollider = collider;
            }
        }

        // The model manifest puts Nose_Primary in 01_Body, and both groups can
        // geometrically overlap around the front. Never select an unhit wing:
        // this preference applies ONLY when its actual collider was also hit.
        if (preferFrontWingInOverlap && bestPart != null &&
            bestPart.PartId == "01_Body" && frontWing != null &&
            frontWingDistance <= bestDistance + frontWingToleranceMeters)
        {
            bestPart = frontWing;
            bestCollider = frontWingCollider;
        }
        lastHoverCollider = bestCollider;
        return bestPart;
    }

    private bool IsConfiguredPart(MotorsportPart candidate)
    {
        if (candidate == null || parts == null) return false;
        foreach (MotorsportPart part in parts)
            if (part == candidate) return true;
        return false;
    }

    private void ApplyHover(MotorsportPart next)
    {
        hovered = next;
        MotorsportPart wantedFocus = infoPanel != null && infoPanel.IsVisible ? selected : hovered;
        if (visualFocus == wantedFocus) return;
        visualFocus = wantedFocus;
        if (parts == null) return;
        foreach (MotorsportPart part in parts)
        {
            if (part == null) continue;
            MotorsportPart.Appearance appearance = wantedFocus == null
                ? MotorsportPart.Appearance.Normal
                : (part == wantedFocus
                   ? MotorsportPart.Appearance.Highlighted
                   : MotorsportPart.Appearance.Dimmed);
            part.SetAppearance(appearance, otherPartsAlpha, selectedGlow, glowStrength);
        }
    }

    private void SelectHovered()
    {
        if (hovered == null || infoPanel == null) return;
        selected = hovered;
        if (logSelectionsToConsole)
            Debug.Log("Motorsport hit: " + selected.PartId +
                      " | collider: " + (lastHoverCollider != null ? lastHoverCollider.name : "unknown"));
        infoPanel.Show(selected.DisplayName, selected.Introduction, selected.Picture);
        if (club != null) club.RegisterPartViewed(selected.PartId);
        // Force repaint when switching from one selected part to another.
        visualFocus = null;
        ApplyHover(hovered);
    }

    private void CloseInfo()
    {
        if (infoPanel == null || !infoPanel.IsVisible) return;

        // Without this suppression, ApplyHover(hovered) (or the very next
        // Update) would immediately re-highlight the same selected part.
        hoverSuppressedPart = selected;
        infoPanel.Hide();
        selected = null;
        hovered = null;
        visualFocus = null;
        RestoreNormalAppearance();
    }

    private void RestoreNormalAppearance()
    {
        if (parts == null) return;
        foreach (MotorsportPart part in parts)
            if (part != null)
                part.SetAppearance(MotorsportPart.Appearance.Normal,
                                   otherPartsAlpha, selectedGlow, glowStrength);
    }

    private void OnRightTriggerPressed() => rightTriggerHeld = true;
    private void OnRightTriggerReleased()
    {
        rightTriggerHeld = false;
        hoverSuppressedPart = null;
        ApplyHover(null);
    }

    private void OnDisable()
    {
        if (subscribed && GameManager.Instance != null && GameManager.Instance.VRInput != null)
        {
            InputManager input = GameManager.Instance.VRInput;
            input.RightTriggerPressed -= OnRightTriggerPressed;
            input.RightTriggerReleased -= OnRightTriggerReleased;
            input.RightPrimaryPressed -= SelectHovered;
            input.RightSecondaryPressed -= CloseInfo;
        }
        subscribed = false;
        hovered = null;
        selected = null;
        hoverSuppressedPart = null;
        if (infoPanel != null) infoPanel.Hide();
        RestoreNormalAppearance();
        visualFocus = null;
    }
}
