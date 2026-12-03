using System.Reflection;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

[DefaultExecutionOrder(600)]
public class CampusTutorial : MonoBehaviour
{
    enum Stage { Idle, Teleport, Arrived, FiveClubs, RevealClubs, RetractClubs, ClubInstructions, OpenMenu, MenuLesson, Complete }
    [Header("Prefab references")]
    public GameObject welcomeBoard;
    public BoxCollider startHitbox;
    public Button startButton;
    [Header("Scene references (auto-detected if empty)")]
    public PlayerLocomotion locomotion;
    public Transform head;
    public HandInteractor leftHand, rightHand;
    [Tooltip("Required. Place a scene Transform on the teleportable ground at the fixed target location.")]
    public Transform targetAnchor;
    [Header("Campus briefing")]
    public CampusMenu campusMenu;
    [Tooltip("Lock teleport while explaining; permit snap turning to see clubs behind the player.")]
    public bool allowSnapTurnDuringBriefing = true;
    [Min(.1f)] public float clubRevealInterval = .55f;
    [Min(1f)] public float clubBeaconHeight = 8f;
    [Min(1f)] public float iceCreamBeaconHeight = 5f;
    [Range(5f,45f)] public float clubFocusAngle = 22f;
    [Min(.05f)] public float clubFocusDwell = .20f;
    [Min(.12f)] public float clubBeaconWidth = .32f;
    [Min(.2f)] public float clubBeaconHaloWidth = .95f;
    [Min(.0022f)] public float clubBillboardScale = .0045f;
    [Min(.1f)] public float clubRetractDuration = .85f;
    [Header("Welcome board interaction")]
    [Tooltip("Show the Start Button controller hints only on the first visit to this scene in this game session.")]
    public bool showStartControllerHints = true;
    [Min(.1f)] public float startHintRadius = 3f;
    [Tooltip("Optional center for the hint range. Defaults to the Start Button position.")]
    public Transform startHintAnchor;
    public Hand startHintHand = Hand.Right;
    [Tooltip("Wait for the original controller hint to fade out before showing the next. Default fade-out takes 0.5 seconds.")]
    [Min(.5f)] public float startHintSwitchDelay = .55f;
    // Legacy serialized field; the hover mesh no longer needs a source Renderer.
    [HideInInspector] public Renderer startButtonRenderer;
    [Tooltip("Absolute board-local depth of the hover surface. Original gold front is 0.095 m; lettering begins at 0.098 m.")]
    [Range(.0952f,.0975f)] public float startHoverSurfaceDepth = .0965f;
    [Range(1f,2f)] public float startHoverBrightness = 1.25f;
    [HideInInspector] public float startHoverEmission = .45f; // legacy serialized value
    [Tooltip("Color of the physical button while aimed at; independent of scene lighting.")]
    public Color startHoverColor = new Color(1f, .89f, .49f, 1f);
    [Header("Start button haptics")]
    [Range(0,1)] public float hoverHapticAmplitude = .16f;
    [Min(.01f)] public float hoverHapticDuration = .045f;
    [Range(0,1)] public float selectHapticAmplitude = .55f;
    [Min(.01f)] public float selectHapticDuration = .13f;
    [Header("Tutorial settings")]
    [Range(.1f,.9f)] public float gripThreshold = .55f;
    [Range(.1f,.9f)] public float triggerThreshold = .35f;
    public bool debugInteraction = true;
    // Retain the legacy serialized setting for older scene/prefab instances.
    [HideInInspector] public float turnDegrees = 15f;
    public float targetRadius = .75f;
    [Header("Ground guide (yellow dashes)")]
    [Min(.05f)] public float dashLength = .28f;
    [Min(.05f)] public float dashGap = .18f;
    [Min(.01f)] public float dashWidth = .045f;
    [Header("HUD placement")]
    [Min(.6f)] public float hudDistance = 1.2f;
    public float hudHeight = .34f;
    public float hudFollowSpeed = 8f;
    [Tooltip("Maximum up/down tilt toward the player's eyes. Zero keeps the HUD upright.")]
    [Range(0f,45f)] public float hudMaxTiltDegrees = 25f;
    [Tooltip("Extra height for the compact club progress HUD, above the normal HUD position.")]
    [Range(0f,.5f)] public float clubProgressHeightOffset = .18f;
    [Tooltip("Maximum tilt of the elevated club name panels toward the player's eyes.")]
    [Range(0f,45f)] public float clubLabelMaxTiltDegrees = 30f;
    private Sprite roundedSprite;
    private Texture2D roundedTexture;
    private Sprite hudBorderSprite;
    private Texture2D hudBorderTexture;
    [Header("Tutorial HUD style")]
    [Range(1f, 12f)] public float hudBorderWidth = 4f;
    ControllerHints activeControllerHint;
    ControllerButton activeHintButton;
    Stage activeHintStage = Stage.Idle;
    [TextArea] public string finalHint = "Visit every club and complete its activity.\nExplore in any order.";
    public AudioSource feedbackAudio;
    [Header("Tutorial voice")]
    public bool enableNarration = true;
    [Range(0f,1f)] public float narrationVolume = .85f;
    public bool playWelcomeOnSceneStart = true;
    CampusTutorialVoice narration;
    // Scene reloads recreate this component, but the welcome history lasts for
    // the current application / Play Mode session, not across game launches.
    static readonly HashSet<string> welcomedScenes = new HashSet<string>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetWelcomeHistory() { welcomedScenes.Clear(); startHintScenes.Clear(); }
    // Independent of voice settings, so muted narration never changes first-visit behavior.
    static readonly HashSet<string> startHintScenes = new HashSet<string>();
    bool firstStartHintVisit, startHintConsumed;
    ControllerHints startHintOwner;
    ControllerButton startHintButton;
    bool startHintShowing;
    float startHintNextShowTime;
    GameObject startHoverSurface;
    Mesh startHoverMesh;
    Material startHoverMaterial;
    bool warnedMissingStartShader;
    static readonly int StartHighlightColor = Shader.PropertyToID("_HoverColor");
    bool leftAimLogged, rightAimLogged;
    bool leftAimResult, rightAimResult;
    void PlayVoice(params string[] clips) {
        if (!enableNarration) { StopVoice(); return; }
        if (!narration) narration = GetComponent<CampusTutorialVoice>();
        if (!narration) narration = gameObject.AddComponent<CampusTutorialVoice>();
        narration.PlaySequence(narrationVolume, clips);
    }
    void StopVoice() { if (narration) narration.StopNarration(); }
    public UnityEvent onTutorialCompleted;

