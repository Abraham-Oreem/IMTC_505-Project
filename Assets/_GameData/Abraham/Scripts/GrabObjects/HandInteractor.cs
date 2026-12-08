using System;
using UnityEngine;

public class HandInteractor : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private Hand hand;
    [SerializeField] private Transform playSpace;
    [SerializeField] private Transform rayOrigin;
    [SerializeField] private LineRenderer rayLine;

    [Header("Ray")]
    [SerializeField] private float rayLength = 10f;
    [SerializeField] private float rayWidth = 0.005f;
    [SerializeField] private LayerMask rayLayers = ~0;
    [SerializeField] private bool alwaysShowRay = true;

    [Header("Throw")]
    [SerializeField] private int velocityFrames = 6;
    [SerializeField] private float throwMultiplier = 1f;
    [SerializeField] private float maxThrowVelocity = 20f;

    public Hand Hand => hand;
    public event Action<GameObject, GameObject> TargetChanged;

    private IGrabbable held;
    private IGrabbable target;
    private GameObject targetObject;
    private bool isPointing;
    private VelocityTracker tracker;

    private void Awake()
    {
        tracker = new VelocityTracker(velocityFrames);

        rayLine.positionCount = 2;
        rayLine.useWorldSpace = true;
        rayLine.startWidth = rayWidth;
        rayLine.endWidth = rayWidth;
        rayLine.startColor = Color.white;
        rayLine.endColor = Color.white;
        isPointing = alwaysShowRay;
        rayLine.enabled = alwaysShowRay;
    }

    private void Start()
    {
        InputManager input = GameManager.Instance.VRInput;

        if (hand == Hand.Right)
        {
            input.RightTriggerPressed += StartPointing;
            input.RightTriggerReleased += StopPointing;
            input.RightGripPressed += OnGripPressed;
            input.RightGripReleased += OnGripReleased;
        }
        else
        {
            input.LeftTriggerPressed += StartPointing;
            input.LeftTriggerReleased += StopPointing;
            input.LeftGripPressed += OnGripPressed;
            input.LeftGripReleased += OnGripReleased;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance == null) return;
        InputManager input = GameManager.Instance.VRInput;

        if (hand == Hand.Right)
        {
            input.RightTriggerPressed -= StartPointing;
            input.RightTriggerReleased -= StopPointing;
            input.RightGripPressed -= OnGripPressed;
            input.RightGripReleased -= OnGripReleased;
        }
        else
        {
            input.LeftTriggerPressed -= StartPointing;
            input.LeftTriggerReleased -= StopPointing;
            input.LeftGripPressed -= OnGripPressed;
            input.LeftGripReleased -= OnGripReleased;
        }
    }
    private void Update()
    {
        Vector3 localPosition = playSpace.InverseTransformPoint(transform.position);
        tracker.Track(localPosition, Time.deltaTime);

        if (held != null) return;

        if (isPointing && !IsRaySuppressed())
        {
            if (!rayLine.enabled) rayLine.enabled = true;
            UpdateRay();
        }
        else if (rayLine.enabled)
        {
            rayLine.enabled = false;
            SetTarget(null, null);
        }
    }

    private static readonly System.Collections.Generic.List<HandInteractor> allHands =
        new System.Collections.Generic.List<HandInteractor>();

    private void OnEnable()
    {
        if (!allHands.Contains(this)) allHands.Add(this);
    }

    private void OnDisable()
    {
        allHands.Remove(this);
    }

    private bool IsRaySuppressed()
    {
        if (hand == Hand.Right && GameManager.Instance != null &&
            GameManager.Instance.player != null && GameManager.Instance.player.IsTeleportRayVisible)
            return true;

        foreach (HandInteractor other in allHands)
            if (other != null && other.held is ArcheryBow)
                return true;

        return false;
    }

    public bool IsHoldingSomething => held != null;

    public Transform RayOrigin => rayOrigin;
    public Vector3 RayDirection => -rayOrigin.forward;

    public void DrawHeldRay(Vector3 end)
    {
        rayLine.enabled = true;
        rayLine.SetPosition(0, rayOrigin.position);
        rayLine.SetPosition(1, end);
    }

    public void ClearHeldRay()
    {
        rayLine.enabled = isPointing;
    }


    public bool ForceGrab(IGrabbable grabbable)
    {
        if (grabbable == null) return false;
        if (held != null) return false;           
        if (grabbable.IsHeld) return false;      

        held = grabbable;
        SetTarget(null, null);                   
        rayLine.enabled = false;

        held.OnGrab(this);
        return true;
    }

    private void OnGripPressed()
    {
        if (held == null)
            TryGrab();
    }

    private void OnGripReleased()
    {
        if (held != null)
            Release();
    }

    private void StartPointing()
    {
        isPointing = true;
        if (held == null) rayLine.enabled = true;
    }

    private void StopPointing()
    {
        if (alwaysShowRay) return;
        isPointing = false;
        rayLine.enabled = false;
        SetTarget(null, null);
    }

    public void ForceRelease()
    {
        if (held == null) return;

        held.OnRelease(Vector3.zero);
        held = null;
    }

    private void UpdateRay()
    {
        Vector3 start = rayOrigin.position;
        Vector3 direction = -rayOrigin.forward;
        Vector3 end = start + direction * rayLength;

        IGrabbable newTarget = null;
        GameObject newTargetObject = null;

        if (Physics.Raycast(start, direction, out RaycastHit hit, rayLength,
                            rayLayers, QueryTriggerInteraction.Ignore))
        {
            end = hit.point;

            IGrabbable grabbable = hit.collider.GetComponentInParent<IGrabbable>();

            if (grabbable != null && !grabbable.IsHeld)
            {
                newTarget = grabbable;
                newTargetObject = (grabbable as Component).gameObject;
            }
        }

        rayLine.SetPosition(0, start);
        rayLine.SetPosition(1, end);

        SetTarget(newTarget, newTargetObject);
    }

    private void SetTarget(IGrabbable newTarget, GameObject newTargetObject)
    {
        if (newTargetObject == targetObject) return;

        GameObject previous = targetObject;

        target?.OnHoverExit(this);

        target = newTarget;
        targetObject = newTargetObject;

        target?.OnHoverEnter(this);

        TargetChanged?.Invoke(previous, newTargetObject);
    }

    public void SendHaptic(float amplitude, float duration)
    {
        UnityEngine.XR.XRNode node = hand == Hand.Left
            ? UnityEngine.XR.XRNode.LeftHand
            : UnityEngine.XR.XRNode.RightHand;

        UnityEngine.XR.InputDevice device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);

        if (!device.isValid) return;

        if (device.TryGetHapticCapabilities(out UnityEngine.XR.HapticCapabilities capabilities)
            && capabilities.supportsImpulse)
        {
            device.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
        }
    }

    public void SendHapticPattern(float amplitude, float duration, int count, float gap)
    {
        if (!isActiveAndEnabled) return;
        StartCoroutine(HapticPattern(amplitude, duration, count, gap));
    }

    private System.Collections.IEnumerator HapticPattern(float amplitude, float duration, int count, float gap)
    {
        for (int i = 0; i < count; i++)
        {
            SendHaptic(amplitude, duration);
            if (i < count - 1)
                yield return new WaitForSeconds(duration + gap);
        }
    }


    private void TryGrab()
    {
        if (held != null) return;
        if (target == null) return;
        if (target.IsHeld) return;

        held = target;
        SetTarget(null, null);
        rayLine.enabled = false;

        held.OnGrab(this);
    }

    private void Release()
    {
        if (held == null) return;

        Vector3 velocity = playSpace.TransformDirection(tracker.GetVelocity());
        velocity = Vector3.ClampMagnitude(velocity * throwMultiplier, maxThrowVelocity);

        held.OnRelease(velocity);
        held = null;
    }
}