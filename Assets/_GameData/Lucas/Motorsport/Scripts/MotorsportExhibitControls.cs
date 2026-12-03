using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEngine.InputSystem;
#endif

// Local to this exhibit. Never deactivate campus objects or change their colliders.
[DefaultExecutionOrder(100)]
public sealed class MotorsportExhibitControls : MonoBehaviour
{
    [Header("Existing objects")]
    [SerializeField] private Transform raceCarRoot;
    [SerializeField] private Transform turntable;
    [Header("Legacy button defaults (used only when creating buttons)")]
    [SerializeField] private Vector3 rotateButtonPosition = new Vector3(-0.32f, 0.19f, -2.58f);
    [SerializeField] private Vector3 lightsButtonPosition = new Vector3(0.32f, 0.19f, -2.58f);
    [SerializeField, Min(1)] private float rotationDegreesPerSecond = 9f;
    [SerializeField, Min(0.2f)] private float platformRadius = 2f;
    [SerializeField, Min(0)] private float spotlightIntensity = 10f;
    [Header("Dim environment (not hidden)")]
    [SerializeField, Range(0.02f, 0.5f)] private float environmentLightMultiplier = 0.12f;
    [SerializeField, Range(0.03f, 1f)] private float environmentMaterialMultiplier = 0.24f;
    [SerializeField, Range(0f, 0.5f)] private float environmentAmbient = 0.10f;
    [SerializeField, Range(0f, 0.3f)] private float darkSkyBrightness = 0.025f;
    [SerializeField, Range(0f, 80f)] private float buttonTilt = 55f;
    [SerializeField] private Vector3 buttonSize = new Vector3(0.34f, 0.135f, 0.045f);
    [SerializeField] private Material controlMaterial;
    [Header("Button feedback and lighting transition")]
    [SerializeField, Min(0.05f)] private float lightingFadeSeconds = 2f;
    [SerializeField, Min(0f)] private float buttonFontSize = 0.78f;
    [SerializeField, Range(1f, 1.6f)] private float buttonHoverBrightness = 1.28f;
    [SerializeField, Min(0.01f)] private float buttonHoverFadeSeconds = 0.10f;
    [SerializeField, Range(0f, 1f)] private float buttonHapticStrength = 0.35f;
    [SerializeField, Min(0.01f)] private float buttonHapticSeconds = 0.065f;
    [SerializeField, Min(0.1f)] private float dragStartDegrees = 2f;

    private MotorsportClub club;
    private MotorsportCockpitController cockpit;
    private MotorsportPartSelector selector;
    private HandInteractor hand;
    private Camera head;
    [Header("Editable prefab buttons (assigned by setup tool)")]
    [SerializeField] private Transform buttons;
    [SerializeField] private Collider rotateButton, lightsButton;
    [SerializeField] private TMP_Text rotateLabel, lightsLabel;
    private Vector3 rotateRestPosition, lightsRestPosition;
    private Renderer rotateButtonRenderer, lightsButtonRenderer;
    private MaterialPropertyBlock buttonHoverBlock;
    private float rotateHover, lightsHover;
    private Light[] spots;
    private bool autoRotate, wantsDark, appliedDark, dragging, wasPressed, wasGripPressed;
    private bool ownsTrigger, dragArmed;
    private float darkness;
    private float rotateFeedbackTime = -1f, lightsFeedbackTime = -1f;
    private const float FeedbackDuration = 0.18f;
    private Material oldSkybox, runtimeSkybox;
    private Color oldSky, oldEquator, oldGround;
    private readonly Dictionary<CanvasGroup, float> canvasAlphas = new Dictionary<CanvasGroup, float>();
    private readonly List<CanvasGroup> addedCanvasGroups = new List<CanvasGroup>();
    private static readonly string[] ColorProperties = { "_BaseColor", "_Color", "_TintColor", "_EmissionColor", "_EdgeColor", "_GlowColor" };
    private Vector3 previousDirection;
    private readonly Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();
    private readonly Dictionary<Material, Material> dimmedMaterials = new Dictionary<Material, Material>();
    private readonly Dictionary<SpriteRenderer, Color> spriteColors = new Dictionary<SpriteRenderer, Color>();
    private readonly Dictionary<Light, float> lightIntensities = new Dictionary<Light, float>();
    private AmbientMode oldAmbientMode;
    private Color oldAmbientLight, oldBackground;
    private float oldAmbientIntensity, oldReflection;
    private CameraClearFlags oldClearFlags;
    private Camera darkCamera;
    private Material buttonMaterial;
    private Transform playerRoot;
    public bool OwnsTrigger => ownsTrigger || dragging;

