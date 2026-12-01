using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class PaddleHitter : MonoBehaviour
{
    [SerializeField] private float bounciness = 0.8f;
    [SerializeField, Range(0f, 1f)] private float bounceAmount = 1f;
    [SerializeField] private float maxBallSpeed = 12f;
    [SerializeField] private float hitCooldown = 0.1f;

    [Header("Haptics")]
    [SerializeField] private float minHapticStrength = 0.2f;
    [SerializeField] private float maxHapticStrength = 0.8f;
    [SerializeField] private float hapticDuration = 0.05f;

    [Header("Stretched Hit Zone")]
    [SerializeField] private Rigidbody ball;
    [SerializeField] private string ballTag = "Ball";
    [SerializeField] private float ballSpeedAllowance = 6f;
    [SerializeField] private float stretchSafety = 1.5f;
    [SerializeField] private float maxStretch = 0.3f;
    [SerializeField] private float faceLockDistance = 0.35f;
    [SerializeField] private float ballRadius = 0.02f;

    [Header("Sound")]
    [SerializeField, Range(0f, 1f)] private float minHitVolume = 0.4f;

    private GrabbableObject paddle;
    private BoxCollider box;
    private Vector3 baseCenter;
    private Vector3 baseSize;
    private float hitSide = 1f;
    private float stretch;

    private readonly VelocityTracker tracker = new VelocityTracker(4);
    private float lastHitTime = -1f;

    public float HitSide => hitSide;

    private void Awake()
    {
        paddle = GetComponentInParent<GrabbableObject>();
        box = GetComponent<BoxCollider>();
        baseCenter = box.center;
        baseSize = box.size;
    }

    private void Start()
    {
        if (ball == null && !string.IsNullOrEmpty(ballTag))
        {
            GameObject found = GameObject.FindWithTag(ballTag);
            if (found != null) ball = found.GetComponent<Rigidbody>();
        }
    }

    private void FixedUpdate()
    {
        tracker.Track(transform.position, Time.fixedDeltaTime);

        UpdateHitSide();
        UpdateStretch();
    }

    private void UpdateHitSide()
    {
        if (ball == null) return;

        Vector3 offset = ball.position - transform.position;
        float signedDistance = Vector3.Dot(offset, transform.forward);
        bool nearPaddle = offset.magnitude < faceLockDistance;

        if (!nearPaddle && Mathf.Abs(signedDistance) > 0.001f)
            hitSide = Mathf.Sign(signedDistance);
    }

    private void UpdateStretch()
    {
        float target = 0f;

        if (paddle == null || paddle.IsHeld)
        {
            Vector3 face = transform.forward * hitSide;
            float swingTowardBall = Mathf.Max(0f, Vector3.Dot(tracker.GetVelocity(), face));
            target = Mathf.Min(maxStretch, (swingTowardBall + ballSpeedAllowance) * Time.fixedDeltaTime * stretchSafety);
        }

        stretch = target;

        float scale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.z));
        float localStretch = stretch / scale;

        Vector3 size = baseSize;
        size.z = baseSize.z + localStretch;
        Vector3 center = baseCenter;
        center.z = baseCenter.z - hitSide * localStretch * 0.5f;

        box.size = size;
        box.center = center;
    }

    private void OnTriggerEnter(Collider other) => TryHit(other);

    private void OnTriggerStay(Collider other) => TryHit(other);

    private void TryHit(Collider other)
    {
        if (!other.CompareTag(ballTag)) return;
        if (Time.time - lastHitTime < hitCooldown) return;

        Rigidbody hitBall = other.attachedRigidbody;
        if (hitBall == null) return;

        Vector3 paddleVelocity = tracker.GetVelocity();
        Vector3 normal = transform.forward * hitSide;

        Vector3 relative = hitBall.linearVelocity - paddleVelocity;
        float into = Vector3.Dot(relative, normal);
        if (into >= 0f) return;

        float faceOffset = baseSize.z * Mathf.Abs(transform.lossyScale.z) * 0.5f + ballRadius;
        float signedDistance = Vector3.Dot(hitBall.position - transform.position, normal);
        if (signedDistance < faceOffset)
        {
            Vector3 corrected = hitBall.position + normal * (faceOffset - signedDistance);
            hitBall.position = corrected;
            hitBall.transform.position = corrected;
        }

        Vector3 bounced = relative - (1f + bounciness) * into * normal;
        Vector3 newVelocity = bounced * bounceAmount + paddleVelocity;

        hitBall.linearVelocity = Vector3.ClampMagnitude(newVelocity, maxBallSpeed);
        hitBall.angularVelocity = Vector3.zero;

        lastHitTime = Time.time;
        if (AudioManager.Instance != null)
        {
            float loudness = Mathf.Clamp01(hitBall.linearVelocity.magnitude / maxBallSpeed);
            AudioManager.Instance.PlayOneShot(SoundID.PlayerPaddleHit, Mathf.Lerp(minHitVolume, 1f, loudness));
        }

        if (paddle != null && paddle.Holder != null)
        {
            float hitStrength = Mathf.Clamp01(hitBall.linearVelocity.magnitude / maxBallSpeed);
            float amplitude = Mathf.Lerp(minHapticStrength, maxHapticStrength, hitStrength);

            paddle.Holder.SendHaptic(amplitude, hapticDuration);
        }
    }

    private void OnDrawGizmosSelected()
    {
        BoxCollider b = box != null ? box : GetComponent<BoxCollider>();
        if (b == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.35f);
        Gizmos.DrawCube(b.center, b.size);
        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(Vector3.zero, Vector3.forward * hitSide * 0.2f / Mathf.Max(0.0001f, transform.lossyScale.z));
    }
}
