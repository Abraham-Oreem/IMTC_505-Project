using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using UnityEngine.SceneManagement;

/// <summary>
/// Per-session, event-driven Ice Cream Club tutorial.
/// Keeps the existing Grip/gameplay logic. Shows one floating arrow for the
/// current action and a readable, camera-facing world-space HUD.
/// </summary>
[DisallowMultipleComponent]
public class IceCreamTutorial : MonoBehaviour
{
    [Header("World-space HUD")]
    public Canvas hudCanvas;
    public TextMeshProUGUI instructionText;
    [Range(0.7f, 2f)] public float distanceFromEyes = 1.30f;
    [Range(-0.5f, 0.2f)] public float verticalOffset = -0.27f;
    [Range(1f, 20f)] public float followSpeed = 9f;
    public bool showTutorial = true;
    [HideInInspector] // Legacy serialized option: tutorial now restarts on every game launch.
    public bool alwaysShowForTesting = false;

    [Header("Tutorial activation zone")]
    [Tooltip("Use the cyan Cylinder on the ground. Tutorial text and arrows are visible ONLY while inside its circular footprint.")]
    public Transform tutorialZone;
    [Range(0f, 0.5f)] public float zonePadding = 0.08f;
    [Tooltip("Legacy setting retained for existing scene references. Zone detection now uses the player position projected onto the ground, so cylinder height is irrelevant.")]
    [Range(0.5f, 3f)] public float zoneMaxHeadHeight = 2.3f;
    [Tooltip("Press X on the LEFT Quest controller to show/restart the tutorial. Press Y to dismiss it.")]
    [UnityEngine.Serialization.FormerlySerializedAs("enableAReplay")]
    public bool enableXReplay = true;

    [Header("Animated target arrow")]
    public bool showTargetArrow = true;
    [Min(0.05f)] public float arrowHeightAboveItem = 0.30f;
    [Range(0.01f, 0.18f)] public float arrowBobAmplitude = 0.075f;
    [Range(0.25f, 5f)] public float arrowBobsPerSecond = 1.5f;
    [Range(0.5f, 2f)] public float arrowSize = 1.0f;
    public Color arrowColor = new Color(1.0f, 0.18f, 0.58f, 0.58f);

    private bool hasContainer;
    private bool hasScoop;
    private bool scooped;
    private bool deposited;
    private bool sprinkled;
    private bool fruitPlaced;
    private bool decorPlaced;
    private bool presented;
    private bool finished;
    private bool dismissedByY;
    private int stage = -1;
    private Transform headset;
    private Camera headsetCamera;
    private bool missingCameraLogged;
    private IceCreamGameplay gameplay;
    private GameObject arrow;
    private Transform currentTarget;
    private IceCreamInteractionItem currentItem;
    private float nextTargetRefresh;
    private InputManager input;
    private bool inZone;
    private bool warnedMissingZone;

    [Header("Tutorial HUD Style")]
    [SerializeField] private Color hudBackgroundColor = new Color(0.96f, 0.28f, 0.60f, 0.78f);
    [SerializeField, Min(0f)] private float hudCornerRadius = 18f;
    [SerializeField, Min(0f)] private float hudBorderWidth = 3f;
    private Texture2D hudRoundedTexture;
    private Sprite hudRoundedSprite;


    private static readonly string[] Messages =
    {
        "1/8  Pick up a CONE or CUP with Grip.",
        "2/8  Keep holding your cup. Use the other Grip to grab the SCOOP by its handle.",
        "3/8  Touch a flavor with the SCOOP HEAD to collect a ball. Press B to discard the ball.",
        "4/8  Bring the loaded scoop to your cup or cone to add the ball. Up to THREE balls!",
        "5/8  Grab a TOPPING SHAKER, turn it upside down, and SHAKE over the ice cream.",
        "6/8  Grab a CHERRY or BLUEBERRIES and touch the ice cream to add fruit.",
        "7/8  Add ONE decoration: umbrella, candy cane, or magic wand.",
        "8/8  Place your dessert, cup, or cone onto an EMPTY PAD on the display stand (up to three)."
    };

