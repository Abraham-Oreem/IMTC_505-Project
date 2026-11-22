using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Scene-authored, editor-visible guidance prefab for the UBCO Journal.
/// Visual objects are regular prefab children, never created at runtime.
/// Abraham's HandInteractor handles haptics. The book owns Grip/page logic.
/// </summary>
[DisallowMultipleComponent]
public sealed class UBCOJournalRoomGuide : MonoBehaviour
{
    [Header("Editor-visible objects (drag/move directly in Scene)")]
    public Transform welcomeSign;
    public Transform bookArrow;
    public RectTransform headsetHint;
    public TMP_Text hintTitle;
    public TMP_Text hintBody;

    [Header("Arrow motion")]
    [Range(0f, .15f)] public float bobAmplitude = .055f;
    [Range(.1f, 8f)] public float bobFrequency = 2.1f;

    [Header("Photo glow (metres)")]
    [Tooltip("Moves the light outline slightly inside the image border.")]
    [Range(0f, .01f)] public float photoOutlineInset = .003f;
    [Tooltip("Offset relative to the top of the photo's BoxCollider. A slight negative value keeps the light close to the paper instead of floating above it.")]
    [Range(-.003f, .005f)] public float photoOutlineHeightOffset = -.0015f;
    [Range(.002f, .02f)] public float haloWidth = .008f;
    [Range(.001f, .008f)] public float goldEdgeWidth = .0022f;

    [Header("Photo outline fit (metres)")]
    [Tooltip("The photo artwork extends farther left than its click collider. Extend the illuminated border to the actual artwork edge.")]
    [Range(0f, .02f)] public float photoOutlineLeftExtension = .008f;
    [Tooltip("Extend the outline toward the lower edge of the printed image.")]
    [Range(0f, .01f)] public float photoOutlineBottomExtension = .003f;

    private UBCOJournalVRController book;
    private Camera head;
    private Vector3 initialArrowOffset;
    private LineRenderer farHaloLine;
    private LineRenderer midHaloLine;
    private LineRenderer haloLine;
    private LineRenderer coreLine;
    private bool lastHintOpened = true;
    private bool previousLeftAim;
    private bool previousRightAim;
    private bool diveStarted;
    private Coroutine hapticRoutine;
    private HandInteractor lastLeftHand;
    private HandInteractor lastRightHand;

    // Quest 2: B is Abraham's RightSecondaryButton. The sign is the only
    // guidance visible before B; pressing B reveals the book arrow and HUD.
    private InputManager startInput;
    private bool guidanceStarted;

    private void Awake()
    {
        // Scene-authored objects must stay visible in Edit Mode, but not appear
        // in the first rendered frame of the standalone Quest build.
        if (bookArrow != null) bookArrow.gameObject.SetActive(false);
        if (headsetHint != null) headsetHint.gameObject.SetActive(false);
    }

    private void Update()
    {
        // GameManager may initialize after this component, so retry binding.
        if (!guidanceStarted && startInput == null) BindStartInput();
    }

    private void BindStartInput()
    {
        if (startInput != null) return;
        if (GameManager.Instance == null || GameManager.Instance.VRInput == null)
            return;
        startInput = GameManager.Instance.VRInput;
        startInput.RightSecondaryPressed += OnStartButtonPressed;
    }

    private void OnStartButtonPressed()
    {
        if (guidanceStarted || diveStarted) return;
        guidanceStarted = true;
        bool opened = book != null && book.frontCover != null &&
                      book.frontCover.turnProgress > .94f;
        if (headsetHint != null) headsetHint.gameObject.SetActive(true);
        if (bookArrow != null) bookArrow.gameObject.SetActive(!opened);
        SetHintText(opened);
        previousLeftAim = false;
        previousRightAim = false;
    }

