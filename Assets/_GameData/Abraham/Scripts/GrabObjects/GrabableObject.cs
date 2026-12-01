using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(Rigidbody))]
public class GrabbableObject : MonoBehaviour, IGrabbable
{
    [SerializeField] protected bool snapToHand = false;
    [SerializeField] protected Pose holdOffsetLeft = Pose.identity;
    [SerializeField] protected Pose holdOffsetRight = Pose.identity;
    [SerializeField] protected float flyToHandTime = 0.15f;

    [Header("Highlight")]
    [SerializeField] private List<Renderer> highlightRenderers = new List<Renderer>();
    [SerializeField] private Color hoverColor = new Color(0.1f, 0.45f, 1f);
    [SerializeField] private float emissionIntensity = 2.5f;
    [SerializeField] private bool staysInHand = false;

    [Header("Haptics")]
    [SerializeField] private float grabHapticStrength = 0.3f;
    [SerializeField] private float grabHapticDuration = 0.05f;
    [SerializeField] private float throwHapticStrength = 0.4f;
    [SerializeField] private float throwHapticFullSpeed = 4f;

    public bool StaysInHand => staysInHand;
    public HandInteractor LastHolder => lastHolder;

    private HandInteractor lastHolder;

    private Highlighter highlighter;
    private int hoverCount;

    public event System.Action Grabbed;
    public event System.Action<Vector3> Released;

    public bool IsHeld => holder != null;
    public HandInteractor Holder => holder;
    protected Rigidbody rb;

    private HandInteractor holder;
    private Vector3 localPosition;
    private Quaternion localRotation;

    private Vector3 grabStartPosition;
    private Quaternion grabStartRotation;
    private float grabTimer;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        if (highlightRenderers.Count == 0)
            highlightRenderers.AddRange(GetComponentsInChildren<Renderer>());

        highlighter = new Highlighter(highlightRenderers, hoverColor, emissionIntensity);
    }

    protected virtual void OnDestroy()
    {
        highlighter?.Dispose();
    }

    public virtual void OnHoverEnter(HandInteractor hand)
    {
        hoverCount++;
        if (hoverCount == 1 && highlighter != null)
            highlighter.HighlightOn();
    }

    public virtual void OnHoverExit(HandInteractor hand)
    {
        hoverCount = Mathf.Max(0, hoverCount - 1);
        if (hoverCount == 0 && highlighter != null)
            highlighter.HighlightOff();
    }
    public virtual void OnGrab(HandInteractor hand)
    {
        holder = hand;
        lastHolder = hand;
        if (grabHapticStrength > 0f)
            hand.SendHaptic(grabHapticStrength, grabHapticDuration);
        rb.isKinematic = true;
        rb.detectCollisions = false;
        if (snapToHand)
        {
            Pose offset = hand.Hand == Hand.Left ? holdOffsetLeft : holdOffsetRight;
            localPosition = offset.position;
            localRotation = offset.rotation;
        }
        else
        {
            localPosition = Vector3.zero;
            localRotation = Quaternion.Inverse(hand.transform.rotation) * transform.rotation;
        }

        grabStartPosition = transform.position;
        grabStartRotation = transform.rotation;
        grabTimer = 0f;
        Grabbed?.Invoke();
    }

    public virtual void OnRelease(Vector3 velocity)
    {
        if (holder != null && throwHapticStrength > 0f)
        {
            float speed = Mathf.Clamp01(velocity.magnitude / Mathf.Max(0.01f, throwHapticFullSpeed));
            if (speed > 0.2f)
                holder.SendHaptic(throwHapticStrength * speed, 0.04f);
        }

        holder = null;
        rb.isKinematic = false;
        rb.detectCollisions = true;
        rb.linearVelocity = velocity;
        Released?.Invoke(velocity);
    }


    public void ForceRelease()
    {
        if (holder != null)
            holder.ForceRelease();
    }

    protected virtual void FixedUpdate()
    {
        if (holder == null) return;

        Transform hand = holder.transform;
        Vector3 targetPosition = hand.TransformPoint(localPosition);
        Quaternion targetRotation = hand.rotation * localRotation;

        grabTimer += Time.fixedDeltaTime;
        float t = flyToHandTime > 0f ? Mathf.Clamp01(grabTimer / flyToHandTime) : 1f;

        rb.MovePosition(Vector3.Lerp(grabStartPosition, targetPosition, t));
        rb.MoveRotation(Quaternion.Slerp(grabStartRotation, targetRotation, t));
    }
}