    private void Start()
    {
        club = GetComponent<MotorsportClub>();
        cockpit = GetComponent<MotorsportCockpitController>();
        selector = GetComponent<MotorsportPartSelector>();
        if (raceCarRoot == null) raceCarRoot = transform.Find("RaceCarRoot");
        if (turntable == null) turntable = transform.Find("Cylinder");
        if (raceCarRoot == null || turntable == null)
        {
            Debug.LogWarning("Motorsport: assign RaceCarRoot and Cylinder to Exhibit Controls.", this);
            enabled = false;
            return;
        }
        // Prefer the saved prefab hierarchy. Keep legacy fallback for an old,
        // unconverted prefab or disconnected scene instance.
        MigrateLegacyDefaults();
        if (buttons == null) buttons = transform.Find("Motorsport Exhibit Buttons");
        if (buttons == null)
        {
            Debug.LogWarning("Motorsport: using legacy runtime buttons. Run Tools/Motorsport/Create Editable Buttons to save them in the prefab.", this);
            buttonMaterial = CreateButtonMaterial(controlMaterial);
            CreateButtonHierarchy(buttonMaterial);
        }
        else if (!BindExistingButtons())
        {
            Debug.LogError("Motorsport: saved button references are incomplete. Check Button Face colliders and Label components.", this);
            enabled = false;
            return;
        }
        rotateButtonRenderer = rotateButton.GetComponent<Renderer>();
        lightsButtonRenderer = lightsButton.GetComponent<Renderer>();
        rotateRestPosition = rotateButton.transform.parent.localPosition;
        lightsRestPosition = lightsButton.transform.parent.localPosition;
        buttonHoverBlock = new MaterialPropertyBlock();
        spots = new Light[3];
        Vector3[] offsets = { new Vector3(-2.5f, 3.5f, -2.1f), new Vector3(2.5f, 3.5f, -1.3f), new Vector3(0f, 3.8f, 2.5f) };
        Color[] colors = { Color.white, new Color(0.72f, 0.85f, 1f), new Color(1f, 0.92f, 0.8f) };
        for (int i = 0; i < spots.Length; i++)
        {
            var obj = new GameObject("Exhibit Spotlight " + (i + 1));
            obj.transform.SetParent(transform, false);
            obj.transform.position = turntable.position + transform.TransformDirection(offsets[i]);
            obj.transform.LookAt(turntable.position + Vector3.up * 0.65f);
            Light light = obj.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 9f;
            light.spotAngle = 58f;
            light.innerSpotAngle = 35f;
            light.color = colors[i];
            light.intensity = spotlightIntensity;
            light.shadows = LightShadows.None;
            light.enabled = false;
            spots[i] = light;
        }
        RefreshLabels();
        buttons.gameObject.SetActive(false);
    }

    private void MigrateLegacyDefaults()
    {
        if (turntable == null) turntable = transform.Find("Cylinder");
        Vector3 centre = turntable != null ? transform.InverseTransformPoint(turntable.position) : new Vector3(0f, 0.05f, -0.4f);
        if (rotateButtonPosition == new Vector3(-0.48f, 0.85f, -2.65f))
            rotateButtonPosition = centre + new Vector3(-0.32f, 0.14f, -2.18f);
        if (lightsButtonPosition == new Vector3(0.48f, 0.85f, -2.65f))
            lightsButtonPosition = centre + new Vector3(0.32f, 0.14f, -2.18f);
        if (Mathf.Approximately(spotlightIntensity, 5f)) spotlightIntensity = 10f;
        if (buttonSize == new Vector3(0.50f, 0.20f, 0.06f)) buttonSize = new Vector3(0.34f, 0.135f, 0.045f);
        if (Mathf.Approximately(buttonFontSize, 1.05f)) buttonFontSize = 0.78f;
    }

