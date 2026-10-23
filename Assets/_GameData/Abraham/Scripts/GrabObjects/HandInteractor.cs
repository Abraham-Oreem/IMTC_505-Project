using UnityEngine;

public enum Hand { Left, Right }

public class HandInteractor : MonoBehaviour
{
    [SerializeField] private Hand hand;
    [SerializeField] private Transform playSpace;      
    [SerializeField] private float grabRadius = 0.1f;
    [SerializeField] private LayerMask grabLayers = ~0;
    [SerializeField] private int velocityFrames = 6;
    [SerializeField] private float throwMultiplier = 1f;
    [SerializeField] private float maxThrowVelocity = 20f;

    public Hand Hand => hand;

    private IGrabbable held;
    private VelocityTracker tracker;

    private void Awake()
    {
        tracker = new VelocityTracker(velocityFrames);
    }

    private void Start()
    {
        InputManager input = GameManager.Instance.VRInput;

        if (hand == Hand.Right)
        {
            input.RightTriggerPressed += TryGrab;
            input.RightTriggerReleased += Release;
        }
        else
        {
            input.LeftTriggerPressed += TryGrab;
            input.LeftTriggerReleased += Release;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance == null) return;
        InputManager input = GameManager.Instance.VRInput;

        if (hand == Hand.Right)
        {
            input.RightTriggerPressed -= TryGrab;
            input.RightTriggerReleased -= Release;
        }
        else
        {
            input.LeftTriggerPressed -= TryGrab;
            input.LeftTriggerReleased -= Release;
        }
    }

    private void Update()
    {
        Vector3 localPosition = playSpace.InverseTransformPoint(transform.position);
        tracker.Track(localPosition, Time.deltaTime);
    }

    private void TryGrab()
    {
        if (held != null) return;

        Collider[] hits = Physics.OverlapSphere(transform.position, grabRadius,
                                                grabLayers, QueryTriggerInteraction.Ignore);

        IGrabbable nearest = null;
        float nearestDistance = float.MaxValue;

        foreach (Collider hit in hits)
        {
            IGrabbable grabbable = hit.GetComponentInParent<IGrabbable>();
            if (grabbable == null) continue;

            float distance = Vector3.Distance(transform.position, hit.ClosestPoint(transform.position));
            if (distance < nearestDistance)
            {
                nearest = grabbable;
                nearestDistance = distance;
            }
        }

        if (nearest != null)
        {
            held = nearest;
            held.OnGrab(this);
        }
    }

    private void Release()
    {
        if (held == null) return;

        Vector3 velocity = playSpace.TransformDirection(tracker.GetVelocity());
        velocity = Vector3.ClampMagnitude(velocity * throwMultiplier, maxThrowVelocity);

        held.OnRelease(velocity);
        held = null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, grabRadius);
    }
}