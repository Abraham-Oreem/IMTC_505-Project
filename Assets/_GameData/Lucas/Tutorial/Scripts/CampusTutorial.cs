using System.Reflection;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

[DefaultExecutionOrder(600)]
public class CampusTutorial : MonoBehaviour
{
    enum Stage { Idle, Right, Left, Teleport, Arrived, FiveClubs, RevealClubs, RetractClubs, ClubInstructions, OpenMenu, MenuLesson, Complete }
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
    [Header("Start button haptics")]
    [Range(0,1)] public float hoverHapticAmplitude = .16f;
    [Min(.01f)] public float hoverHapticDuration = .045f;
    [Range(0,1)] public float selectHapticAmplitude = .55f;
    [Min(.01f)] public float selectHapticDuration = .13f;
    [Header("Tutorial settings")]
    [Range(.1f,.9f)] public float gripThreshold = .55f;
    [Range(.1f,.9f)] public float triggerThreshold = .35f;
    public bool debugInteraction = true;
    public float turnDegrees = 15f;
    public float targetRadius = .75f;
    [Header("Ground guide (yellow dashes)")]
    [Min(.05f)] public float dashLength = .28f;
    [Min(.05f)] public float dashGap = .18f;
    [Min(.01f)] public float dashWidth = .045f;
    [Header("HUD placement")]
    [Min(.6f)] public float hudDistance = 1.2f;
    public float hudHeight = .34f;
    public float hudFollowSpeed = 8f;
    private Sprite roundedSprite;
    private Texture2D roundedTexture;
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
    static void ResetWelcomeHistory() { welcomedScenes.Clear(); }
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
    readonly List<LineRenderer> dashCores = new List<LineRenderer>();
    readonly List<LineRenderer> dashHalos = new List<LineRenderer>();
    const int MaxDashes = 160;
    LineRenderer core, halo, wave;
    Material ringMaterial;
    float lastYaw, turnTotal;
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
    internal static readonly Color Gold = new Color32(255,224,71,255);
    internal static string HighlightButtons(string value) {
        if (string.IsNullOrEmpty(value)) return value;
        return System.Text.RegularExpressions.Regex.Replace(value,
            @"\b(?:Menu button|(?<=Press )Menu|Menu(?=:)|B|Trigger|Grip)\b",
            match => "<color=#FFE047>" + match.Value + "</color>",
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
        Resolve(); if (!campusMenu) campusMenu=FindFirstObjectByType<CampusMenu>(); CreateHUD();
        if (enableNarration && playWelcomeOnSceneStart && stage == Stage.Idle && welcomeBoard && welcomeBoard.activeInHierarchy) {
            var scene = gameObject.scene;
            string sceneKey = string.IsNullOrEmpty(scene.path) ? scene.name : scene.path;
            if (welcomedScenes.Add(sceneKey)) StartCoroutine(PlayWelcomeAfterReveal());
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
    void ExitPressed() {
        if (stage == Stage.Arrived || stage == Stage.FiveClubs ||
            (stage == Stage.RevealClubs && revealReady) || stage == Stage.ClubInstructions || stage == Stage.Complete)
            pendingExit = true;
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
        StopVoice();
        UnbindInput();
        HideTarget(); ClearClubReveal(); ReleaseBriefing();
        if (hud) hud.SetActive(false);
        stage = Stage.Idle;
        leftHovered = rightHovered = false;
    }
    void OnDestroy() {
        StopVoice();
        UnbindInput();
        if (ringMaterial) Destroy(ringMaterial);
        if (roundedSprite) Destroy(roundedSprite);
        if (roundedTexture) Destroy(roundedTexture);
    }
    bool AimsAtButton(HandInteractor hand, float trigger, out string reason) {
        reason = "";
        if (!hand || !hand.isActiveAndEnabled) { reason = "No active HandInteractor"; return false; }
        if (trigger < triggerThreshold) { reason = "Trigger below threshold: " + trigger.ToString("F2"); return false; }
        if (hand.IsHoldingSomething) { reason = "Hand is holding an object"; return false; }
        var origin = ReadField<Transform>(hand,"rayOrigin");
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
        // Intersect the button's live rectangle in local coordinates, not a baked collider.
        var plane = new Plane(rect.forward,rect.position);
        float distance;
        if (!plane.Raycast(ray,out distance) || distance > length) { reason = "Ray does not reach button plane"; return false; }
        var local = rect.InverseTransformPoint(ray.GetPoint(distance));
        var bounds = rect.rect;
        if (!bounds.Contains(new Vector2(local.x,local.y))) {
            reason = "Ray misses button rectangle: local " + local.ToString("F1"); return false;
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
        reason = "Button hit"; return true;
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
            if (input == null || (!leftHand && !rightHand) || !startButton || !locomotion || !head) {
                if (!warnedMissing && debugInteraction) {
                    warnedMissing = true;
                    Debug.LogWarning("[Campus Tutorial] Waiting for input/scene references. VRInput="+(input!=null)+", LeftHand="+(leftHand!=null)+", RightHand="+(rightHand!=null)+", Button="+(startButton!=null)+", Locomotion="+(locomotion!=null)+", Head="+(head!=null),this);
                }
                pendingLeft = pendingRight = false;
                leftHovered = rightHovered = false;
                return;
            }
            if (campusMenu && campusMenu.IsOpen) {
                leftHovered = rightHovered = false;
                pendingLeft = pendingRight = false;
                leftGripLast = leftGripButton || input.LeftGrip >= gripThreshold;
                rightGripLast = rightGripButton || input.RightGrip >= gripThreshold;
                return;
            }
            bool hoverL = AimsAtButton(leftHand,input.LeftTrigger,out _);
            bool hoverR = AimsAtButton(rightHand,input.RightTrigger,out _);
            if (hoverL && !leftHovered && leftHand) leftHand.SendHaptic(hoverHapticAmplitude,hoverHapticDuration);
            if (hoverR && !rightHovered && rightHand) rightHand.SendHaptic(hoverHapticAmplitude,hoverHapticDuration);
            leftHovered=hoverL; rightHovered=hoverR;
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
        if (!locomotion || !head) return;
        if (stage == Stage.Right || stage == Stage.Left) {
            float yaw = locomotion.transform.eulerAngles.y;
            float delta = Mathf.DeltaAngle(lastYaw,yaw); lastYaw = yaw;
            turnTotal = Mathf.Max(0,turnTotal + (stage == Stage.Right ? delta : -delta));
            if (turnTotal >= turnDegrees) {
                Feedback();
                if (stage == Stage.Right) { stage = Stage.Left; turnTotal = 0; SetHint("2 / 3   Turn Left", "Move the right thumbstick\nleft once."); PlayVoice("turn_left"); }
                else StartTeleportStage();
            }
        } else if (stage == Stage.Teleport) {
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
                    hud.transform.SetPositionAndRotation(top + menuRect.up*.245f, menuRect.rotation);
                    return;
                }
            }
            Vector3 forward = head.forward; forward.y = 0;
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 desired = head.position + forward*hudDistance + Vector3.up*hudHeight;
            float blend = 1f-Mathf.Exp(-Mathf.Max(.1f,hudFollowSpeed)*Time.unscaledDeltaTime);
            hud.transform.position = Vector3.Lerp(hud.transform.position,desired,blend);
            hud.transform.rotation = Quaternion.Slerp(hud.transform.rotation,Quaternion.LookRotation(forward,Vector3.up),blend);
        }
    }
    public void BeginTutorial() {
        if (stage != Stage.Idle) return;
        Resolve();
        if (!campusMenu || !campusMenu.isActiveAndEnabled) campusMenu = FindFirstObjectByType<CampusMenu>();
        if (!locomotion || !head) { Debug.LogWarning("Campus Tutorial: PlayerLocomotion/head missing.",this); return; }
        if (!hud) CreateHUD();
        pendingExit = pendingLeft = pendingRight = false;
        rigMoved = false;
        HideTarget();
        stage = Stage.Right; lastYaw = locomotion.transform.eulerAngles.y; turnTotal = 0;
        SetHint("1 / 3   Turn Right", "Move the right thumbstick\nright once.");
        PlayVoice("turn_right");
        if (debugInteraction) Debug.Log("[Campus Tutorial] Started: Turn Right",this);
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
        SetHint("3 / 3   Teleport", "Push the right thumbstick forward.\nAim at the yellow circle and release.");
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
                clubReveal.Begin(campusMenu,head,MakeRoundedSpriteIfNeeded(),clubRevealInterval,clubBeaconHeight,clubBeaconWidth,clubBeaconHaloWidth,clubBillboardScale,iceCreamBeaconHeight,clubFocusAngle,clubFocusDwell);
                SetHint("Find the Clubs", "Look around slowly.\nFace each club to reveal its marker.", "0 / "+clubReveal.Count+" clubs revealed");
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
                SetHint("Open the Menu", "Press the Menu button\non your LEFT controller.");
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
                SetHint("Find the Clubs", clubReveal.Count>0 ? "All "+clubReveal.Count+" available clubs revealed.\nLook around to see their markers." : "Club markers are not configured.\nYou can still explore the campus.", "Press B to continue.");
                // This is only a HUD update within the same lesson. Let find_club
                // finish naturally; B advances to how_to_play and replaces it.
            } else if (discovered!=lastRevealedCount) {
                lastRevealedCount=discovered;
                SetHint("Find the Clubs", "Look around slowly.\nFace each club to reveal its marker.", discovered+" / "+clubReveal.Count+" clubs revealed");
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
        StopVoice();
        if (hud) hud.SetActive(false);
        bool finished = movementLocked;
        HideTarget(); ClearClubReveal(); ReleaseBriefing();
        pendingExit = pendingLeft = pendingRight = false;
        leftGripLast = leftGripButton || (input != null && input.LeftGrip >= gripThreshold);
        rightGripLast = rightGripButton || (input != null && input.RightGrip >= gripThreshold);
        leftHovered=rightHovered=false;
        rigMoved = false; turnTotal = 0;
        stage = Stage.Idle;
        if (finished) onTutorialCompleted?.Invoke();
        if (debugInteraction) Debug.Log("[Campus Tutorial] Exited. Ready to start again.", this);
    }
    void Feedback() { if (feedbackAudio && feedbackAudio.clip) feedbackAudio.Play(); if (rightHand) rightHand.SendHaptic(.25f,.08f); }
    void SetHint(string title,string body,string footer = "") {
        hudTitle.text=title; hudBody.text=HighlightButtons(body); hudFooter.text=HighlightButtons(footer);
        bool hasFooter = !string.IsNullOrEmpty(footer);
        hudFooter.gameObject.SetActive(hasFooter);
        var bodyRect = hudBody.rectTransform;
        bodyRect.anchoredPosition = new Vector2(0,hasFooter ? -12 : -43);
        bodyRect.sizeDelta = new Vector2(900,hasFooter ? 165 : 217);
        hudBody.lineSpacing = stage == Stage.MenuLesson ? 4 : 12;
        hudBody.paragraphSpacing = stage == Stage.MenuLesson ? 2 : 8;
        if (!hud.activeSelf && head) {
            Vector3 forward=Vector3.ProjectOnPlane(head.forward,Vector3.up).normalized;
            if (forward.sqrMagnitude<.001f) forward=Vector3.forward;
            hud.transform.position=head.position+forward*hudDistance+Vector3.up*hudHeight;
            hud.transform.rotation=Quaternion.LookRotation(forward,Vector3.up);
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
    void CreateHUD() {
        if (hud) return;
        hud = new GameObject("TutorialHUD",typeof(RectTransform),typeof(Canvas));
        hud.transform.SetParent(transform,false);
        var canvas=hud.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace;
        var rect=hud.GetComponent<RectTransform>(); rect.sizeDelta=new Vector2(1000,390); rect.localScale=Vector3.one*.00095f;
        var panel=new GameObject("Background",typeof(RectTransform),typeof(Image)); panel.transform.SetParent(hud.transform,false);
        var pr=panel.GetComponent<RectTransform>(); pr.anchorMin=Vector2.zero; pr.anchorMax=Vector2.one; pr.offsetMin=pr.offsetMax=Vector2.zero;
        var image=panel.GetComponent<Image>(); image.sprite=MakeRoundedSprite(); image.type=Image.Type.Sliced; image.pixelsPerUnitMultiplier=1f; image.color=new Color(.035f,.10f,.17f,.94f); image.raycastTarget=false;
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
            c.startColor=c.endColor=new Color(1f,.86f,.14f,.9f+.1f*pulse);
            h.startColor=h.endColor=new Color(1f,.73f,.04f,.12f+.10f*pulse);
        }
    }
    void AnimateRing() {
        if (!ring) return;
        float t=Mathf.Repeat(Time.unscaledTime*.8f,1f); float p=.5f+.5f*Mathf.Sin(Time.unscaledTime*5f);
        Draw(core,targetRadius*(.94f+.06f*p),new Color(1f,.85f,.12f,1f));
        Draw(halo,targetRadius,new Color(1f,.72f,.03f,.14f+.12f*p));
        Draw(wave,targetRadius*Mathf.Lerp(.58f,1.32f,t),new Color(1f,.85f,.13f,1f-t));
    }
}