    private static Material CreateButtonMaterial(Material template)
    {
        Shader shader = template == null ? Shader.Find("Universal Render Pipeline/Unlit") : null;
        Material material = template != null ? new Material(template) : (shader != null ? new Material(shader) : null);
        if (material == null) return null;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", new Color(0.045f, 0.16f, 0.28f));
        if (material.HasProperty("_GlowStrength")) material.SetFloat("_GlowStrength", 0.15f);
        if (material.HasProperty("_EmissionColor"))
        {
            material.SetColor("_EmissionColor", new Color(0.08f, 0.23f, 0.4f));
            material.EnableKeyword("_EMISSION");
        }
        return material;
    }

    private void CreateButtonHierarchy(Material material)
    {
        buttons = new GameObject("Motorsport Exhibit Buttons").transform;
        buttons.SetParent(transform, false);
        rotateButton = MakeButton("Rotate Button", rotateButtonPosition, material, out rotateLabel);
        lightsButton = MakeButton("Lights Button", lightsButtonPosition, material, out lightsLabel);
        RefreshLabels();
    }

    private bool BindExistingButtons()
    {
        if (rotateButton == null) rotateButton = buttons.Find("Rotate Button/Button Face")?.GetComponent<Collider>();
        if (lightsButton == null) lightsButton = buttons.Find("Lights Button/Button Face")?.GetComponent<Collider>();
        if (rotateLabel == null) rotateLabel = buttons.Find("Rotate Button/Label")?.GetComponent<TMP_Text>();
        if (lightsLabel == null) lightsLabel = buttons.Find("Lights Button/Label")?.GetComponent<TMP_Text>();
        return rotateButton != null && lightsButton != null && rotateLabel != null && lightsLabel != null &&
            rotateButton.transform.IsChildOf(buttons) && lightsButton.transform.IsChildOf(buttons) &&
            rotateButton.GetComponent<Renderer>() != null && lightsButton.GetComponent<Renderer>() != null;
    }

#if UNITY_EDITOR
    // Called only by the editor migration tool; the generated objects are saved
    // as ordinary prefab children, with references and a persistent material.
    public Material CreateEditableButtonMaterial() => CreateButtonMaterial(controlMaterial);

    public bool SetupEditableButtons(Material persistentMaterial)
    {
        if (buttons == null) buttons = transform.Find("Motorsport Exhibit Buttons");
        if (buttons != null) return BindExistingButtons(); // never reset edited transforms
        if (persistentMaterial == null) return false;
        MigrateLegacyDefaults();
        CreateButtonHierarchy(persistentMaterial);
        return BindExistingButtons();
    }
#endif

    private Collider MakeButton(string name, Vector3 localPosition, Material material, out TMP_Text label)
    {
        var root = new GameObject(name);
        root.transform.SetParent(buttons, false);
        root.transform.localPosition = localPosition;
        root.transform.localRotation = Quaternion.Euler(buttonTilt, 0f, 0f);
        var face = GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name = "Button Face";
        face.transform.SetParent(root.transform, false);
        face.transform.localScale = buttonSize;
        if (material != null) face.GetComponent<Renderer>().sharedMaterial = material;
        var textObject = new GameObject("Label");
        textObject.transform.SetParent(root.transform, false);
        textObject.transform.localPosition = new Vector3(0, 0, -buttonSize.z * 0.5f - 0.008f);
        label = textObject.AddComponent<TextMeshPro>();
        label.fontSize = buttonFontSize;
        label.enableAutoSizing = true;
        label.fontSizeMin = buttonFontSize * 0.65f;
        label.fontSizeMax = buttonFontSize;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.rectTransform.sizeDelta = new Vector2(buttonSize.x * 0.92f, buttonSize.y * 0.85f);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        return face.GetComponent<Collider>();
    }

    public void SetDark(bool dark)
    {
        wantsDark = dark;
        RefreshLabels();
    }

