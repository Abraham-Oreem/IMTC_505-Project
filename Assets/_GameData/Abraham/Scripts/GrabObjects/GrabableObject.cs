using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class GrabbableObject : MonoBehaviour, IGrabbable
{
    [SerializeField] protected bool snapToHand = false;
    [SerializeField] protected Pose holdOffsetLeft = Pose.identity;
    [SerializeField] protected Pose holdOffsetRight = Pose.identity;
    [SerializeField] protected float flyToHandTime = 0.15f;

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
    }

    public virtual void OnGrab(HandInteractor hand)
    {
        holder = hand;
        rb.isKinematic = true;

        if (snapToHand)
        {
            Pose offset = hand.Hand == Hand.Left ? holdOffsetLeft : holdOffsetRight;
            localPosition = offset.position;
            localRotation = offset.rotation;
        }
        else
        {
            localPosition = hand.transform.InverseTransformPoint(transform.position);
            localRotation = Quaternion.Inverse(hand.transform.rotation) * transform.rotation;
        }

        grabStartPosition = transform.position;
        grabStartRotation = transform.rotation;
        grabTimer = 0f;
    }

    public virtual void OnRelease(Vector3 velocity)
    {
        holder = null;
        rb.isKinematic = false;
        rb.linearVelocity = velocity;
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