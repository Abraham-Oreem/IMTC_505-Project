using UnityEngine;

/// <summary>
/// UBCO Journal Book, using Abraham's shared VR input system.
/// The book stays fixed on the desk (not grabbable).
/// Grip near a free page edge: physically bend and turn the page.
/// Hold Trigger to aim at the photo; press Grip to enter the photo dive.
/// This script deliberately does NOT read UnityEngine.XR.InputDevices,
/// does NOT alter HandInteractor, and does NOT implement a second XR rig.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class UBCOJournalVRController : MonoBehaviour
{
    [Header("Existing book pieces")]
    public UBCOJournalDeformablePage frontCover;
    public UBCOJournalDeformablePage page01;
    public UBCOJournalDeformablePage page02;
    public BoxCollider campusPhotoClickArea;

    [Header("Photo (not part of the Grip interaction)")]
    public string campusSceneName = "CourtyardMain";
    public bool photoClickLoadsScene = true; // Legacy setting kept for prefab compatibility; no scene is loaded.

    [Header("Photo dive (room only)")]
    [Min(0.6f)] public float photoDiveDuration = 1.8f;
    public BookPortalTransition portalTransition;

    [Header("Interaction distances, metres")]
    [Tooltip("Optional legacy field retained so existing prefab values are preserved. The tracked HandInteractor transforms are used instead.")]
    public Transform trackingSpace;
    [Tooltip("Legacy, no effect: the whole book can no longer be grabbed.")]
    public float bookGrabRadius = 0.13f;
    public float pageGrabRadius = 0.14f;
    public float photoTouchRadius = 0.065f;
    public float snapSpeed = 8f;
    [Range(0.3f, 0.9f)] public float gripThreshold = 0.55f;

    private InputManager _input;
    private HandInteractor _leftHand;
    private HandInteractor _rightHand;
    private Rigidbody _body;

    private bool _leftGripButton;
    private bool _rightGripButton;
    private bool _leftGripLast;
    private bool _rightGripLast;

    private int _holdingPage = -1;
    private UBCOJournalDeformablePage _currentPage;
    private float _coverGoal;
    private float _page01Goal;
    private float _page02Goal;
    private Transform _leftRayOrigin;
    private Transform _rightRayOrigin;
    private bool _warnedNoSystem;
    private bool _photoDiveStarted;
    private UBCOJournalRoomGuide _roomGuide;

    [Header("Welcome sign (room-space position)")]
    [Tooltip("Offset from the book initial position; horizontal coordinates use world axes.")]
    public Vector3 welcomeSignOffset = new Vector3(-1.1f, 0f, -0.75f);
    [Tooltip("World Y coordinate of the room floor.")]
    public float roomFloorY = 0f;

    // The scene can keep the book controller with empty serialized slots.
    // Resolve its existing child components without altering any Grip/page logic.
    private void ResolveBookReferences()
    {
        if (frontCover == null || page01 == null || page02 == null)
        {
            foreach (UBCOJournalDeformablePage page in GetComponentsInChildren<UBCOJournalDeformablePage>(true))
            {
                if (page.name == "02_FrontCover_BEND" && frontCover == null)
                    frontCover = page;
                else if (page.name == "03_Page01_Campus_BEND" && page01 == null)
                    page01 = page;
                else if (page.name == "04_Page02_Notes_BEND" && page02 == null)
                    page02 = page;
            }
        }

        if (campusPhotoClickArea == null)
        {
            foreach (BoxCollider collider in GetComponentsInChildren<BoxCollider>(true))
            {
                if (collider.name == "05_CampusPhoto_ClickArea")
                {
                    campusPhotoClickArea = collider;
                    break;
                }
            }
        }

        if (frontCover == null || page01 == null || page02 == null || campusPhotoClickArea == null)
            Debug.LogError("[UBCO Journal] Missing book child references. Verify that the journal prefab contains the cover, two pages, and photo collider.", this);
    }

    private void Awake()
    {
        ResolveBookReferences();
        _body = GetComponent<Rigidbody>();
        // Keep the complete journal fixed in its authored position.
        // Only the page meshes move when Grip is held near a free edge.
        if (_body != null)
        {
            if (!_body.isKinematic)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
            _body.isKinematic = true;
            _body.useGravity = false;
        }
    }

    private void Start()
    {
        _coverGoal = frontCover != null ? Mathf.Round(frontCover.turnProgress) : 0f;
        _page01Goal = page01 != null ? Mathf.Round(page01.turnProgress) : 0f;
        _page02Goal = page02 != null ? Mathf.Round(page02.turnProgress) : 0f;
        FindHands();
        BindInput();
        // Visual guidance is independent of the Grip page mechanics.
        _roomGuide = UBCOJournalRoomGuide.Ensure(this);
    }

    private void FindHands()
    {
        // Exactly the transforms already driven by Abraham's TrackedPoseDriver.
        HandInteractor[] hands = FindObjectsByType<HandInteractor>(FindObjectsSortMode.None);
        foreach (HandInteractor candidate in hands)
        {
            if (!candidate.isActiveAndEnabled) continue;
            if (candidate.Hand == Hand.Left && _leftHand == null)
            {
                _leftHand = candidate;
                _leftRayOrigin = FindRayOrigin(candidate.transform);
            }
            if (candidate.Hand == Hand.Right && _rightHand == null)
            {
                _rightHand = candidate;
                _rightRayOrigin = FindRayOrigin(candidate.transform);
            }
        }
    }

    private static Transform FindRayOrigin(Transform controller)
    {
        // Abraham's scene names the ray-direction child "UniversalController".
        Transform[] all = controller.GetComponentsInChildren<Transform>(true);
        foreach (Transform t in all)
            if (t.name == "UniversalController") return t;
        return controller;
    }

    private void BindInput()
    {
        if (_input != null) return;
        if (GameManager.Instance == null || GameManager.Instance.VRInput == null) return;
        _input = GameManager.Instance.VRInput;
        _input.LeftGripPressed += LeftGripPressed;
        _input.LeftGripReleased += LeftGripReleased;
        _input.RightGripPressed += RightGripPressed;
        _input.RightGripReleased += RightGripReleased;
    }

    private void UnbindInput()
    {
        if (_input == null) return;
        _input.LeftGripPressed -= LeftGripPressed;
        _input.LeftGripReleased -= LeftGripReleased;
        _input.RightGripPressed -= RightGripPressed;
        _input.RightGripReleased -= RightGripReleased;
        _input = null;
    }

    private void LeftGripPressed() { _leftGripButton = true; }
    private void LeftGripReleased() { _leftGripButton = false; }
    private void RightGripPressed() { _rightGripButton = true; }
    private void RightGripReleased() { _rightGripButton = false; }

    private void LateUpdate()
    {
        if (_photoDiveStarted) return;
        if (_input == null) BindInput();
        if (_leftHand == null || _rightHand == null) FindHands();
        if (_input == null || (_leftHand == null && _rightHand == null))
        {
            if (!_warnedNoSystem)
            {
                Debug.LogWarning("[UBCO Journal] Waiting for GameManager.VRInput and active HandInteractors in the room scene.", this);
                _warnedNoSystem = true;
            }
            return;
        }

        // Both the button event and the grip analogue value come from the
        // SAME InputManager used by Abraham; neither uses legacy XR InputDevices.
        bool leftGrip = _leftGripButton || _input.LeftGrip >= gripThreshold;
        bool rightGrip = _rightGripButton || _input.RightGrip >= gripThreshold;

        // Trigger only aims. Grip alone still grabs the book or turns pages.
        // The same hand must hold Trigger while its ray hits the PHOTO, then
        // press Grip to enter. Consume only that specific Grip press.
        bool photoVisibleNow = IsPhotoVisible();
        bool leftAimingPhoto = photoVisibleNow && _input.LeftTrigger >= 0.55f && RayHitsPhoto(_leftRayOrigin);
        bool rightAimingPhoto = photoVisibleNow && _input.RightTrigger >= 0.55f && RayHitsPhoto(_rightRayOrigin);

        bool entering = false;
        if (leftGrip && !_leftGripLast)
        {
            entering = leftAimingPhoto && TryEnterPhoto(_leftHand);
            if (!entering) BeginGrip(0);
        }
        if (!entering && rightGrip && !_rightGripLast)
        {
            entering = rightAimingPhoto && TryEnterPhoto(_rightHand);
            if (!entering) BeginGrip(1);
        }
        if (entering) return; // All UI vanished immediately on entry.

        if (_holdingPage == 0) BendPage(_leftHand, leftGrip);
        if (_holdingPage == 1) BendPage(_rightHand, rightGrip);

        if (!leftGrip && _leftGripLast) ReleaseGrip(0);
        if (!rightGrip && _rightGripLast) ReleaseGrip(1);

        _leftGripLast = leftGrip;
        _rightGripLast = rightGrip;

        AnimatePage(frontCover, _coverGoal);
        AnimatePage(page01, _page01Goal);
        AnimatePage(page02, _page02Goal);

        bool photoVisible = IsPhotoVisible();
        if (campusPhotoClickArea != null)
            campusPhotoClickArea.enabled = photoVisible;
        if (_roomGuide != null)
            _roomGuide.Refresh(photoVisible, leftAimingPhoto, rightAimingPhoto,
                               _leftHand, _rightHand);
    }

    private HandInteractor GetHand(int side)
    {
        return side == 0 ? _leftHand : _rightHand;
    }

    private void BeginGrip(int side)
    {
        // Page-only interaction. Grip never picks up or moves the book body.
        HandInteractor hand = GetHand(side);
        if (hand == null || _holdingPage >= 0) return;

        UBCOJournalDeformablePage page = SelectPage(hand.transform.position);
        if (page == null) return;

        _currentPage = page;
        _holdingPage = side;
        Debug.Log("[UBCO Journal] Page held with Grip: " + page.name, this);
    }

    private UBCOJournalDeformablePage SelectPage(Vector3 handPosition)
    {
        UBCOJournalDeformablePage forward = null;
        UBCOJournalDeformablePage backward = null;

        if (frontCover != null && frontCover.turnProgress < 0.90f) forward = frontCover;
        else if (page01 != null && page01.turnProgress < 0.90f) forward = page01;
        else if (page02 != null && page02.turnProgress < 0.90f) forward = page02;

        if (page02 != null && page02.turnProgress > 0.90f) backward = page02;
        else if (page01 != null && page01.turnProgress > 0.90f) backward = page01;
        else if (frontCover != null && frontCover.turnProgress > 0.90f) backward = frontCover;

        float forwardDistance = PageEdgeDistance(forward, handPosition);
        float backwardDistance = PageEdgeDistance(backward, handPosition);
        // Older prefabs serialize 0.105 m, which is overly strict in hand-tracked VR.
        // The existing inspector value still works when it is greater than 0.18 m.
        float maximum = Mathf.Max(0.18f, pageGrabRadius);
        if (forwardDistance <= backwardDistance && forwardDistance <= maximum) return forward;
        if (backwardDistance <= maximum) return backward;
        return null;
    }

    private static float PageEdgeDistance(UBCOJournalDeformablePage page, Vector3 handPosition)
    {
        if (page == null) return float.PositiveInfinity;
        Vector3 handLocal = page.transform.InverseTransformPoint(handPosition);
        float angle = page.turnProgress * Mathf.PI;
        float x = page.pageWidth * Mathf.Cos(angle);
        float y = page.pageWidth * Mathf.Sin(angle) * 0.82f;
        float z = Mathf.Clamp(handLocal.z, -page.pageHeight * 0.5f, page.pageHeight * 0.5f);
        Vector3 edgeWorld = page.transform.TransformPoint(new Vector3(x, y, z));
        return Vector3.Distance(handPosition, edgeWorld);
    }

    private void BendPage(HandInteractor hand, bool grip)
    {
        if (hand == null || !grip || _currentPage == null) return;
        Vector3 local = _currentPage.transform.InverseTransformPoint(hand.transform.position);
        float horizontal = Mathf.Clamp(local.x / Mathf.Max(0.001f, _currentPage.pageWidth), -1f, 1f);
        float turn = Mathf.Acos(horizontal) / Mathf.PI;
        float curl = Mathf.Clamp(local.y - 0.045f, 0f, 0.075f);
        _currentPage.SetTurn(turn, curl);
    }

    private void ReleaseGrip(int side)
    {
        if (_holdingPage == side)
        {
            float goal = _currentPage != null && _currentPage.turnProgress >= 0.5f ? 1f : 0f;
            if (_currentPage == frontCover) _coverGoal = goal;
            if (_currentPage == page01) _page01Goal = goal;
            if (_currentPage == page02) _page02Goal = goal;
            _currentPage = null;
            _holdingPage = -1;
        }
    }

    private void AnimatePage(UBCOJournalDeformablePage page, float goal)
    {
        if (page == null || page == _currentPage) return;
        float progress = Mathf.MoveTowards(page.turnProgress, goal,
                                           Mathf.Max(0.01f, snapSpeed) * Time.deltaTime * 0.14f);
        page.SetTurn(progress);
    }

    private bool IsPhotoVisible()
    {
        return frontCover != null && page01 != null && campusPhotoClickArea != null &&
               frontCover.turnProgress > 0.94f && page01.turnProgress < 0.12f;
    }

    private bool RayHitsPhoto(Transform rayOrigin)
    {
        if (rayOrigin == null || campusPhotoClickArea == null) return false;
        // Abraham's HandInteractor sends its ray along -rayOrigin.forward.
        // Raycast the photo collider directly: the opaque book BoxCollider
        // must not block an aim at this IsTrigger photo region.
        Ray ray = new Ray(rayOrigin.position, -rayOrigin.forward);
        return campusPhotoClickArea.Raycast(ray, out RaycastHit hit, 3.5f);
    }

    private bool TryEnterPhoto(HandInteractor aimingHand)
    {
        if (_photoDiveStarted || aimingHand == null || campusPhotoClickArea == null)
            return false;

        // if (!UBCOPhotoDiveTransition.TryBegin(campusPhotoClickArea, photoDiveDuration))
        //     return false;

        // Hide the in-headset hint on this very frame and keep haptics active
        // only until the already-existing black-screen transition finishes.
        if (_roomGuide != null)
            _roomGuide.BeginPhotoDive(aimingHand, photoDiveDuration);
        FreezeBookForDive();
        if (portalTransition == null || !portalTransition.Begin())
            StartCoroutine(LoadNextScene());
        return true;
    }

    private System.Collections.IEnumerator LoadNextScene()
    {
        if (GameManager.Instance != null)
        {
            Destroy(GameManager.Instance.gameObject);
            yield return null;
        }

        yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(
            "CoutyardMain", UnityEngine.SceneManagement.LoadSceneMode.Single);
    }

    private void FreezeBookForDive()
    {
        // The book is already stationary. Only end any in-progress page turn.
        _photoDiveStarted = true;
        _holdingPage = -1;
        _currentPage = null;

        if (_body != null)
        {
            _body.isKinematic = true;
            _body.useGravity = false;
            _body.detectCollisions = false;
        }
    }

    private void OnDisable()
    {
        if (_holdingPage >= 0) ReleaseGrip(_holdingPage);
        _leftGripButton = _rightGripButton = false;
        _leftGripLast = _rightGripLast = false;
        UnbindInput();
    }
}