    public void LeaveExhibit()
    {
        autoRotate = false;
        dragging = dragArmed = false;
        ownsTrigger = false;
        SetDark(false);
    }

    private void RefreshLabels()
    {
        if (rotateLabel != null) rotateLabel.text = autoRotate ? "STOP" : "ROTATE";
        if (lightsLabel != null) lightsLabel.text = wantsDark ? "LIGHTS ON" : "LIGHTS OFF";
    }

    private void ResolveRig()
    {
        if (GameManager.Instance != null && GameManager.Instance.player != null)
        {
            playerRoot = GameManager.Instance.player.transform;
            if (head == null) head = playerRoot.GetComponentInChildren<Camera>();
        }
        if (head == null) head = Camera.main;
        if (hand == null)
            foreach (var item in FindObjectsByType<HandInteractor>(FindObjectsSortMode.None))
                if (item.Hand == Hand.Right) { hand = item; break; }
    }

    private bool GetRay(out Ray ray, out bool pressed, out bool usingMouse)
    {
        pressed = GameManager.Instance != null && GameManager.Instance.VRInput != null && GameManager.Instance.VRInput.RightTrigger >= 0.55f;
        ray = default;
        usingMouse = false;
#if UNITY_EDITOR
        if (!pressed && Mouse.current != null && head != null)
        {
            usingMouse = true;
            pressed = Mouse.current.leftButton.isPressed;
            ray = head.ScreenPointToRay(Mouse.current.position.ReadValue());
            return true;
        }
#endif
        if (hand == null || hand.RayOrigin == null) return false;
        ray = new Ray(hand.RayOrigin.position, hand.RayDirection);
        return true;
    }

    public bool IsControlRay(Ray ray)
    {
        if (buttons == null || !buttons.gameObject.activeInHierarchy) return false;
        return GetControl(ray, out _, out _) != 0;
    }

    // 1=rotation button, 2=lighting button, 3=platform surface. Do not steal rays hitting a car part first.
    private int GetControl(Ray ray, out Vector3 direction, out float distance)
    {
        direction = Vector3.zero;
        distance = 8f;
        int result = 0;
        if (rotateButton != null && rotateButton.Raycast(ray, out RaycastHit rh, distance)) { distance = rh.distance; result = 1; }
        if (lightsButton != null && lightsButton.Raycast(ray, out RaycastHit lh, distance)) { distance = lh.distance; result = 2; }
        Plane plane = new Plane(Vector3.up, turntable.position + Vector3.up * 0.05f);
        if (result == 0 && plane.Raycast(ray, out float t) && t < distance)
        {
            Vector3 flat = Vector3.ProjectOnPlane(ray.GetPoint(t) - turntable.position, Vector3.up);
            if (flat.sqrMagnitude <= platformRadius * platformRadius && flat.sqrMagnitude > 0.04f)
            { distance = t; direction = flat.normalized; result = 3; }
        }
        if (result == 0) return 0;
        if (Physics.Raycast(ray, out RaycastHit obstruction, Mathf.Max(0f, distance - 0.025f), ~0, QueryTriggerInteraction.Ignore))
        {
            // A hit on either button is allowed; a part or other solid object in front is not.
            if (obstruction.collider != rotateButton && obstruction.collider != lightsButton) return 0;
        }
        return result;
    }

    private void Rotate(float angle)
    {
        raceCarRoot.RotateAround(turntable.position, Vector3.up, angle);
        turntable.Rotate(Vector3.up, angle, Space.World);
    }