    private void Awake()
    {
        gameplay = GetComponent<IceCreamGameplay>();
        ResolveHUD();
        FindTutorialZone();
        // Always begin a new lesson on every application/scene launch. No PlayerPrefs gate.
        finished = !showTutorial;
        if (hudCanvas != null) hudCanvas.gameObject.SetActive(!finished);
    }

    private void ResolveHUD()
    {
        if (hudCanvas == null)
        {
            foreach (Canvas c in GetComponentsInChildren<Canvas>(true))
            {
                if (c.name == "IceCream_TutorialHUD") { hudCanvas = c; break; }
            }
        }
        if (hudCanvas != null && instructionText == null)
            instructionText = hudCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
    }

    private void LocateHeadset()
    {
        if (headsetCamera != null && headsetCamera.isActiveAndEnabled)
        {
            headset = headsetCamera.transform;
            return;
        }
        // In the Unity Editor, Camera.main may be a non-VR camera. Prefer the
        // active stereo camera when available so the tutorial follows the headset.
        Camera candidate = null;
        foreach (Camera camera in Camera.allCameras)
        {
            if (camera != null && camera.isActiveAndEnabled && camera.stereoEnabled)
            {
                candidate = camera;
                break;
            }
        }
        if (candidate == null)
        {
            candidate = Camera.main;
            if (candidate == null || !candidate.isActiveAndEnabled)
            {
                foreach (Camera camera in Camera.allCameras)
                {
                    if (camera != null && camera.isActiveAndEnabled)
                    {
                        candidate = camera;
                        break;
                    }
                }
            }
        }
        if (candidate == null) return;
        headsetCamera = candidate;
        headset = candidate.transform;
        missingCameraLogged = false;
    }

    private void Start()
    {
        TrySubscribeTutorialButtons();
        FindTutorialZone();
        ResolveHUD();
        if (hudCanvas == null || instructionText == null)
        {
            Debug.LogError("[IceCreamTutorial] Tutorial HUD not found. Run the existing Setup Display Stand and Tutorial menu once.", this);
            return;
        }
        // Detach at runtime to avoid mirrored/negative Booth scale; scene is unchanged.
        hudCanvas.transform.SetParent(null, true);
        hudCanvas.transform.localScale = Vector3.one * 0.002f;
        hudCanvas.renderMode = RenderMode.WorldSpace;
        hudCanvas.overrideSorting = true;
        hudCanvas.sortingOrder = 500;
        hudCanvas.enabled = true;
        hudCanvas.gameObject.SetActive(true);
        UnityEngine.UI.Image bg = hudCanvas.GetComponent<UnityEngine.UI.Image>();
        if (bg != null)
        {
            ApplyRoundedHUDBackground(bg);
            bg.enabled = true;
        }
        instructionText.gameObject.SetActive(true);
        instructionText.enabled = true;
        instructionText.color = Color.white;

        UpdateMessage();
        LocateHeadset();
        if (headset != null) FollowHeadset(true);
        if (showTargetArrow) CreateArrow();
        UpdateVisibility();
        Debug.Log("[IceCreamTutorial] HUD active, stage " + (stage + 1) + "/8. Arrow " + (showTargetArrow ? "on" : "off") + ".", this);
    }