    Stage stage;
    InputManager input;
    TMP_Text hudTitle, hudBody, hudFooter;
    GameObject hud, ring, guide;
    bool compactClubProgress;
    readonly List<LineRenderer> dashCores = new List<LineRenderer>();
    readonly List<LineRenderer> dashHalos = new List<LineRenderer>();
    const int MaxDashes = 160;
    LineRenderer core, halo, wave;
    Material ringMaterial;
    Vector3 target, lastRigPosition;
    bool rigMoved, pendingLeft, pendingRight, pendingExit;
    bool hooked;
    bool leftGripButton, rightGripButton, leftGripLast, rightGripLast;
    bool warnedMissing;
    readonly RaycastHit[] hoverHits = new RaycastHit[32];
    readonly Vector3[] menuCorners = new Vector3[4];
    bool leftHovered, rightHovered, movementLocked, menuGuideOwned;
    bool revealReady;
    int lastRevealedCount = -1;
    CampusTutorialClubReveal clubReveal;
    CampusTutorialMenuAnnotations menuAnnotations;
    PlayerLocomotion lockedPlayer;
    // Bright yellow is reserved for tutorial headings and physical button names.
    internal static readonly Color Gold = new Color32(255,240,138,255);
    internal static string HighlightButtons(string value) {
        if (string.IsNullOrEmpty(value)) return value;
        return System.Text.RegularExpressions.Regex.Replace(value,
            @"\b(?:Menu button|(?<=Press )Menu|Menu(?=:)|B|Trigger|Grip)\b",
            match => "<color=#FFF08A>" + match.Value + "</color>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
    static T ReadField<T>(object obj, string name, T fallback = default(T)) {
        if (obj == null) return fallback;
        var field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        return field != null && field.GetValue(obj) is T value ? value : fallback;
    }
    void Start() {
        // Migrate the old stock settings only; retain other Inspector customizations.
        if (Mathf.Approximately(clubBeaconHeight, 3.5f)) clubBeaconHeight = 8f;
        if (Mathf.Approximately(hudDistance, 1.7f)) hudDistance = 1.2f;
        if (Mathf.Approximately(hudHeight, .43f)) hudHeight = .34f;
        if (finalHint == "Explore the campus, visit every club, and complete its activity.\nYou can visit the clubs in any order.")
            finalHint = "Visit every club and complete its activity.\nExplore in any order.";
        Resolve(); if (!campusMenu) campusMenu=FindFirstObjectByType<CampusMenu>(); RefreshWelcomeCopy(); CreateHUD();
        var scene = gameObject.scene;
        string sceneKey = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
        firstStartHintVisit = startHintScenes.Add(sceneKey);
        if (enableNarration && playWelcomeOnSceneStart && stage == Stage.Idle && welcomeBoard && welcomeBoard.activeInHierarchy) {
            if (welcomedScenes.Add(sceneKey)) StartCoroutine(PlayWelcomeAfterReveal());
        }
    }
    // Update only the stock wording on the existing scene instance; retain custom board layout.
    void RefreshWelcomeCopy() {
        if (!welcomeBoard) return;
        foreach (var text in welcomeBoard.GetComponentsInChildren<TMP_Text>(true)) {
            if (text.text != null)
                text.text = text.text.Replace("New to VR? Start the tutorial below.",
                    "Let's review how to move around before exploring.")
                    .Replace("Let's review the controls before exploring.",
                    "Let's review how to move around before exploring.");
        }
    }
    System.Collections.IEnumerator PlayWelcomeAfterReveal() {
        yield return null;
        while (AudioManager.Instance != null && AudioManager.Instance.IsPlaying(SoundID.WorldReveal)) yield return null;
        if (isActiveAndEnabled && stage == Stage.Idle && welcomeBoard && welcomeBoard.activeInHierarchy) PlayVoice("welcome");
    }
    void Resolve() {
        var gm = GameManager.Instance;
        if (!locomotion || !locomotion.isActiveAndEnabled)
            locomotion = gm != null && gm.player && gm.player.isActiveAndEnabled ? gm.player : FindFirstObjectByType<PlayerLocomotion>();
        if (!head && locomotion) head = ReadField<Transform>(locomotion,"head");
        if (!head && Camera.main) head = Camera.main.transform;
        if (!startButton && welcomeBoard) {
            foreach (var button in welcomeBoard.GetComponentsInChildren<Button>(true))
                if (button.name == "StartTutorialButton") { startButton = button; break; }
        }
        if (!leftHand || !rightHand || !leftHand.isActiveAndEnabled || !rightHand.isActiveAndEnabled) {
            foreach (var h in FindObjectsByType<HandInteractor>(FindObjectsSortMode.None)) {
                if (!h.isActiveAndEnabled) continue;
                if (h.Hand == Hand.Left && (!leftHand || !leftHand.isActiveAndEnabled)) leftHand = h;
                if (h.Hand == Hand.Right && (!rightHand || !rightHand.isActiveAndEnabled)) rightHand = h;
            }
        }
        var current = gm != null ? gm.VRInput : null;
        if (input != current || !hooked) {
            UnbindInput();
            input = current;
            if (input != null) {
                input.LeftGripPressed += LeftGrip;
                input.RightGripPressed += RightGrip;
                input.LeftGripReleased += LeftRelease;
                input.RightGripReleased += RightRelease;
                input.RightSecondaryPressed += ExitPressed;
                // Do not start a tutorial from a Grip that was already held.
                leftGripLast = input.LeftGrip >= gripThreshold;
                rightGripLast = input.RightGrip >= gripThreshold;
                hooked = true;
                if (debugInteraction) Debug.Log("[Campus Tutorial] Bound GameManager.VRInput.",this);
            }
        }
    }
    void LeftGrip() { leftGripButton = true; if (stage == Stage.Idle) pendingLeft = true; }
    void RightGrip() { rightGripButton = true; if (stage == Stage.Idle) pendingRight = true; }
    bool CanAdvanceWithB() {
        return stage == Stage.Arrived || stage == Stage.FiveClubs ||
            (stage == Stage.RevealClubs && revealReady) || stage == Stage.ClubInstructions || stage == Stage.Complete;
    }
    void ExitPressed() {
        if (CanAdvanceWithB()) pendingExit = true;
    }
    void LeftRelease() { leftGripButton = false; }
    void RightRelease() { rightGripButton = false; }
    void UnbindInput() {
        if (hooked && input != null) {
            input.LeftGripPressed -= LeftGrip; input.RightGripPressed -= RightGrip;
            input.LeftGripReleased -= LeftRelease; input.RightGripReleased -= RightRelease;
            input.RightSecondaryPressed -= ExitPressed;
        }
        hooked = false; input = null;
        pendingExit = pendingLeft = pendingRight = leftGripButton = rightGripButton = false;
        leftGripLast = rightGripLast = false;
    }
    void OnDisable() {
        ClearWelcomeInteraction();
        ClearControllerHint();
        StopVoice();
        UnbindInput();
        HideTarget(); ClearClubReveal(); ReleaseBriefing();
        if (hud) hud.SetActive(false);
        stage = Stage.Idle;
        leftHovered = rightHovered = false;
    }
    void OnDestroy() {
        ClearWelcomeInteraction();
        ClearControllerHint();
        StopVoice();
        UnbindInput();
        ReleaseStartHoverSurface();
        if (ringMaterial) Destroy(ringMaterial);
        if (roundedSprite) Destroy(roundedSprite);
        if (roundedTexture) Destroy(roundedTexture);
        if (hudBorderSprite) Destroy(hudBorderSprite);
        if (hudBorderTexture) Destroy(hudBorderTexture);
    }
    Vector3 StartHintCenter() {
        if (startHintAnchor) return startHintAnchor.position;
        if (startButton) return startButton.transform.position;
        return welcomeBoard ? welcomeBoard.transform.position : transform.position;
    }
    void OnDrawGizmosSelected() {
        if (!showStartControllerHints) return;
        Gizmos.color = Gold;
        Gizmos.DrawWireSphere(StartHintCenter(), Mathf.Max(.1f,startHintRadius));
    }
    void SyncStartControllerHints(bool hoverL, bool hoverR) {
        bool eligible = showStartControllerHints && firstStartHintVisit && !startHintConsumed
            && stage == Stage.Idle && head && welcomeBoard && welcomeBoard.activeInHierarchy
            && startButton && startButton.isActiveAndEnabled && startButton.IsInteractable()
            && Vector3.Distance(head.position, StartHintCenter()) <= Mathf.Max(.1f,startHintRadius)
            && (!campusMenu || !campusMenu.IsOpen);
        if (!eligible) { ClearStartControllerHints(); return; }
        // Default to the configured teaching hand. If either hand actually aims
        // at the button, move the Grip instruction to that same hand.
        Hand hand = startHintHand;
        if (hoverL && hoverR) hand = startHintHand;
        else if (hoverL) hand = Hand.Left;
        else if (hoverR) hand = Hand.Right;
        ControllerButton next = (hoverL || hoverR) ? ControllerButton.Grip : ControllerButton.Trigger;
        var owner = ControllerHints.For(hand);
        if (!owner || !owner.isActiveAndEnabled) { ClearStartControllerHints(); return; }
        if (startHintShowing && (startHintOwner != owner || startHintButton != next))
            ClearStartControllerHints();
        if (startHintShowing && owner.IsShowing(next)) return;
        // Use the existing public Hide API and let its fade-out finish before
        // showing the next instruction. Never modify the shared hint system.
        if (Time.unscaledTime < startHintNextShowTime) return;
        if (next == ControllerButton.Trigger)
            owner.Show(next, "Hold Trigger to aim at Start Tutorial.", "Aim", null, false);
        else
            owner.Show(next, "Press Grip while aiming to start.", "Select", null, false);
        startHintOwner = owner;
        startHintButton = next;
        startHintShowing = owner.IsShowing(next);
    }
    void ClearStartControllerHints() {
        if (startHintOwner && startHintShowing) {
            startHintOwner.Hide(startHintButton);
            startHintNextShowTime = Time.unscaledTime + Mathf.Max(.5f, startHintSwitchDelay);
        }
        startHintOwner = null;
        startHintShowing = false;
    }
    void ClearWelcomeInteraction() {
        ClearStartControllerHints();
        startPreviewUntil = 0f;
        SetStartHover(false);
    }
    // Exact front-face geometry extracted from the 34 triangles of the original
    // CampusWelcomeSections.obj StartButton group. Coordinates are in board space.
    // This works even if Unity merges the imported mesh and shares its Gold material.
    static readonly Vector2[] StartFaceVertices = {
        new Vector2(-0.366820f, 1.012820f), new Vector2(-0.372416f, 1.006001f), new Vector2(-0.379135f, 0.989779f),
        new Vector2(-0.360001f, 1.018416f), new Vector2(-0.380000f, 0.981000f), new Vector2(-0.352221f, 1.022575f),
        new Vector2(-0.343779f, 1.025135f), new Vector2(-0.335000f, 1.026000f), new Vector2(-0.335000f, 0.876000f),
        new Vector2(0.335000f, 0.876000f), new Vector2(0.335000f, 1.026000f), new Vector2(0.380000f, 0.921000f),
        new Vector2(0.380000f, 0.981000f), new Vector2(0.343779f, 1.025135f), new Vector2(0.352221f, 1.022575f),
        new Vector2(0.379135f, 0.989779f), new Vector2(0.366820f, 1.012820f), new Vector2(0.360001f, 1.018416f),
        new Vector2(0.372416f, 1.006001f), new Vector2(0.376575f, 0.998221f), new Vector2(0.366820f, 0.889180f),
        new Vector2(0.372416f, 0.895999f), new Vector2(0.379135f, 0.912221f), new Vector2(0.352221f, 0.879425f),
        new Vector2(0.360001f, 0.883584f), new Vector2(0.343779f, 0.876865f), new Vector2(0.376575f, 0.903779f),
        new Vector2(-0.380000f, 0.921000f), new Vector2(-0.343779f, 0.876865f), new Vector2(-0.352221f, 0.879425f),
        new Vector2(-0.360001f, 0.883584f), new Vector2(-0.379135f, 0.912221f), new Vector2(-0.366820f, 0.889180f),
        new Vector2(-0.372416f, 0.895999f), new Vector2(-0.376575f, 0.903779f), new Vector2(-0.376575f, 0.998221f),
    };
    static readonly int[] StartFaceTriangles = {
        0, 1, 2, 0, 2, 3, 3, 2, 4, 3, 4, 5,
        5, 4, 6, 6, 4, 7, 7, 4, 8, 7, 8, 9,
        7, 9, 10, 10, 9, 11, 10, 11, 12, 10, 12, 13,
        13, 12, 14, 14, 12, 15, 14, 15, 16, 14, 16, 17,
        16, 15, 18, 18, 15, 19, 20, 21, 22, 20, 22, 23,
        20, 23, 24, 23, 22, 11, 23, 11, 25, 25, 11, 9,
        22, 21, 26, 8, 4, 27, 8, 27, 28, 28, 27, 29,
        29, 27, 30, 30, 27, 31, 30, 31, 32, 32, 31, 33,
        33, 31, 34, 2, 1, 35,
    };
    float StartFrontSide() {
        // The stock WelcomeBoard canvas sits at z = +0.108, facing the player.
        // Support a mirrored board as well, using the live UI position.
        if (welcomeBoard && startButton) {
            float z = welcomeBoard.transform.InverseTransformPoint(startButton.transform.position).z;
            if (Mathf.Abs(z) > .001f) return z >= 0f ? 1f : -1f;
        }
        return 1f;
    }
    bool EnsureStartHoverSurface() {
        if (startHoverSurface && startHoverMaterial && startHoverMesh) return true;
        if (!welcomeBoard) return false;
        var shader = Resources.Load<Shader>("CampusStartButtonHover");
        if (!shader || !shader.isSupported) {
            if (!warnedMissingStartShader) {
                warnedMissingStartShader = true;
                Debug.LogError("[Campus Tutorial] Missing/unsupported CampusStartButtonHover shader. Install Lucas/Tutorial/Resources.", this);
            }
            return false;
        }
        ReleaseStartHoverSurface();
        startHoverSurface = new GameObject("StartButton Hover Surface (Runtime)", typeof(MeshFilter), typeof(MeshRenderer));
        startHoverSurface.SetActive(false);
        startHoverSurface.layer = welcomeBoard.layer;
        startHoverSurface.transform.SetParent(welcomeBoard.transform, false);
        float side = StartFrontSide();
        var positions = new Vector3[StartFaceVertices.Length];
        for (int i = 0; i < positions.Length; i++)
            positions[i] = new Vector3(StartFaceVertices[i].x, StartFaceVertices[i].y, 0f);
        startHoverMesh = new Mesh { name = "Campus Start Button Front Face" };
        startHoverMesh.vertices = positions;
        startHoverMesh.triangles = StartFaceTriangles;
        startHoverMesh.RecalculateBounds();
        startHoverSurface.GetComponent<MeshFilter>().sharedMesh = startHoverMesh;
        startHoverMaterial = new Material(shader) { name = "Campus Start Button Hover (Runtime)" };
        var r = startHoverSurface.GetComponent<MeshRenderer>();
        r.sharedMaterial = startHoverMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        startHoverSurface.transform.localPosition = new Vector3(0f,0f,side * Mathf.Clamp(startHoverSurfaceDepth,.0952f,.0975f));
        if (debugInteraction) Debug.Log("[Campus Tutorial] Created independent StartButton hover surface (34 triangles) under " + welcomeBoard.name, startHoverSurface);
        return true;
    }
    void ReleaseStartHoverSurface() {
        if (startHoverSurface) { startHoverSurface.SetActive(false); Destroy(startHoverSurface); }
        if (startHoverMesh) Destroy(startHoverMesh);
        if (startHoverMaterial) Destroy(startHoverMaterial);
        startHoverSurface = null; startHoverMesh = null; startHoverMaterial = null;
    }
    [ContextMenu("Debug/Preview Start Button Highlight (Play Mode)")]
    void PreviewStartButtonHighlight() {
        if (!Application.isPlaying) { Debug.Log("[Campus Tutorial] Enter Play Mode first.",this); return; }
        Resolve();
        StartCoroutine(PreviewStartButtonRoutine());
    }
    float startPreviewUntil;
    System.Collections.IEnumerator PreviewStartButtonRoutine() {
        startPreviewUntil = Time.unscaledTime + 3f;
        SetStartHover(true);
        yield return new WaitForSecondsRealtime(3f);
        startPreviewUntil = 0f;
        if (!leftHovered && !rightHovered) SetStartHover(false);
    }
    void LogStartAim(Hand hand, float trigger, bool hit, string reason, ref bool logged, ref bool lastHit) {
        if (trigger < triggerThreshold) { logged = false; return; }
        if (debugInteraction && (!logged || lastHit != hit))
            Debug.Log("[Campus Tutorial] Start aim " + hand + ": " + reason,this);
        logged = true; lastHit = hit;
    }
    void SetStartHover(bool hovered) {
        if (!hovered) {
            if (startHoverSurface) startHoverSurface.SetActive(false);
            return;
        }
        if (!EnsureStartHoverSurface()) return;
        float depth = StartFrontSide() * Mathf.Clamp(startHoverSurfaceDepth,.0952f,.0975f);
        startHoverSurface.transform.localPosition = new Vector3(0f,0f,depth);
        Color brighter = startHoverColor;
        float boost = Mathf.Max(1f,startHoverBrightness) / 1.25f;
        brighter.r *= boost; brighter.g *= boost; brighter.b *= boost; brighter.a = 1f;
        startHoverMaterial.SetColor(StartHighlightColor,brighter);
        if (!startHoverSurface.activeSelf) {
            startHoverSurface.SetActive(true);
            if (debugInteraction) Debug.Log("[Campus Tutorial] Start hover ON: independent front-face mesh at z=" + depth, startHoverSurface);
        }
    }
    bool AimsAtButton(HandInteractor hand, float trigger, out string reason) {
        reason = "";
        if (!startButton || !startButton.isActiveAndEnabled || !startButton.IsInteractable()) { reason = "Button unavailable"; return false; }
        if (!hand || !hand.isActiveAndEnabled) { reason = "No active HandInteractor"; return false; }
        if (trigger < triggerThreshold) { reason = "Trigger below threshold: " + trigger.ToString("F2"); return false; }
        if (hand.IsHoldingSomething) { reason = "Hand is holding an object"; return false; }
        var origin = hand.RayOrigin;
        if (!origin) {
            foreach (var child in hand.GetComponentsInChildren<Transform>(true))
                if (child.name == "UniversalController") { origin = child; break; }
        }
        if (!origin) { reason = "Ray origin not assigned"; return false; }
        // Same direction as Abraham's HandInteractor.UpdateRay().
        var ray = new Ray(origin.position, -origin.forward);
        float length = ReadField<float>(hand,"rayLength",10f);
        LayerMask layers = ReadField<LayerMask>(hand,"rayLayers",(LayerMask)~0);
        var rect = startButton ? startButton.GetComponent<RectTransform>() : null;
        if (!rect || !rect.gameObject.activeInHierarchy) { reason = "StartTutorialButton missing or inactive"; return false; }
        // Prefer the live transparent click rectangle. If it is offset from the
        // imported mesh, also accept the known board-local button face.
        var plane = new Plane(rect.forward,rect.position);
        float distance;
        bool rectangleHit = plane.Raycast(ray,out distance) && distance <= length;
        if (rectangleHit) {
            var local = rect.InverseTransformPoint(ray.GetPoint(distance));
            rectangleHit = rect.rect.Contains(new Vector2(local.x,local.y));
        }
        if (!rectangleHit) {
            // Test the original physical button surface in board-local coordinates,
            // not the whole imported renderer bounds (which can contain the board).
            if (!welcomeBoard) { reason = "WelcomeBoard missing"; return false; }
            var board = welcomeBoard.transform;
            float side = StartFrontSide();
            var surfacePlane = new Plane(board.TransformDirection(Vector3.forward * side),
                board.TransformPoint(new Vector3(0f,.951f,side*.095f)));
            if (!surfacePlane.Raycast(ray,out distance) || distance > length) {
                reason = "Ray misses Start Button surface"; return false;
            }
            Vector3 local = board.InverseTransformPoint(ray.GetPoint(distance));
            // Rounded rectangle: exact source extents and 45 mm corner radius.
            float dx = Mathf.Max(0f,Mathf.Abs(local.x)-.335f);
            float dy = Mathf.Max(0f,Mathf.Abs(local.y-.951f)-.030f);
            if (dx*dx+dy*dy > .045f*.045f) {
                reason = "Ray misses Start Button face"; return false;
            }
        }
        // The model can overlap the transparent button overlay; ignore only this board and hand.
        float rayDistance=Mathf.Max(0,distance-.005f);
        int hitCount=Physics.RaycastNonAlloc(ray,hoverHits,rayDistance,layers,QueryTriggerInteraction.Ignore);
        // Rare dense scenes: fall back to the full set rather than missing an occluder.
        var hits=hoverHits;
        if(hitCount==hoverHits.Length) {hits=Physics.RaycastAll(ray,rayDistance,layers,QueryTriggerInteraction.Ignore);hitCount=hits.Length;}
        for(int i=0;i<hitCount;i++) {
            var hit=hits[i];
            if (hit.collider == startHitbox) continue;
            if (welcomeBoard && hit.collider.transform.IsChildOf(welcomeBoard.transform)) continue;
            if (hit.collider.transform.IsChildOf(hand.transform)) continue;
            reason = "Ray blocked by " + hit.collider.name; return false;
        }
        reason = rectangleHit ? "Button hit (UI rectangle)" : "Button hit (board-local face)"; return true;
    }
    bool TryStart(HandInteractor hand,float trigger,string side) {
        bool hit = AimsAtButton(hand,trigger,out string reason);
        if (debugInteraction) Debug.Log("[Campus Tutorial] " + side + " Grip: " + reason,this);
        if (hit) {
            BeginTutorial();
            if (stage != Stage.Idle && hand) hand.SendHaptic(selectHapticAmplitude,selectHapticDuration);
        }
        return stage != Stage.Idle;
    }
    void LateUpdate() {
        if (!hooked || !locomotion || !head || !leftHand || !rightHand || !startButton) Resolve();
        if (stage == Stage.Idle) {
            ClearControllerHint();
            if (input == null || (!leftHand && !rightHand) || !startButton || !locomotion || !head) {
                if (!warnedMissing && debugInteraction) {
                    warnedMissing = true;
                    Debug.LogWarning("[Campus Tutorial] Waiting for input/scene references. VRInput="+(input!=null)+", LeftHand="+(leftHand!=null)+", RightHand="+(rightHand!=null)+", Button="+(startButton!=null)+", Locomotion="+(locomotion!=null)+", Head="+(head!=null),this);
                }
                pendingLeft = pendingRight = false;
                leftHovered = rightHovered = false;
                ClearStartControllerHints();
                SetStartHover(Time.unscaledTime < startPreviewUntil);
                return;
            }
            if (campusMenu && campusMenu.IsOpen) {
                ClearWelcomeInteraction();
                leftHovered = rightHovered = false;
                pendingLeft = pendingRight = false;
                leftGripLast = leftGripButton || input.LeftGrip >= gripThreshold;
                rightGripLast = rightGripButton || input.RightGrip >= gripThreshold;
                return;
            }
            bool hoverL = AimsAtButton(leftHand,input.LeftTrigger,out string leftReason);
            bool hoverR = AimsAtButton(rightHand,input.RightTrigger,out string rightReason);
            LogStartAim(Hand.Left,input.LeftTrigger,hoverL,leftReason,ref leftAimLogged,ref leftAimResult);
            LogStartAim(Hand.Right,input.RightTrigger,hoverR,rightReason,ref rightAimLogged,ref rightAimResult);
            if (hoverL && !leftHovered && leftHand) leftHand.SendHaptic(hoverHapticAmplitude,hoverHapticDuration);
            if (hoverR && !rightHovered && rightHand) rightHand.SendHaptic(hoverHapticAmplitude,hoverHapticDuration);
            leftHovered=hoverL; rightHovered=hoverR;
            SetStartHover(hoverL || hoverR || Time.unscaledTime < startPreviewUntil);
            SyncStartControllerHints(hoverL, hoverR);
            bool left = leftGripButton || input.LeftGrip >= gripThreshold;
            bool right = rightGripButton || input.RightGrip >= gripThreshold;
            bool leftEdge = !leftGripLast && (left || pendingLeft);
            bool rightEdge = !rightGripLast && (right || pendingRight);
            leftGripLast = left; rightGripLast = right;
            pendingLeft = pendingRight = false;
            if (leftEdge && TryStart(leftHand,input.LeftTrigger,"Left")) return;
            if (rightEdge) TryStart(rightHand,input.RightTrigger,"Right");
            return;
        }
        if (pendingExit) { pendingExit = false; AdvanceBriefing(); if (stage == Stage.Idle) return; }
        UpdateBriefing();
        SyncControllerHint();
        if (!locomotion || !head) return;
        if (stage == Stage.Teleport) {
            Vector3 rigDelta = locomotion.transform.position-lastRigPosition; rigDelta.y = 0;
            // A teleport changes the rig position, unlike physical room-scale walking.
            if (rigDelta.magnitude > .20f) rigMoved = true;
            lastRigPosition = locomotion.transform.position;
            Vector3 offset = head.position-target; offset.y = 0;
            if (rigMoved && offset.magnitude <= targetRadius && Mathf.Abs(locomotion.transform.position.y-target.y)<.65f) Complete();
            else { AnimateRing(); UpdateGuide(); }
        }
        if (hud && hud.activeSelf) {
            if (stage == Stage.MenuLesson && campusMenu && campusMenu.IsOpen && campusMenu.EditablePanel) {
                // Place the hint above the real menu rather than covering its buttons.
                var menuRect = campusMenu.EditablePanel.GetComponent<RectTransform>();
                if (menuRect) {
                    menuRect.GetWorldCorners(menuCorners);
                    Vector3 top = (menuCorners[1]+menuCorners[2])*.5f;
                    Vector3 menuHintPosition = top + menuRect.up*.245f;
                    hud.transform.SetPositionAndRotation(menuHintPosition,
                        FaceViewer(menuHintPosition, head.position, menuRect.forward, hudMaxTiltDegrees));
                    return;
                }
            }
            Vector3 forward = head.forward; forward.y = 0;
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 desired = DesiredHUDPosition(forward);
            float blend = 1f-Mathf.Exp(-Mathf.Max(.1f,hudFollowSpeed)*Time.unscaledDeltaTime);
            hud.transform.position = Vector3.Lerp(hud.transform.position,desired,blend);
            hud.transform.rotation = Quaternion.Slerp(hud.transform.rotation,
                FaceViewer(hud.transform.position, head.position, forward, hudMaxTiltDegrees),blend);
        }
    }
    public void BeginTutorial() {
        if (stage != Stage.Idle) return;
        Resolve();
        if (!campusMenu || !campusMenu.isActiveAndEnabled) campusMenu = FindFirstObjectByType<CampusMenu>();
        if (!locomotion || !head) { Debug.LogWarning("Campus Tutorial: PlayerLocomotion/head missing.",this); return; }
        if (!hud) CreateHUD();
        startHintConsumed = true;
        ClearWelcomeInteraction();
        pendingExit = pendingLeft = pendingRight = false;
        rigMoved = false;
        HideTarget();
        // Turning was already taught in the Initial Room. Start at teleport review.
        StartTeleportStage();
        SyncControllerHint();
        if (debugInteraction) Debug.Log("[Campus Tutorial] Started: " + stage,this);
        leftHovered = rightHovered = false;
        if (feedbackAudio && feedbackAudio.clip) feedbackAudio.Play();
    }
    void StartTeleportStage() {
        LayerMask layers = ReadField<LayerMask>(locomotion,"teleportLayers",(LayerMask)~0);
        float slope = ReadField<float>(locomotion,"maxSlopeAngle",30f);
        // Only the scene anchor determines the target. Never use the player's view direction.
        if (!targetAnchor || !GroundAt(targetAnchor.position,layers,slope,out target)) {
            stage = Stage.Complete; pendingExit = false;
            SetHint("Continue Exploring", "Practice location unavailable.", "Press B to exit.");
            StopVoice();
            Debug.LogWarning("[Campus Tutorial] Assign Target Anchor on valid teleportable ground. No automatic target will be generated.",this);
            return;
        }
        stage = Stage.Teleport; rigMoved = false; lastRigPosition = locomotion.transform.position;
        CreateRing(); UpdateGuide();
        SetHint("Movement Review", "Push the right thumbstick forward,\naim at the yellow circle and release.");
        PlayVoice("teleport");
    }
    bool GroundAt(Vector3 p, LayerMask layers, float slope, out Vector3 point) {
        point=default;
        if (!Physics.Raycast(p+Vector3.up*.25f,Vector3.down,out RaycastHit hit,1.5f,layers,QueryTriggerInteraction.Ignore)) return false;
        if (Vector3.Angle(hit.normal,Vector3.up)>slope || hit.collider.transform.IsChildOf(transform)) return false;
        point=hit.point; return true;
    }
    void HideTarget() {
        if (ring) ring.SetActive(false);
        if (guide) guide.SetActive(false);
    }
    void Complete() {
        HideTarget();
        // Keep the player at the actual arrival position, without forcing a second teleport.
        lockedPlayer = locomotion;
        if (lockedPlayer) {
            if (allowSnapTurnDuringBriefing && head) {
                Vector3 feet = new Vector3(head.position.x,lockedPlayer.transform.position.y,head.position.z);
                lockedPlayer.LockPlayerAt(feet,true,false);
            } else lockedPlayer.DisableMovement();
            movementLocked = true;
        }
        if (!campusMenu || !campusMenu.isActiveAndEnabled) campusMenu=FindFirstObjectByType<CampusMenu>();
        if (campusMenu) { campusMenu.SetTutorialGuide(true,false); menuGuideOwned=true; }
        stage = Stage.Arrived; pendingExit = false;
        SetHint("Great job!", "You are ready to learn about\nyour campus adventure.", "Press B to continue.");
        PlayVoice("arrive");
        Feedback();
    }
    void AdvanceBriefing() {
        switch(stage) {
            case Stage.Arrived:
                stage=Stage.FiveClubs;
                SetHint("Five Clubs", "There are five clubs on campus.\nVisit each one at least once.", "Press B to continue.");
                PlayVoice("5clubs");
                Feedback(); break;
            case Stage.FiveClubs:
                stage=Stage.RevealClubs; revealReady=false; lastRevealedCount=-1;
                if (!clubReveal) clubReveal=gameObject.AddComponent<CampusTutorialClubReveal>();
                clubReveal.LabelMaxTiltDegrees = clubLabelMaxTiltDegrees;
                clubReveal.Begin(campusMenu,head,MakeRoundedSpriteIfNeeded(),clubRevealInterval,clubBeaconHeight,clubBeaconWidth,clubBeaconHaloWidth,clubBillboardScale,iceCreamBeaconHeight,clubFocusAngle,clubFocusDwell);
                SetClubProgress(0,clubReveal.Count);
                PlayVoice("find_club");
                Feedback(); break;
            case Stage.RevealClubs:
                if (!revealReady) break;
                // Reverse the reveal rather than destroying the markers immediately.
                stage=Stage.RetractClubs; revealReady=false;
                if (clubReveal) clubReveal.BeginRetract(clubRetractDuration);
                SetHint("How to Play", "Enter a club area to see instructions.\nFollow the prompts to play.");
                PlayVoice("how_to_play");
                Feedback(); break;
            case Stage.ClubInstructions:
                if (!campusMenu || !campusMenu.isActiveAndEnabled || !campusMenu.EditablePanel) {
                    Debug.LogWarning("[Campus Tutorial] Campus Menu or editable panel is missing. Add the CampusMenu prefab to this scene.",this);
                    FinishBriefing(true); break;
                }
                stage=Stage.OpenMenu;
                campusMenu.SetTutorialGuide(true,true); menuGuideOwned=true;
                SetHint("Open the Menu", "To navigate the campus, press the\nMenu button on your left controller.");
                PlayVoice("Open_the_Menu");
                Feedback(); break;
            case Stage.Complete: ExitTutorial(); break;
        }
    }
    Sprite MakeRoundedSpriteIfNeeded() { return roundedSprite ? roundedSprite : MakeRoundedSprite(); }
    void UpdateBriefing() {
        if (movementLocked && !lockedPlayer) { StopVoice(); ReleaseBriefing(); stage=Stage.Idle; if(hud) hud.SetActive(false); ClearClubReveal(); return; }
        if (stage == Stage.RevealClubs && !revealReady && clubReveal) {
            int discovered=clubReveal.RevealedCount;
            if (clubReveal.RevealFinished) {
                revealReady=true;
                SetClubProgress(discovered,clubReveal.Count);
                // The existing B controller hint supplies the continue instruction;
                // do not expand the progress HUD or cover the final beacon.
                // This is only a HUD update within the same lesson. Let find_club
                // finish naturally; B advances to how_to_play and replaces it.
            } else if (discovered!=lastRevealedCount) {
                lastRevealedCount=discovered;
                SetClubProgress(discovered,clubReveal.Count);
            }
        }
        // Ignore B during the short retract transition; movement remains locked.
        if (stage == Stage.RetractClubs && (!clubReveal || clubReveal.RetractFinished)) {
            ClearClubReveal(); stage=Stage.ClubInstructions; pendingExit=false;
            SetHint("How to Play", "Enter a club area to see instructions.\nFollow the prompts to play.", "Press B to continue.");
        }
        if (stage == Stage.OpenMenu || stage == Stage.MenuLesson) {
            if (!campusMenu || !campusMenu.isActiveAndEnabled || !campusMenu.EditablePanel) { FinishBriefing(true); return; }
            if (stage == Stage.OpenMenu && campusMenu.IsOpen) {
                stage=Stage.MenuLesson;
                if (!menuAnnotations) menuAnnotations=gameObject.AddComponent<CampusTutorialMenuAnnotations>();
                if (menuAnnotations.Begin(campusMenu.EditablePanel,MakeRoundedSpriteIfNeeded(),campusMenu.font)) {
                    // The three labels and exit instruction now belong to the real menu.
                    if (hud) hud.SetActive(false);
                } else {
                    SetHint("Campus Menu", "Explore the menu options.", "Press Menu again to close.");
                }
                PlayVoice("Menu_Progress", "Menu_Navigation", "Menu_Return_to_Initial_Room", "Close_the_Menu");
                Feedback();
            } else if (stage == Stage.MenuLesson && !campusMenu.IsOpen) FinishBriefing(false);
            if (stage == Stage.MenuLesson && campusMenu.IsOpen && menuAnnotations)
                menuAnnotations.SetSpeakingClip(narration ? narration.CurrentClipName : null);
        }
    }
    void FinishBriefing(bool menuMissing) {
        if (menuAnnotations) menuAnnotations.Clear();
        stage=Stage.Complete; pendingExit=false;
        if (campusMenu && menuGuideOwned) campusMenu.SetTutorialGuide(true,false);
        SetHint("Tutorial Complete!", menuMissing ? "Menu practice is unavailable.\nExplore the campus in any order." : finalHint, "Press B to start exploring.");
        PlayVoice("Tutorial_Complete");
        Feedback();
    }
    void ClearClubReveal() { if (clubReveal) clubReveal.Clear(); revealReady=false; }
    void ReleaseBriefing() {
        if (menuAnnotations) menuAnnotations.Clear();
        if (menuGuideOwned && campusMenu) campusMenu.SetTutorialGuide(false,false);
        menuGuideOwned=false;
        if (movementLocked && lockedPlayer) lockedPlayer.EnableMovement();
        movementLocked=false; lockedPlayer=null;
    }
    public void ExitTutorial() {
        if (stage != Stage.Complete) return;
        ClearControllerHint();
        StopVoice();
        if (hud) hud.SetActive(false);
        bool finished = movementLocked;
        HideTarget(); ClearClubReveal(); ReleaseBriefing();
        pendingExit = pendingLeft = pendingRight = false;
        leftGripLast = leftGripButton || (input != null && input.LeftGrip >= gripThreshold);
        rightGripLast = rightGripButton || (input != null && input.RightGrip >= gripThreshold);
        leftHovered=rightHovered=false;
        rigMoved = false;
        stage = Stage.Idle;
        if (finished) onTutorialCompleted?.Invoke();
        if (debugInteraction) Debug.Log("[Campus Tutorial] Exited. Ready to start again.", this);
    }
    // Reuse the exact controller overlay already installed on both hands in
    // CoutyardMain and Initial Room. No new controller models or input actions.
    void SyncControllerHint() {
        Hand hand;
        ControllerButton button;
        string title, instruction;
        switch (stage) {
            case Stage.Teleport:
                hand = Hand.Right; button = ControllerButton.Thumbstick;
                title = "Teleport"; instruction = "Push forward, aim at the circle and release."; break;
            case Stage.OpenMenu:
                hand = Hand.Left; button = ControllerButton.Menu;
                title = "Open Menu"; instruction = "Press the Menu button."; break;
            case Stage.MenuLesson:
                hand = Hand.Left; button = ControllerButton.Menu;
                title = "Close Menu"; instruction = "Press Menu again to close."; break;
            default:
                // Keep B blue only when the same gate that accepts B is open.
                // In particular, do not hint B while clubs are still revealing
                // or retracting, and switch to Menu when that lesson begins.
                if (!CanAdvanceWithB()) { ClearControllerHint(); return; }
                hand = Hand.Right; button = ControllerButton.B;
                if (stage == Stage.Complete) {
                    title = "Continue"; instruction = "Press B to continue exploring.";
                } else {
                    title = "Continue"; instruction = "Press B to continue.";
                }
                break;
        }
        var owner = ControllerHints.For(hand);
        if (activeControllerHint && activeControllerHint == owner && activeHintStage == stage) return;
        ClearControllerHint();
        if (!owner || !owner.isActiveAndEnabled) return;
        // Keep the hint visible until the actual tutorial stage succeeds,
        // rather than hiding on an arbitrary stick movement or button press.
        owner.Show(button, instruction, title, null, false);
        activeControllerHint = owner;
        activeHintButton = button;
        activeHintStage = stage;
    }
    void ClearControllerHint() {
        if (activeControllerHint) activeControllerHint.Hide(activeHintButton);
        activeControllerHint = null;
        activeHintStage = Stage.Idle;
    }
    void Feedback() { if (feedbackAudio && feedbackAudio.clip) feedbackAudio.Play(); if (rightHand) rightHand.SendHaptic(.25f,.08f); }
    // World-space Canvas fronts face along local -Z, so +Z points away
    // from the viewer. Preserve upright text and limit vertical inclination.
    internal static Quaternion FaceViewer(Vector3 position, Vector3 viewer, Vector3 fallbackForward, float maxTilt) {
        Vector3 away = position-viewer;
        Vector3 flat = Vector3.ProjectOnPlane(away,Vector3.up);
        float horizontal = flat.magnitude;
        if (horizontal < .001f) flat = Vector3.ProjectOnPlane(fallbackForward,Vector3.up);
        if (flat.sqrMagnitude < .000001f) flat = Vector3.forward;
        float limit = Mathf.Clamp(maxTilt,0f,45f);
        float angle = Mathf.Clamp(Mathf.Atan2(away.y,Mathf.Max(horizontal,.001f))*Mathf.Rad2Deg,-limit,limit)*Mathf.Deg2Rad;
        return Quaternion.LookRotation(flat.normalized*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle),Vector3.up);
    }
    Vector3 DesiredHUDPosition(Vector3 forward) {
        float height = hudHeight + (compactClubProgress ? clubProgressHeightOffset : 0f);
        return head.position+forward*hudDistance+Vector3.up*height;
    }
    void SetClubProgress(int discovered,int total) {
        compactClubProgress = true;
        hud.GetComponent<RectTransform>().sizeDelta = new Vector2(520,92);
        hudTitle.gameObject.SetActive(false);
        hudBody.gameObject.SetActive(false);
        hudFooter.rectTransform.anchoredPosition = Vector2.zero;
        hudFooter.rectTransform.sizeDelta = new Vector2(480,62);
        hudFooter.color = Gold;
        hudFooter.text = discovered+" / "+total+" clubs revealed";
        hudFooter.gameObject.SetActive(true);
        ShowHUD();
    }
    void SetHint(string title,string body,string footer = "") {
        // Restore the original full-size layout for every other tutorial stage.
        compactClubProgress = false;
        hud.GetComponent<RectTransform>().sizeDelta = new Vector2(1000,390);
        hudTitle.gameObject.SetActive(true);
        hudBody.gameObject.SetActive(true);
        hudFooter.rectTransform.anchoredPosition = new Vector2(0,-133);
        hudFooter.rectTransform.sizeDelta = new Vector2(900,62);
        hudFooter.color = Color.white;
        hudTitle.text=title; hudBody.text=HighlightButtons(body); hudFooter.text=HighlightButtons(footer);
        bool hasFooter = !string.IsNullOrEmpty(footer);
        hudFooter.gameObject.SetActive(hasFooter);
        var bodyRect = hudBody.rectTransform;
        bodyRect.anchoredPosition = new Vector2(0,hasFooter ? -12 : -43);
        bodyRect.sizeDelta = new Vector2(900,hasFooter ? 165 : 217);
        hudBody.lineSpacing = stage == Stage.MenuLesson ? 4 : 12;
        hudBody.paragraphSpacing = stage == Stage.MenuLesson ? 2 : 8;
        ShowHUD();
    }
    void ShowHUD() {
        if (!hud.activeSelf && head) {
            Vector3 forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
            if (forward.sqrMagnitude<.001f) forward=Vector3.forward;
            Vector3 position=DesiredHUDPosition(forward);
            hud.transform.SetPositionAndRotation(position,FaceViewer(position,head.position,forward,hudMaxTiltDegrees));
        }
        hud.SetActive(true);
    }
    Sprite MakeRoundedSprite() {
        const int n=128; const float radius=28f;
        roundedTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);
        roundedTexture.wrapMode=TextureWrapMode.Clamp;
        roundedTexture.filterMode=FilterMode.Bilinear;
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
            float dx=Mathf.Max(Mathf.Abs(x+.5f-n*.5f)-(n*.5f-radius),0);
            float dy=Mathf.Max(Mathf.Abs(y+.5f-n*.5f)-(n*.5f-radius),0);
            float a=Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy));
            pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(a*255));
        }
        roundedTexture.SetPixels32(pixels); roundedTexture.Apply();
        roundedSprite=Sprite.Create(roundedTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect,new Vector4(30,30,30,30));
        return roundedSprite;
    }
    Sprite MakeHUDBorderSprite() {
        const int n=128; const float radius=28f;
        float width=Mathf.Clamp(hudBorderWidth,1f,12f);
        hudBorderTexture=new Texture2D(n,n,TextureFormat.RGBA32,false);
        hudBorderTexture.wrapMode=TextureWrapMode.Clamp;
        hudBorderTexture.filterMode=FilterMode.Bilinear;
        var pixels=new Color32[n*n];
        for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
            float dx=Mathf.Abs(x+.5f-n*.5f)-(n*.5f-radius);
            float dy=Mathf.Abs(y+.5f-n*.5f)-(n*.5f-radius);
            float d=Mathf.Sqrt(Mathf.Max(dx,0)*Mathf.Max(dx,0)+Mathf.Max(dy,0)*Mathf.Max(dy,0))
                +Mathf.Min(Mathf.Max(dx,dy),0)-radius;
            float a=Mathf.Clamp01(.5f-d)-Mathf.Clamp01(.5f-d-width);
            pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(Mathf.Clamp01(a)*255));
        }
        hudBorderTexture.SetPixels32(pixels); hudBorderTexture.Apply();
        hudBorderSprite=Sprite.Create(hudBorderTexture,new Rect(0,0,n,n),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect,new Vector4(30,30,30,30));
        return hudBorderSprite;
    }
    void CreateHUD() {
        if (hud) return;
        hud = new GameObject("TutorialHUD",typeof(RectTransform),typeof(Canvas));
        hud.transform.SetParent(transform,false);
        var canvas=hud.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace;
        var rect=hud.GetComponent<RectTransform>(); rect.sizeDelta=new Vector2(1000,390); rect.localScale=Vector3.one*.00095f;
        var panel=new GameObject("Background",typeof(RectTransform),typeof(Image)); panel.transform.SetParent(hud.transform,false);
        var pr=panel.GetComponent<RectTransform>(); pr.anchorMin=Vector2.zero; pr.anchorMax=Vector2.one; pr.offsetMin=pr.offsetMax=Vector2.zero;
        var image=panel.GetComponent<Image>(); image.sprite=MakeRoundedSprite(); image.type=Image.Type.Sliced; image.pixelsPerUnitMultiplier=1f; image.color=new Color(.035f,.10f,.17f,.94f); image.raycastTarget=false;
        var border=new GameObject("White rounded border",typeof(RectTransform),typeof(Image));
        border.transform.SetParent(hud.transform,false);
        var br=border.GetComponent<RectTransform>(); br.anchorMin=Vector2.zero; br.anchorMax=Vector2.one; br.offsetMin=br.offsetMax=Vector2.zero;
        var rim=border.GetComponent<Image>(); rim.sprite=MakeHUDBorderSprite(); rim.type=Image.Type.Sliced; rim.pixelsPerUnitMultiplier=1f; rim.color=Color.white; rim.raycastTarget=false;
        hudTitle=Text("Title",new Vector2(0,117),new Vector2(900,92),58,Gold);
        hudBody=Text("Content",new Vector2(0,-43),new Vector2(900,217),46,Color.white);
        hudFooter=Text("ExitHint",new Vector2(0,-133),new Vector2(900,62),40,Color.white);
        hudFooter.gameObject.SetActive(false);
        hud.SetActive(false);
    }
    TMP_Text Text(string name,Vector2 pos,Vector2 size,float font,Color color) {
        var go=new GameObject(name,typeof(RectTransform),typeof(TextMeshProUGUI)); go.transform.SetParent(hud.transform,false);
        var r=go.GetComponent<RectTransform>(); r.anchoredPosition=pos; r.sizeDelta=size;
        var t=go.GetComponent<TextMeshProUGUI>(); t.richText=true; t.fontSize=font; t.color=color; t.alignment=TextAlignmentOptions.Center; t.enableAutoSizing=true; t.fontSizeMin=font*.78f; t.fontSizeMax=font; t.lineSpacing=16; t.paragraphSpacing=12; t.raycastTarget=false; return t;
    }
    void CreateRing() {
        if (ring) {
            ring.transform.position = target + Vector3.up*.035f;
            ring.SetActive(true);
            AnimateRing();
            return;
        }
        ring=new GameObject("Yellow Teleport Target"); ring.transform.SetParent(transform,false); ring.transform.position=target+Vector3.up*.035f;
        Shader shader=Shader.Find("Sprites/Default"); if (!shader) shader=Shader.Find("Universal Render Pipeline/Unlit");
        if (shader) ringMaterial=new Material(shader);
        core=MakeLine("Core",.045f); halo=MakeLine("Halo",.18f); wave=MakeLine("Expanding Pulse",.055f); AnimateRing();
    }
    LineRenderer MakeLine(string name,float width) {
        var go=new GameObject(name); go.transform.SetParent(ring.transform,false); var line=go.AddComponent<LineRenderer>();
        line.useWorldSpace=false; line.loop=true; line.positionCount=96; line.widthMultiplier=width; line.alignment=LineAlignment.TransformZ;
        go.transform.localRotation=Quaternion.Euler(90,0,0);
        if (ringMaterial) line.sharedMaterial=ringMaterial;
        line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off; line.receiveShadows=false; return line;
    }
    void Draw(LineRenderer line,float radius,Color color) {
        line.startColor=line.endColor=color;
        // World radius remains constant even if the prefab root was scaled.
        for(int i=0;i<96;i++) { float a=i*Mathf.PI*2/96; Vector3 world=ring.transform.position+new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius); line.SetPosition(i,line.transform.InverseTransformPoint(world)); }
    }
    LineRenderer CreateDash(string label, float width) {
        var go = new GameObject(label);
        go.transform.SetParent(guide.transform,false);
        var line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true; line.loop = false; line.positionCount = 2;
        line.alignment = LineAlignment.TransformZ;
        go.transform.rotation = Quaternion.Euler(90,0,0);
        line.widthMultiplier = width; line.numCapVertices = 4;
        if (ringMaterial) line.sharedMaterial = ringMaterial;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }
    void UpdateGuide() {
        if (!head || !locomotion) return;
        if (!guide) {
            guide = new GameObject("Yellow Dashed Guide");
            guide.transform.SetParent(transform,false);
        }
        guide.SetActive(true);
        // Project the tracked headset onto the player's floor, not the rig's origin in X/Z.
        Vector3 start = new Vector3(head.position.x, locomotion.transform.position.y+.045f, head.position.z);
        Vector3 end = target + Vector3.up*.045f;
        Vector3 flat = end-start; flat.y = 0;
        float distance = flat.magnitude;
        float startOffset = .4f; // leave space around the player's feet
        float endOffset = Mathf.Max(.05f,targetRadius*.96f);
        float visible = Mathf.Max(0,distance-startOffset-endOffset);
        float dash = Mathf.Max(.05f,dashLength), gap = Mathf.Max(.05f,dashGap);
        // Limit pooled renderers on very long routes. Keep the guide dotted.
        float step = Mathf.Max(dash+gap,visible/MaxDashes);
        int count = distance > .01f ? Mathf.Min(MaxDashes,Mathf.CeilToInt(visible/step)) : 0;
        while (dashCores.Count < count) {
            dashHalos.Add(CreateDash("Dash Halo",dashWidth*3.5f));
            dashCores.Add(CreateDash("Dash Core",dashWidth));
        }
        float pulse = .5f+.5f*Mathf.Sin(Time.unscaledTime*4f);
        for (int i=0; i<dashCores.Count; i++) {
            bool active = i<count;
            var c = dashCores[i]; var h = dashHalos[i];
            c.enabled = h.enabled = active;
            if (!active) continue;
            float a = startOffset+i*step;
            float b = Mathf.Min(a+dash,distance-endOffset);
            Vector3 p = Vector3.Lerp(start,end,a/distance), q = Vector3.Lerp(start,end,b/distance);
            c.SetPosition(0,p); c.SetPosition(1,q);
            h.SetPosition(0,p-Vector3.up*.005f); h.SetPosition(1,q-Vector3.up*.005f);
            c.widthMultiplier = dashWidth; h.widthMultiplier = dashWidth*3.5f;
            c.startColor=c.endColor=new Color(1f,.9412f,.5412f,.9f+.1f*pulse);
            h.startColor=h.endColor=new Color(1f,.88f,.42f,.12f+.10f*pulse);
        }
    }
    void AnimateRing() {
        if (!ring) return;
        float t=Mathf.Repeat(Time.unscaledTime*.8f,1f); float p=.5f+.5f*Mathf.Sin(Time.unscaledTime*5f);
        Draw(core,targetRadius*(.94f+.06f*p),Gold);
        Draw(halo,targetRadius,new Color(1f,.88f,.42f,.14f+.12f*p));
        Draw(wave,targetRadius*Mathf.Lerp(.58f,1.32f,t),new Color(Gold.r,Gold.g,Gold.b,1f-t));
    }
}