    private void Update()
    {
        if (buttons == null || club == null) return;
        ResolveRig();
        bool seated = cockpit != null && cockpit.IsSeated;
        bool allowed = club.CanInteract && !seated;
        // Keep buttons visible while reading part intro, but don't steal its drag input.
        bool intro = selector != null && selector.IsInfoOpen;
        bool showButtons = allowed;
        buttons.gameObject.SetActive(showButtons);
        bool rayValid = GetRay(out Ray ray, out bool pressed, out bool usingMouse);
        bool gripPressed = GameManager.Instance != null && GameManager.Instance.VRInput != null &&
            GameManager.Instance.VRInput.RightGrip >= 0.5f;
        int hoveredButton = 0;
        bool fresh = pressed && !wasPressed;
        bool freshGrip = gripPressed && !wasGripPressed;
        wasPressed = pressed;
        wasGripPressed = gripPressed;
        if (!allowed || intro || !rayValid || (hand != null && hand.IsHoldingSomething))
        {
            dragging = dragArmed = ownsTrigger = false;
        }
        else
        {
            if (!pressed) dragging = dragArmed = ownsTrigger = false;
            int control = pressed ? GetControl(ray, out _, out _) : 0;
            // Aiming is visual feedback only. Never toggle or pause rotation here.
            if (!dragging && (control == 1 || control == 2)) hoveredButton = control;
            // Only a fresh Trigger press on the platform arms a manual drag.
            // Pointing at a button does not change the rotation state.
            if (fresh && control == 3)
            {
                GetControl(ray, out previousDirection, out _);
                dragArmed = true;
            }
            // A new Grip press while Trigger points at a button is required in VR.
            if (pressed && !dragging && (usingMouse ? fresh : freshGrip) && (control == 1 || control == 2))
            {
                dragArmed = false;
                if (control == 1) { autoRotate = !autoRotate; RefreshLabels(); }
                else SetDark(!wantsDark);
                PlayButtonFeedback(control, usingMouse);
            }
            // A stationary pointing ray is not a drag. Only meaningful angular
            // movement pauses auto-rotation, until the Trigger is released.
            if (dragArmed || dragging)
            {
                Plane plane = new Plane(Vector3.up, turntable.position + Vector3.up * 0.05f);
                if (plane.Raycast(ray, out float t) && t < 12f)
                {
                    Vector3 flat = Vector3.ProjectOnPlane(ray.GetPoint(t) - turntable.position, Vector3.up);
                    if (flat.sqrMagnitude > 0.04f)
                    {
                        Vector3 next = flat.normalized;
                        float delta = Vector3.SignedAngle(previousDirection, next, Vector3.up);
                        if (dragging || (control == 3 && Mathf.Abs(delta) >= dragStartDegrees))
                        {
                            dragging = true;
                            Rotate(Mathf.Clamp(delta, -20f, 20f));
                            previousDirection = next;
                        }
                    }
                }
            }
            ownsTrigger = pressed && (dragging || dragArmed || control != 0);
        }
        // Ray ownership prevents competing selections, not automatic rotation.
        if (allowed && !intro && autoRotate && !dragging) Rotate(rotationDegreesPerSecond * Time.deltaTime);
        UpdateButtonHover(rotateButtonRenderer, hoveredButton == 1, ref rotateHover);
        UpdateButtonHover(lightsButtonRenderer, hoveredButton == 2, ref lightsHover);
        AnimateButton(rotateButton, ref rotateFeedbackTime);
        AnimateButton(lightsButton, ref lightsFeedbackTime);
        bool shouldDark = wantsDark && club.IsInsideExhibit && !club.IsMenuOpen && head != null;
        UpdateLighting(shouldDark);
    }

    // Per-renderer overrides keep the other button and shared asset unchanged.
    private void UpdateButtonHover(Renderer renderer, bool hovered, ref float amount, bool immediate = false)
    {
        if (renderer == null || buttonHoverBlock == null) return;
        float target = hovered ? 1f : 0f;
        float next = immediate ? target : Mathf.MoveTowards(amount, target,
            Time.unscaledDeltaTime / Mathf.Max(0.01f, buttonHoverFadeSeconds));
        if (next == amount && !immediate) return;
        amount = next;
        Material material = renderer.sharedMaterial;
        if (material == null) return;
        float multiplier = Mathf.Lerp(1f, buttonHoverBrightness, amount);
        renderer.GetPropertyBlock(buttonHoverBlock);
        string colorProperty = material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
        if (material.HasProperty(colorProperty))
        {
            Color color = material.GetColor(colorProperty);
            buttonHoverBlock.SetColor(colorProperty,
                new Color(color.r * multiplier, color.g * multiplier, color.b * multiplier, color.a));
        }
        if (material.HasProperty("_GlowStrength"))
            buttonHoverBlock.SetFloat("_GlowStrength", material.GetFloat("_GlowStrength") * multiplier);
        if (material.HasProperty("_EmissionColor"))
        {
            Color emission = material.GetColor("_EmissionColor");
            buttonHoverBlock.SetColor("_EmissionColor", new Color(emission.r * multiplier,
                emission.g * multiplier, emission.b * multiplier, emission.a));
        }
        renderer.SetPropertyBlock(buttonHoverBlock);
    }

