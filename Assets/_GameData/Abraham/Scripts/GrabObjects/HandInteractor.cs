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

    [Header("Throw")]
    [SerializeField] private int velocityFrames = 6;
    [SerializeField] private float throwMultiplier = 1f;
    [SerializeField] private float maxThrowVelocity = 20f;

    [Header("Drop (for objects that stay in the hand)")]
    [SerializeField] private float dropHoldTime = 1f;

    private bool dropButtonHeld;
    private float dropTimer;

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
        rayLine.enabled = false;
    }

    private void Start()
    {
        InputManager input = GameManager.Instance.VRInput;

        if (hand == Hand.Right)
        {
            input.RightTriggerPressed += StartPointing;
            input.RightTriggerReleased += StopPointing;
            input.RightPrimaryPressed += OnPrimaryPressed;
            input.RightPrimaryReleased += OnPrimaryReleased;
        }
        else
        {
            input.LeftTriggerPressed += StartPointing;
            input.LeftTriggerReleased += StopPointing;
            input.LeftPrimaryPressed += OnPrimaryPressed;
            input.LeftPrimaryReleased += OnPrimaryReleased;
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
            input.RightPrimaryPressed -= OnPrimaryPressed;
            input.RightPrimaryReleased -= OnPrimaryReleased;
        }
        else
        {
            input.LeftTriggerPressed -= StartPointing;
            input.LeftTriggerReleased -= StopPointing;
            input.LeftPrimaryPressed -= OnPrimaryPressed;
            input.LeftPrimaryReleased -= OnPrimaryReleased;
        }
    }
    private void Update()
    {
        Vector3 localPosition = playSpace.InverseTransformPoint(transform.position);
        tracker.Track(localPosition, Time.deltaTime);

        if (isPointing && held == null)
        {
            UpdateRay();
        }

        if (dropButtonHeld)
        {
            dropTimer += Time.deltaTime;

            if (dropTimer >= dropHoldTime)
            {
                dropButtonHeld = false;
                dropTimer = 0f;

                ForceRelease();
                SendHaptic(0.5f, 0.1f);
            }
        }
    }

    public bool IsHoldingSomething => held != null;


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

    private void OnPrimaryPressed()
    {
        if (held == null)
        {
            TryGrab();
        }
        else if (held.StaysInHand)
        {
            dropButtonHeld = true;
            dropTimer = 0f;
        }
    }

    private void OnPrimaryReleased()
    {
        dropButtonHeld = false;
        dropTimer = 0f;
    }

    private void StartPointing()
    {
        isPointing = true;
        if (held == null) rayLine.enabled = true;
    }

    private void StopPointing()
    {
        isPointing = false;

        if (held != null && !held.StaysInHand)
        {
            Release();
        }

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