    private void SetWelcomeStartText()
    {
        if (welcomeSign == null) return;
        // Handles both front and back text created by the existing Builder.
        foreach (TMP_Text label in welcomeSign.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label.name.EndsWith("Action_EDIT_TEXT"))
                label.text = "PRESS B TO START";
        }
    }

    // Called from the EXISTING book controller. Do not add a second controller.
    public static UBCOJournalRoomGuide Ensure(UBCOJournalVRController owner)
    {
        UBCOJournalRoomGuide guide = FindFirstObjectByType<UBCOJournalRoomGuide>();
        if (guide == null)
        {
            Debug.LogWarning("[Journal Guide] Drag JournalRoomGuide_Editable.prefab into initial room Scene. Book Grip still works without it.", owner);
            return null;
        }
        guide.Initialize(owner);
        return guide;
    }

    private void Initialize(UBCOJournalVRController owner)
    {
        if (book != null) return;
        if (bookArrow == null || headsetHint == null || hintTitle == null || hintBody == null)
        {
            Debug.LogWarning("[Journal Guide] Prefab references are missing. Reimport JournalRoomGuide_Editable prefab.", this);
            return;
        }
        PlayerLocomotion locomotion = GameManager.Instance != null
            ? GameManager.Instance.player : null;
        if (locomotion == null) locomotion = FindFirstObjectByType<PlayerLocomotion>();
        head = locomotion != null ? locomotion.GetComponentInChildren<Camera>(true) : Camera.main;
        if (head == null)
        {
            Debug.LogWarning("[Journal Guide] No tracked Main Camera found.", this);
            return;
        }
        book = owner;
        // Preserve the arrow position authored in Edit Mode, relative to the book.
        initialArrowOffset = bookArrow.position - book.transform.position;
        // Move the already-authored HUD under the actual XR camera. Its local
        // transform is preserved, so its Edit Mode offset is respected.
        headsetHint.SetParent(head.transform, false);
        headsetHint.localRotation = Quaternion.identity;
        // Only the physical welcome sign shows when the room first opens.
        bookArrow.gameObject.SetActive(false);
        headsetHint.gameObject.SetActive(false);
        SetHintText(false);
        SetWelcomeStartText();
        BindStartInput();
        CreatePhotoOutline();
    }

    public void Refresh(bool photoVisible, bool leftAiming, bool rightAiming,
                        HandInteractor left, HandInteractor right)
    {
        if (book == null || diveStarted) return;
        // Both HandInteractors come from Abraham's existing controller rig.
        lastLeftHand = left;
        lastRightHand = right;
        bool opened = book.frontCover != null && book.frontCover.turnProgress > .94f;
        // B gates the HUD/arrow only. Photo outline and haptics must remain
        // available when an opened, interactive photo is aimed at, even if
        // the player opened the book before pressing B.
        if (!guidanceStarted)
        {
            if (bookArrow != null) bookArrow.gameObject.SetActive(false);
            if (headsetHint != null) headsetHint.gameObject.SetActive(false);
        }
        else
        {
            if (bookArrow != null)
            {
                if (bookArrow.gameObject.activeSelf == opened)
                    bookArrow.gameObject.SetActive(!opened);
                if (!opened)
                {
                    Vector3 pos = book.transform.position + initialArrowOffset;
                    pos.y += bobAmplitude * Mathf.Sin(Time.unscaledTime * bobFrequency);
                    bookArrow.position = pos;
                    Vector3 direction = head.transform.position - pos;
                    direction.y = 0f;
                    if (direction.sqrMagnitude > .0001f)
                        bookArrow.rotation = Quaternion.LookRotation(-direction.normalized, Vector3.up);
                }
            }
            SetHintText(opened);
        }

        bool aiming = opened && photoVisible && (leftAiming || rightAiming);
        if (aiming && coreLine == null) CreatePhotoOutline();
        if (farHaloLine != null) farHaloLine.enabled = aiming;
        if (midHaloLine != null) midHaloLine.enabled = aiming;
        if (haloLine != null) haloLine.enabled = aiming;
        if (coreLine != null) coreLine.enabled = aiming;
        if (aiming)
        {
            UpdatePhotoOutline();
            // Four soft layers read as radiating light instead of a single
            // detached strip. No URP Bloom/Post Processing is required.
            float pulse = .88f + .12f * Mathf.Sin(Time.unscaledTime * 6.5f);
            SetLineColor(farHaloLine, new Color(1f, .53f, .14f, .16f * pulse));
            SetLineColor(midHaloLine, new Color(1f, .64f, .25f, .26f * pulse));
            SetLineColor(haloLine,    new Color(1f, .77f, .39f, .49f * pulse));
            SetLineColor(coreLine,    new Color(1f, .92f, .64f, .99f * pulse));
        }
        if (leftAiming && !previousLeftAim && left != null) left.SendHaptic(.35f, .09f);
        if (rightAiming && !previousRightAim && right != null) right.SendHaptic(.35f, .09f);
        previousLeftAim = leftAiming;
        previousRightAim = rightAiming;
    }

    private void SetHintText(bool opened)
    {
        if (hintTitle == null || hintBody == null || (lastHintOpened == opened && book != null)) return;
        lastHintOpened = opened;
        if (opened)
        {
            hintTitle.text = "A NEW WORLD IS WAITING";
            hintBody.text = "Hold TRIGGER to aim at the photo\nPress GRIP to enter";
        }
        else
        {
            hintTitle.text = "THE STORY STARTS HERE";
            hintBody.text = "Find the journal beneath the arrow\nHold GRIP to turn its pages";
        }
    }

    public void BeginPhotoDive(HandInteractor pressedHand, float duration)
    {
        diveStarted = true;
        if (bookArrow != null) bookArrow.gameObject.SetActive(false);
        if (headsetHint != null) headsetHint.gameObject.SetActive(false);
        if (farHaloLine != null) farHaloLine.enabled = false;
        if (midHaloLine != null) midHaloLine.enabled = false;
        if (haloLine != null) haloLine.enabled = false;
        if (coreLine != null) coreLine.enabled = false;
        if (hapticRoutine != null) StopCoroutine(hapticRoutine);

        // Use Abraham's already-tracked left and right hands. No extra input
        // bindings, and no changes to the Grip/page turning controller.
        HandInteractor left = lastLeftHand;
        HandInteractor right = lastRightHand;
        if (pressedHand != null)
        {
            if (pressedHand.Hand == Hand.Left) left = pressedHand;
            else if (pressedHand.Hand == Hand.Right) right = pressedHand;
        }
        // The dive now takes longer; continue bilateral haptics until its
        // actual black-screen finish, not the older 1.8 second request.
        hapticRoutine = StartCoroutine(StrongHapticUntilBlack(
            left, right, UBCOPhotoDiveTransition.GetEffectiveDuration(duration)));
    }

    private IEnumerator StrongHapticUntilBlack(HandInteractor left, HandInteractor right, float duration)
    {
        float end = Time.unscaledTime + Mathf.Max(.6f, duration);
        while (Time.unscaledTime < end)
        {
            float remaining = end - Time.unscaledTime;
            float pulse = Mathf.Min(.12f, remaining);
            if (left != null) left.SendHaptic(1f, pulse);
            if (right != null && right != left) right.SendHaptic(1f, pulse);
            yield return new WaitForSecondsRealtime(Mathf.Min(.1f, remaining));
        }
        StopHandHaptics(left);
        if (right != left) StopHandHaptics(right);
        hapticRoutine = null;
    }

    private static void StopHandHaptics(HandInteractor hand)
    {
        if (hand == null) return;
        UnityEngine.XR.XRNode node = hand.Hand == Hand.Left
            ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand;
        UnityEngine.XR.InputDevice device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
        if (device.isValid) device.StopHaptics();
    }

    private void CreatePhotoOutline()
    {
        // Wider low-opacity outlines simulate a soft halo on mobile/Quest
        // without enabling costly HDR Bloom. All four share the same exact
        // photo-plane path so none looks like it is levitating above the page.
        farHaloLine = CreateOutline("Photo diffuse halo outer (runtime)",
            Mathf.Max(haloWidth * 3.7f, .030f), new Color(1f, .53f, .14f, .16f));
        midHaloLine = CreateOutline("Photo diffuse halo middle (runtime)",
            Mathf.Max(haloWidth * 2.35f, .020f), new Color(1f, .64f, .25f, .26f));
        haloLine = CreateOutline("Photo diffuse halo inner (runtime)",
            Mathf.Max(haloWidth * 1.2f, .012f), new Color(1f, .77f, .39f, .49f));
        coreLine = CreateOutline("Photo gold border (runtime)",
            Mathf.Max(goldEdgeWidth, .0028f), new Color(1f, .92f, .64f, .99f));
    }

    private static void SetLineColor(LineRenderer line, Color color)
    {
        if (line != null)
            line.startColor = line.endColor = color;
    }

    private LineRenderer CreateOutline(string name, float width, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 5;
        line.widthMultiplier = width;
        line.numCornerVertices = 4;
        line.numCapVertices = 2;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("UI/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogError("[Journal Guide] Cannot find a compatible shader for the photo outline.", this);
            line.enabled = false;
            return line;
        }
        line.material = new Material(shader);
        if (shader.name == "Universal Render Pipeline/Unlit")
        {
            // URP Unlit defaults to opaque; enforce vertex-colour transparency
            // when used as fallback for LineRenderer in Quest standalone builds.
            line.material.SetFloat("_Surface", 1f);
            line.material.SetFloat("_Blend", 0f);
            line.material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            line.material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            line.material.SetFloat("_ZWrite", 0f);
            line.material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            line.material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        line.sortingOrder = 30;
        line.startColor = line.endColor = color;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        return line;
    }

    private void UpdatePhotoOutline()
    {
        if (book == null || book.campusPhotoClickArea == null) return;
        BoxCollider photo = book.campusPhotoClickArea;
        Transform t = photo.transform;
        Vector3 c = photo.center;
        Vector3 r = photo.size * .5f;
        // The trigger is 3 mm thick and its TOP is above the rendered paper.
        // Using trigger top makes the line look detached in stereo. Anchor
        // directly to the page's real mesh plane with 1.5 mm clearance,
        // reducing depth-fighting after the page-stack mesh height fix.
        float surface = book.page01 != null
            ? t.InverseTransformPoint(book.page01.transform.position).y + .0015f
            : c.y + r.y + photoOutlineHeightOffset;
        // Match the photograph rectangle closely, without shrinking 3 mm
        // into the picture as the previous version did.
        float inset = Mathf.Clamp(photoOutlineInset, .0005f, .0015f);
        // The printed photo has an asymmetric margin: the collider starts about
        // 6-8 mm inside its left edge. Correct the LEFT side only rather than
        // scaling the whole glow, which would misalign the other three sides.
        float leftX = c.x - r.x + inset - photoOutlineLeftExtension;
        float rightX = c.x + r.x - inset;
        float bottomZ = c.z - r.z + inset - photoOutlineBottomExtension;
        float topZ = c.z + r.z - inset;
        Vector3[] corners = {
            t.TransformPoint(new Vector3(leftX,  surface, bottomZ)),
            t.TransformPoint(new Vector3(rightX, surface, bottomZ)),
            t.TransformPoint(new Vector3(rightX, surface, topZ)),
            t.TransformPoint(new Vector3(leftX,  surface, topZ)),
            t.TransformPoint(new Vector3(leftX,  surface, bottomZ))
        };
        if (farHaloLine != null) farHaloLine.SetPositions(corners);
        if (midHaloLine != null) midHaloLine.SetPositions(corners);
        if (haloLine != null) haloLine.SetPositions(corners);
        if (coreLine != null) coreLine.SetPositions(corners);
    }

    private void OnDisable()
    {
        if (startInput != null)
        {
            startInput.RightSecondaryPressed -= OnStartButtonPressed;
            startInput = null;
        }
    }

    private void OnDestroy()
    {
        if (startInput != null)
        {
            startInput.RightSecondaryPressed -= OnStartButtonPressed;
            startInput = null;
        }
        if (farHaloLine != null && farHaloLine.material != null) Destroy(farHaloLine.material);
        if (midHaloLine != null && midHaloLine.material != null) Destroy(midHaloLine.material);
        if (haloLine != null && haloLine.material != null) Destroy(haloLine.material);
        if (coreLine != null && coreLine.material != null) Destroy(coreLine.material);
    }
}