    private void PlayButtonFeedback(int control, bool usingMouse)
    {
        if (control == 1)
        {
            if (rotateFeedbackTime < 0f) rotateRestPosition = rotateButton.transform.parent.localPosition;
            rotateFeedbackTime = Time.unscaledTime;
        }
        else
        {
            if (lightsFeedbackTime < 0f) lightsRestPosition = lightsButton.transform.parent.localPosition;
            lightsFeedbackTime = Time.unscaledTime;
        }
        if (hand != null && !usingMouse) hand.SendHaptic(buttonHapticStrength, buttonHapticSeconds);
    }

    private void AnimateButton(Collider button, ref float started)
    {
        if (button == null || started < 0f) return;
        // Move the face and label together, a small press with a damped rebound.
        Transform root = button.transform.parent;
        Vector3 rest = button == rotateButton ? rotateRestPosition : lightsRestPosition;
        float t = Mathf.Clamp01((Time.unscaledTime - started) / FeedbackDuration);
        float press = Mathf.Sin(Mathf.PI * t) * 0.008f;
        float shake = Mathf.Sin(t * Mathf.PI * 6f) * (1f - t) * 0.003f;
        root.localPosition = rest + root.localRotation * new Vector3(shake, 0f, press);
        if (t >= 1f) { root.localPosition = rest; started = -1f; }
    }

    private bool Keep(Transform item)
    {
        return item == raceCarRoot || item.IsChildOf(raceCarRoot) || item == turntable || item.IsChildOf(turntable) ||
            item == buttons || item.IsChildOf(buttons) ||
            (playerRoot != null && (item == playerRoot || item.IsChildOf(playerRoot))) ||
            (head != null && (item == head.transform || item.IsChildOf(head.transform))) ||
            item.GetComponentInParent<MotorsportPartInfoPanel>() != null ||
            item.GetComponentInParent<ClubInfoPanel>() != null;
    }

    private void UpdateLighting(bool shouldDark)
    {
        if (shouldDark && !appliedDark) CaptureLighting();
        if (!appliedDark) return;
        float target = shouldDark ? 1f : 0f;
        if (darkness == target) return; // no per-frame material writes once fully dark
        darkness = Mathf.MoveTowards(darkness, target,
            Time.unscaledDeltaTime / Mathf.Max(0.05f, lightingFadeSeconds));
        float blend = Mathf.SmoothStep(0f, 1f, darkness);
        BlendLighting(blend);
        if (!shouldDark && darkness <= 0f) RestoreLighting();
    }