    // Build the same transparent, rounded white-edge treatment as the Motorsport
    // intro, retaining the Ice Cream HUD's existing pink fill and layout.
    private void ApplyRoundedHUDBackground(UnityEngine.UI.Image bg)
    {
        if (hudRoundedSprite == null)
        {
            Rect rect = bg.rectTransform.rect;
            int width = Mathf.Clamp(Mathf.RoundToInt(rect.width), 2, 2048);
            int height = Mathf.Clamp(Mathf.RoundToInt(rect.height), 2, 2048);
            // The current prefab is 700 x 100 UI units. Keep the original bounds.
            float radius = Mathf.Clamp(hudCornerRadius, 0f, Mathf.Min(width, height) * 0.5f);
            float border = Mathf.Clamp(hudBorderWidth, 0f, Mathf.Min(width, height) * 0.5f);
            hudRoundedTexture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            hudRoundedTexture.name = "IceCreamTutorial_RoundedWhiteBorder";
            hudRoundedTexture.wrapMode = TextureWrapMode.Clamp;
            hudRoundedTexture.filterMode = FilterMode.Bilinear;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float dx = Mathf.Abs(x + 0.5f - width * 0.5f) - (width * 0.5f - radius);
                    float dy = Mathf.Abs(y + 0.5f - height * 0.5f) - (height * 0.5f - radius);
                    float d = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dy, 0f)).magnitude
                        + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                    float edge = border > 0f ? Mathf.Clamp01(d + border + 0.5f) : 0f;
                    Color color = Color.Lerp(hudBackgroundColor, Color.white, edge);
                    color.a *= Mathf.Clamp01(0.5f - d);
                    pixels[y * width + x] = color;
                }
            }
            hudRoundedTexture.SetPixels32(pixels);
            hudRoundedTexture.Apply(false, true);
            hudRoundedSprite = Sprite.Create(hudRoundedTexture,
                new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect);
        }
        bg.sprite = hudRoundedSprite;
        bg.type = UnityEngine.UI.Image.Type.Simple;
        bg.preserveAspect = false;
        bg.color = Color.white; // The sprite itself contains the pink fill and white border.
    }

    private void LateUpdate()
    {
        TrySubscribeTutorialButtons();
        if (headset == null || headsetCamera == null || !headsetCamera.isActiveAndEnabled)
        {
            LocateHeadset();
            if (headset == null && !missingCameraLogged)
            {
                Debug.LogWarning("[IceCreamTutorial] No active headset camera found. HUD will appear once a camera is active.", this);
                missingCameraLogged = true;
            }
        }
        UpdateVisibility();
        if (finished || !inZone) return;
        if (gameplay != null)
        {
            foreach (IceCreamInteractionItem item in gameplay.GetComponentsInChildren<IceCreamInteractionItem>(true))
            {
                if (item == null || !item.Held) continue;
                if (item.role == IceCreamInteractionItem.Role.Container) hasContainer = true;
                if (item.role == IceCreamInteractionItem.Role.Scoop) hasScoop = true;
            }
        }
        UpdateMessage();
        FollowHeadset();
        UpdateArrow();
    }

    private void OnDestroy()
    {
        if (input != null)
        {
            input.LeftPrimaryPressed -= ReplayWithX;
            input.LeftSecondaryPressed -= DismissWithY;
        }
        if (arrow != null) Destroy(arrow);
        if (hudRoundedSprite != null) Destroy(hudRoundedSprite);
        if (hudRoundedTexture != null) Destroy(hudRoundedTexture);
        // HUD was detached at runtime so it must be disposed of explicitly.
        if (hudCanvas != null && hudCanvas.transform.parent == null) Destroy(hudCanvas.gameObject);
    }

    private void TrySubscribeTutorialButtons()
    {
        if (input != null || GameManager.Instance == null) return;
        input = GameManager.Instance.VRInput;
        if (input == null) return;
        input.LeftPrimaryPressed += ReplayWithX;
        input.LeftSecondaryPressed += DismissWithY;
    }

    private void FindTutorialZone()
    {
        if (tutorialZone != null) return;
        // In the actual IceCream.unity, the cyan Cylinder is nested inside a
        // prefab/environment hierarchy, not a scene root. Search ALL descendants.
        // Do not move, resize, or reparent the user's existing Cylinder.
        Scene scene = gameObject.scene;
        if (!scene.IsValid()) return;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name != "IceCreamTutorialZone" && candidate.name != "Cylinder") continue;
                if (!candidate.gameObject.activeInHierarchy) continue;
                tutorialZone = candidate;
                Debug.Log("[IceCreamTutorial] Found cyan tutorial zone: " +
                    candidate.name + " (parent=" + candidate.parent?.name + ")", this);
                return;
            }
        }
        if (!warnedMissingZone)
        {
            Debug.LogWarning("[IceCreamTutorial] No scene-root Cylinder found. Assign Tutorial Zone in the Inspector.", this);
            warnedMissingZone = true;
        }
    }

    private bool HeadsetInsideZone()
    {
        if (headset == null || tutorialZone == null) return false;
        Collider c = tutorialZone.GetComponent<Collider>();
        Renderer r = tutorialZone.GetComponent<Renderer>();
        Bounds bounds;
        if (c != null && c.enabled) bounds = c.bounds;
        else if (r != null) bounds = r.bounds;
        else return false;
        if (bounds.extents.x <= 0.001f || bounds.extents.z <= 0.001f) return false;
        float x = (headset.position.x - bounds.center.x) / (bounds.extents.x + zonePadding);
        float z = (headset.position.z - bounds.center.z) / (bounds.extents.z + zonePadding);
        // A cylinder represents a circular/elliptical footprint, not its enclosing square.
        bool horizontal = x * x + z * z <= 1f;
        // The cyan Cylinder is a FLOOR marker, not a full-height trigger.
        // Compare horizontal XZ only: a standing player has their HEAD far above
        // a thin floor marker. Increasing the Cylinder height is unnecessary.
        return horizontal;
    }

    private void UpdateVisibility()
    {
        if (tutorialZone == null) FindTutorialZone();
        bool shouldShow = showTutorial && !finished && !dismissedByY && HeadsetInsideZone();
        if (inZone != shouldShow)
        {
            if (gameplay != null && hudCanvas != null) gameplay.PlayPickupSound();
            Debug.Log("[IceCreamTutorial] " + (shouldShow ? "Entered tutorial footprint; HUD visible." :
                "HUD hidden (outside zone or tutorial already completed).") +
                " zone=" + (tutorialZone != null ? tutorialZone.name : "missing") +
                " finished=" + finished, this);
        }
        inZone = shouldShow;
        if (hudCanvas != null && hudCanvas.gameObject.activeSelf != shouldShow)
            hudCanvas.gameObject.SetActive(shouldShow);
        if (arrow != null && !shouldShow) arrow.SetActive(false);
    }

    // Y dismisses the visible tutorial without changing gameplay or the scoop's B button.
    private void DismissWithY()
    {
        if (!showTutorial || finished || dismissedByY || !inZone) return;
        dismissedByY = true;
        UpdateVisibility();
        Debug.Log("[IceCreamTutorial] Y: tutorial hidden. Press X to show it again.", this);
    }

    // X restarts this session's lesson from step 1, including after completion.
    private void ReplayWithX()
    {
        if (!showTutorial || !enableXReplay) return;
        hasContainer = false;
        hasScoop = false;
        scooped = false;
        deposited = false;
        sprinkled = false;
        fruitPlaced = false;
        decorPlaced = false;
        presented = false;
        stage = -1;
        finished = false;
        dismissedByY = false;
        currentTarget = null;
        currentItem = null;
        nextTargetRefresh = 0f;
        ResolveHUD();
        LocateHeadset();
        UpdateMessage();
        UpdateVisibility();
        if (inZone && headset != null) FollowHeadset(true);
        if (inZone && showTargetArrow && arrow == null) CreateArrow();
        Debug.Log("[IceCreamTutorial] X: tutorial restarted. Text and arrows are shown only inside the cyan cylinder.", this);
    }

    [ContextMenu("Replay Tutorial For Testing")]
    private void ReplayForTesting() { ReplayWithX(); }

    public void NotifyScooped() { scooped = true; UpdateMessage(); }
    public void NotifyDeposited() { deposited = true; UpdateMessage(); }
    public void NotifySprinkled() { sprinkled = true; UpdateMessage(); }
    public void NotifyFruitAdded() { fruitPlaced = true; UpdateMessage(); }
    public void NotifyDecorationAdded() { decorPlaced = true; UpdateMessage(); }
    public void NotifyPresented() { presented = true; UpdateMessage(); }

    private void UpdateMessage()
    {
        if (finished) return;
        int next = 0;
        if (hasContainer) next++;
        if (next == 1 && hasScoop) next++;
        if (next == 2 && scooped) next++;
        if (next == 3 && deposited) next++;
        if (next == 4 && sprinkled) next++;
        if (next == 5 && fruitPlaced) next++;
        if (next == 6 && decorPlaced) next++;
        if (next == 7 && presented) next++;
        if (next >= Messages.Length)
        {
            finished = true;
            if (hudCanvas != null) hudCanvas.gameObject.SetActive(false);
            if (arrow != null) arrow.SetActive(false);
            Debug.Log("[IceCreamTutorial] Tutorial completed for this session. Restart game or press X to replay.", this);
            return;
        }
        if (next == stage) return;
        stage = next;
        currentTarget = null;
        currentItem = null;
        nextTargetRefresh = 0f;
        if (instructionText != null) instructionText.text = Messages[stage];
        Debug.Log("[IceCreamTutorial] " + Messages[stage], this);
    }

    private void FollowHeadset(bool immediate = false)
    {
        if (hudCanvas == null || headset == null) return;
        Vector3 target = headset.position + headset.forward * distanceFromEyes + headset.up * verticalOffset;
        // A Unity World Space Canvas / TextMeshProUGUI reads correctly when
        // its local RIGHT matches the viewer's RIGHT. Looking back toward the
        // eye with LookRotation(-forward) reverses the horizontal reading.
        // Match the headset orientation instead, without rotating the text child.
        Quaternion targetRot = headset.rotation;
        if (immediate)
        {
            hudCanvas.transform.SetPositionAndRotation(target, targetRot);
        }
        else
        {
            float alpha = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
            hudCanvas.transform.position = Vector3.Lerp(hudCanvas.transform.position, target, alpha);
            hudCanvas.transform.rotation = Quaternion.Slerp(hudCanvas.transform.rotation, targetRot, alpha);
        }
    }

    private void UpdateArrow()
    {
        if (!showTargetArrow || finished) { if (arrow != null) arrow.SetActive(false); return; }
        if (arrow == null) CreateArrow();
        if (arrow == null) return;
        if (Time.time >= nextTargetRefresh || currentTarget == null || !currentTarget.gameObject.activeInHierarchy)
        {
            FindTarget();
            nextTargetRefresh = Time.time + 0.25f;
        }
        if (currentTarget == null) { arrow.SetActive(false); return; }
        if (!arrow.activeSelf) arrow.SetActive(true);
        float top = currentTarget.position.y;
        if (currentItem != null)
        {
            foreach (Renderer r in currentItem.GetComponentsInChildren<Renderer>())
            {
                if (r != null && r.enabled && !r.gameObject.name.StartsWith("IceCream_Tutorial"))
                    top = Mathf.Max(top, r.bounds.max.y);
            }
        }
        float bob = Mathf.Sin(Time.time * Mathf.PI * 2f * arrowBobsPerSecond) * arrowBobAmplitude;
        arrow.transform.position = new Vector3(currentTarget.position.x, top + arrowHeightAboveItem + bob, currentTarget.position.z);
        // Yaw-only billboard: turn left/right toward the player, but stay upright.
        // Do not inherit headset pitch or roll: the arrow tip must keep pointing
        // straight down at the current tutorial item, even if the player looks up/down.
        if (headset != null)
        {
            Vector3 towardPlayer = headset.position - arrow.transform.position;
            towardPlayer.y = 0f;
            if (towardPlayer.sqrMagnitude > 0.001f)
                arrow.transform.rotation = Quaternion.LookRotation(towardPlayer, Vector3.up);
        }
        arrow.transform.localScale = Vector3.one * arrowSize;
    }

    private void FindTarget()
    {
        currentTarget = null;
        currentItem = null;
        if (gameplay == null || headset == null) return;

        if (stage == 7)
        {
            IceCreamPresentationStand stand = gameplay.GetComponentInChildren<IceCreamPresentationStand>(true);
            if (stand != null && stand.slots != null)
            {
                float bestDistance = float.PositiveInfinity;
                foreach (Transform slot in stand.slots)
                {
                    if (slot == null || slot.GetComponentInChildren<IceCreamInteractionItem>(true) != null) continue;
                    float distance = (slot.position - headset.position).sqrMagnitude;
                    if (distance < bestDistance) { bestDistance = distance; currentTarget = slot; }
                }
            }
            return;
        }

        float best = float.PositiveInfinity;
        foreach (IceCreamInteractionItem item in gameplay.GetComponentsInChildren<IceCreamInteractionItem>(true))
        {
            if (item == null || item.Consumed || !item.gameObject.activeInHierarchy) continue;
            bool valid = false;
            switch (stage)
            {
                case 0: valid = item.role == IceCreamInteractionItem.Role.Container && !item.Held; break;
                case 1: valid = item.role == IceCreamInteractionItem.Role.Scoop; break;
                case 2: valid = item.role == IceCreamInteractionItem.Role.FlavorTub; break;
                case 3: valid = item.role == IceCreamInteractionItem.Role.Container && item.Held; break;
                case 4: valid = item.role == IceCreamInteractionItem.Role.Shaker; break;
                case 5: valid = item.role == IceCreamInteractionItem.Role.Fruit; break;
                case 6: valid = item.role == IceCreamInteractionItem.Role.Decoration; break;
            }
            if (!valid) continue;
            float score = (item.transform.position - headset.position).sqrMagnitude;
            // Both cup and cone work. Slight preference for a cone when equally close.
            if (stage == 0 && !string.IsNullOrEmpty(item.itemKey) && item.itemKey.ToLowerInvariant().Contains("cone"))
                score -= 0.12f;
            if (score >= best) continue;
            best = score;
            currentItem = item;
            currentTarget = item.transform;
        }
    }

    private void CreateArrow()
    {
        if (arrow != null) return;
        arrow = new GameObject("IceCream_TutorialTargetArrow");
        // World-root object avoids inheriting any mirrored/scaled booth transform.
        // The arrow is created only at runtime and is cleaned up in OnDestroy.
        arrow.transform.SetParent(null, true);
        // Unlit material keeps the arrow bright and visible in a shadowed booth.
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("[IceCreamTutorial] No usable arrow shader found in the build.", this);
            Destroy(arrow);
            arrow = null;
            return;
        }
        Material mat = new Material(shader);
        mat.name = "TutorialArrow_FlatTransparent_Runtime";
        // The serialized old ArrowColor may have alpha=1: cap it in the runtime
        // material so existing scenes also receive the translucent arrow.
        Color tint = arrowColor;
        tint.a = Mathf.Min(tint.a, 0.58f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        // Configure the URP Unlit shader for real alpha blending, not just
        // a lower alpha value in an opaque material.
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
        if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 3f); // legacy Standard fallback
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        AddArrowMesh("FlatArrow", arrow.transform, BuildFlatArrow(), Vector3.zero, mat);
        arrow.SetActive(false);
    }

    private static void AddArrowMesh(string name, Transform parent, Mesh mesh, Vector3 localPosition, Material mat)
    {
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static Mesh BuildFlatArrow()
    {
        // One thin rectangle plus one wide triangle. Vertices lie on XY,
        // with a downward-pointing tip. Billboard rotation faces its front toward the headset.
        Vector3[] verts =
        {
            new Vector3(-0.034f,  0.17f, 0f),
            new Vector3( 0.034f,  0.17f, 0f),
            new Vector3( 0.034f,  0.04f, 0f),
            new Vector3(-0.034f,  0.04f, 0f),
            new Vector3(-0.115f,  0.04f, 0f),
            new Vector3( 0.115f,  0.04f, 0f),
            new Vector3( 0f,     -0.15f, 0f)
        };
        int[] tris =
        {
            0, 3, 1, 1, 3, 2, // rectangle (+Z facing)
            4, 6, 5           // arrow head (+Z facing)
        };
        Mesh mesh = new Mesh { name = "IceCreamTutorial_FlatBillboardArrow" };
        mesh.vertices = verts;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

}