    private void CaptureLighting()
    {
        if (appliedDark || head == null) return;
        appliedDark = true;
        darkness = 0f;
        darkCamera = head;
        oldClearFlags = head.clearFlags; oldBackground = head.backgroundColor;
        oldAmbientMode = RenderSettings.ambientMode; oldAmbientLight = RenderSettings.ambientLight;
        oldSky = RenderSettings.ambientSkyColor; oldEquator = RenderSettings.ambientEquatorColor;
        oldGround = RenderSettings.ambientGroundColor;
        oldAmbientIntensity = RenderSettings.ambientIntensity; oldReflection = RenderSettings.reflectionIntensity;
        oldSkybox = RenderSettings.skybox;
        if (oldClearFlags == CameraClearFlags.Skybox && oldSkybox != null &&
            (oldSkybox.HasProperty("_Exposure") || oldSkybox.HasProperty("_Tint")))
        {
            runtimeSkybox = new Material(oldSkybox);
            RenderSettings.skybox = runtimeSkybox;
        }
        // Keep surroundings visible, including geometry with baked lighting or
        // unlit materials. Use cached runtime material copies, never edit assets.
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (Keep(r.transform)) continue;
            if (r is SpriteRenderer sprite)
            {
                spriteColors[sprite] = sprite.color;
                continue;
            }
            Material[] originals = r.sharedMaterials;
            Material[] copies = new Material[originals.Length];
            bool changed = false;
            for (int i = 0; i < originals.Length; i++)
            {
                copies[i] = GetDimmedMaterial(originals[i]);
                changed |= copies[i] != originals[i];
            }
            if (changed)
            {
                originalMaterials[r] = originals;
                r.sharedMaterials = copies;
            }
        }
        // Suppress distracting floating signs, not the environment geometry.
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (Keep(c.transform) || c.renderMode != RenderMode.WorldSpace) continue;
            // Alpha fade instead of abruptly disabling the canvas.
            CanvasGroup group = c.GetComponent<CanvasGroup>();
            if (group == null) { group = c.gameObject.AddComponent<CanvasGroup>(); addedCanvasGroups.Add(group); }
            if (!canvasAlphas.ContainsKey(group)) canvasAlphas[group] = group.alpha;
        }
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (System.Array.IndexOf(spots, l) >= 0) continue;
            lightIntensities[l] = l.intensity;
        }
        foreach (Light l in spots) if (l != null) { l.intensity = 0f; l.enabled = true; }
    }

    private static Color DimColor(Color color, float multiplier)
    {
        return new Color(color.r * multiplier, color.g * multiplier, color.b * multiplier, color.a);
    }

    private Material GetDimmedMaterial(Material source)
    {
        if (source == null) return null;
        if (dimmedMaterials.TryGetValue(source, out Material cached)) return cached;
        // Standard URP/Lit, Unlit and the project's reveal shaders use these
        // properties. Preserve textures, alpha, shader keywords and render queue.
        bool hasColor = false;
        foreach (string property in ColorProperties) if (source.HasProperty(property)) { hasColor = true; break; }
        if (!hasColor) return source;
        Material dim = new Material(source);
        dim.name = source.name + " (Motorsport dim runtime)";
        dimmedMaterials[source] = dim;
        return dim;
    }

    private void BlendLighting(float blend)
    {
        float lightMultiplier = Mathf.Lerp(1f, environmentLightMultiplier, blend);
        float materialMultiplier = Mathf.Lerp(1f, environmentMaterialMultiplier, blend);
        RenderSettings.ambientIntensity = oldAmbientIntensity * lightMultiplier;
        RenderSettings.reflectionIntensity = oldReflection * lightMultiplier;
        Color ambient = new Color(environmentAmbient, environmentAmbient, environmentAmbient * 1.15f);
        // Preserve the original ambient mode throughout the fade to avoid jumps.
        if (oldAmbientMode == AmbientMode.Flat) RenderSettings.ambientLight = Color.Lerp(oldAmbientLight, ambient, blend);
        else if (oldAmbientMode == AmbientMode.Trilight)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(oldSky, ambient, blend);
            RenderSettings.ambientEquatorColor = Color.Lerp(oldEquator, ambient, blend);
            RenderSettings.ambientGroundColor = Color.Lerp(oldGround, ambient, blend);
        }
        if (runtimeSkybox != null && oldSkybox != null)
        {
            float skyMultiplier = Mathf.Lerp(1f, darkSkyBrightness, blend);
            if (oldSkybox.HasProperty("_Exposure")) runtimeSkybox.SetFloat("_Exposure", oldSkybox.GetFloat("_Exposure") * skyMultiplier);
            else if (oldSkybox.HasProperty("_Tint")) runtimeSkybox.SetColor("_Tint", DimColor(oldSkybox.GetColor("_Tint"), skyMultiplier));
        }
        else if (darkCamera != null)
        {
            darkCamera.backgroundColor = Color.Lerp(oldBackground,
                new Color(darkSkyBrightness, darkSkyBrightness, darkSkyBrightness * 1.2f), blend);
            // For unsupported sky shaders, only the sky switches; geometry still fades.
            if (oldClearFlags == CameraClearFlags.Skybox)
                darkCamera.clearFlags = blend >= 0.999f ? CameraClearFlags.SolidColor : oldClearFlags;
        }
        foreach (var entry in lightIntensities) if (entry.Key != null) entry.Key.intensity = entry.Value * lightMultiplier;
        foreach (var entry in spriteColors) if (entry.Key != null) entry.Key.color = DimColor(entry.Value, materialMultiplier);
        foreach (var entry in canvasAlphas) if (entry.Key != null) entry.Key.alpha = entry.Value * (1f - blend);
        foreach (var entry in dimmedMaterials)
        {
            if (entry.Key == null || entry.Value == null) continue;
            foreach (string property in ColorProperties)
            {
                if (!entry.Key.HasProperty(property)) continue;
                bool emission = property == "_EmissionColor" || property == "_EdgeColor" || property == "_GlowColor";
                float multiplier = emission ? Mathf.Lerp(1f, environmentMaterialMultiplier * 0.25f, blend) : materialMultiplier;
                entry.Value.SetColor(property, DimColor(entry.Key.GetColor(property), multiplier));
            }
        }
        if (spots != null) foreach (Light l in spots) if (l != null) l.intensity = spotlightIntensity * blend;
    }

    private void RestoreLighting()
    {
        if (!appliedDark) return;
        appliedDark = false;
        darkness = 0f;
        foreach (var entry in originalMaterials) if (entry.Key != null) entry.Key.sharedMaterials = entry.Value;
        foreach (var entry in spriteColors) if (entry.Key != null) entry.Key.color = entry.Value;
        foreach (var entry in canvasAlphas) if (entry.Key != null) entry.Key.alpha = entry.Value;
        foreach (CanvasGroup group in addedCanvasGroups) if (group != null) Destroy(group);
        canvasAlphas.Clear(); addedCanvasGroups.Clear();
        foreach (var entry in lightIntensities) if (entry.Key != null) entry.Key.intensity = entry.Value;
        foreach (var entry in dimmedMaterials) if (entry.Value != null) Destroy(entry.Value);
        originalMaterials.Clear(); dimmedMaterials.Clear(); spriteColors.Clear(); lightIntensities.Clear();
        if (spots != null) foreach (Light l in spots) if (l != null) l.enabled = false;
        RenderSettings.ambientMode = oldAmbientMode;
        if (oldAmbientMode == AmbientMode.Flat) RenderSettings.ambientLight = oldAmbientLight;
        else { RenderSettings.ambientSkyColor = oldSky; RenderSettings.ambientEquatorColor = oldEquator; RenderSettings.ambientGroundColor = oldGround; }
        if (runtimeSkybox != null) { RenderSettings.skybox = oldSkybox; Destroy(runtimeSkybox); runtimeSkybox = null; }
        oldSkybox = null;
        RenderSettings.ambientIntensity = oldAmbientIntensity; RenderSettings.reflectionIntensity = oldReflection;
        if (darkCamera != null) { darkCamera.clearFlags = oldClearFlags; darkCamera.backgroundColor = oldBackground; }
        darkCamera = null;
    }

    private void OnDisable()
    {
        RestoreLighting();
        dragging = dragArmed = ownsTrigger = autoRotate = wantsDark = false;
        UpdateButtonHover(rotateButtonRenderer, false, ref rotateHover, true);
        UpdateButtonHover(lightsButtonRenderer, false, ref lightsHover, true);
        if (rotateFeedbackTime >= 0f && rotateButton != null) rotateButton.transform.parent.localPosition = rotateRestPosition;
        if (lightsFeedbackTime >= 0f && lightsButton != null) lightsButton.transform.parent.localPosition = lightsRestPosition;
        rotateFeedbackTime = lightsFeedbackTime = -1f;
        if (buttons != null) buttons.gameObject.SetActive(false);
    }
    private void OnDestroy() { RestoreLighting(); if (buttonMaterial != null) Destroy(buttonMaterial); }
}
