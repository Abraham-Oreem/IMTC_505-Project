using System;
using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

public class PlayerLocomotion : MonoBehaviour, ITunnelingVignetteProvider
{
    [Header("References")]
    [SerializeField] private Transform head;
    [SerializeField] private Transform rightController;
    [SerializeField] private LineRenderer teleportLine;
    [SerializeField] private TunnelingVignetteController vignetteController;

    [Header("Vignette Settings")]
    [SerializeField] private VignetteParameters vignetteSettings = new VignetteParameters();

    [Header("Snap Turn")]
    [SerializeField] private float turnAngle = 20f;
    [SerializeField] private float turnThreshold = 0.7f;
    [SerializeField] private float resetThreshold = 0.3f;

    [Header("Teleport")]
    [SerializeField] private float aimThreshold = 0.7f;
    [SerializeField] private float arcSpeed = 8f;
    [SerializeField] private int arcSegments = 30;
    [SerializeField] private float segmentTime = 0.05f;
    [SerializeField] private LayerMask teleportLayers = ~0;
    [Tooltip("Solid things the arc cannot pass through or land on. Nothing = no blocking.")]
    [SerializeField] private LayerMask obstacleLayers = 0;
    [Tooltip("Free space needed around the landing point.")]
    [SerializeField] private float landingClearance = 0.2f;
    [SerializeField] private float maxSlopeAngle = 30f;
    [SerializeField] private Color validColor = Color.green;
    [SerializeField] private Color invalidColor = Color.red;

    [Header("Teleport Target")]
    [SerializeField] private LineRenderer targetRing;
    [SerializeField] private float ringRadius = 0.3f;
    [SerializeField] private float ringWidth = 0.03f;
    [SerializeField] private int ringSegments = 48;
    [SerializeField] private float ringSurfaceOffset = 0.02f;
    [SerializeField] private float ringPulseAmount = 0.08f;
    [SerializeField] private float ringPulseSpeed = 4f;
    public VignetteParameters vignetteParameters => vignetteSettings;

    private bool turnReady = true;
    private bool isAiming = false;
    private bool hasValidTarget = false;
    private Vector3 teleportTarget;
    private bool isBusy = false;
    private Vector3[] arcPoints;

    private bool canTeleport = true;
    private bool canTurn = true;

    public bool IsTeleportRayVisible => teleportLine != null && teleportLine.enabled;

    private void Start()
    {
        arcPoints = new Vector3[arcSegments + 1];
        teleportLine.enabled = false;
        BuildRing();
    }

    private void BuildRing()
    {
        if (targetRing == null) return;

        targetRing.useWorldSpace = false;
        targetRing.loop = true;
        targetRing.positionCount = ringSegments;
        targetRing.startWidth = ringWidth;
        targetRing.endWidth = ringWidth;
        targetRing.alignment = LineAlignment.TransformZ;

        for (int i = 0; i < ringSegments; i++)
        {
            float angle = i * Mathf.PI * 2f / ringSegments;
            targetRing.SetPosition(i, new Vector3(Mathf.Cos(angle) * ringRadius, Mathf.Sin(angle) * ringRadius, 0f));
        }

        targetRing.enabled = false;
    }

    private void ShowRing(Vector3 point, Vector3 normal, Color color)
    {
        if (targetRing == null) return;

        Transform ring = targetRing.transform;
        ring.SetPositionAndRotation(point + normal * ringSurfaceOffset, Quaternion.LookRotation(normal));
        float pulse = 1f + Mathf.Sin(Time.time * ringPulseSpeed) * ringPulseAmount;
        ring.localScale = Vector3.one * pulse;

        targetRing.startColor = color;
        targetRing.endColor = color;
        targetRing.enabled = true;
    }

    private void HideRing()
    {
        if (targetRing != null) targetRing.enabled = false;
    }

    public void LockPlayerAt(Vector3 position, bool allowSnapTurn, bool useVignette = true)
    {
        CancelCurrentAction();

        canTeleport = false;
        canTurn = allowSnapTurn;

        if (useVignette)
            StartCoroutine(MoveWithVignette(() => TeleportTo(position)));
        else
            TeleportTo(position);
    }

    public void EnableMovement()
    {
        canTeleport = true;
        canTurn = true;
    }

    public void SetCanTurn(bool allowed)
    {
        canTurn = allowed;
    }

    public void SetCanTeleport(bool allowed)
    {
        if (!allowed)
        {
            isAiming = false;
            hasValidTarget = false;
            teleportLine.enabled = false;
            HideRing();
        }
        canTeleport = allowed;
    }

    public void DisableMovement()
    {
        CancelCurrentAction();
        canTeleport = false;
        canTurn = false;
    }

    public void ShowVignette()
    {
        if (vignetteController != null)
            vignetteController.BeginTunnelingVignette(this);
    }

    public void HideVignette()
    {
        if (vignetteController != null)
            vignetteController.EndTunnelingVignette(this);
    }

    private void CancelCurrentAction()
    {
        if (isBusy)
        {
            StopAllCoroutines();

            if (vignetteController != null)
                vignetteController.EndTunnelingVignette(this);

            isBusy = false;
        }

        isAiming = false;
        hasValidTarget = false;
        teleportLine.enabled = false;
        HideRing();
    }

    private int stickBlockers;

    public void BlockStickInput()
    {
        stickBlockers++;
        if (!isBusy)
        {
            isAiming = false;
            hasValidTarget = false;
            teleportLine.enabled = false;
            HideRing();
        }
    }

    public void UnblockStickInput()
    {
        stickBlockers = Mathf.Max(0, stickBlockers - 1);
        waitForSticksCentered = true;
    }

    private bool waitForSticksCentered;

    private void Update()
    {
        if (isBusy) return;
        if (stickBlockers > 0) return;

        Vector2 stick = GameManager.Instance.VRInput.RightJoystick;
        Vector2 stickRight = GameManager.Instance.VRInput.LeftJoystick;

        if (waitForSticksCentered)
        {
            if (stick.magnitude > resetThreshold || stickRight.magnitude > resetThreshold) return;
            waitForSticksCentered = false;
        }

        if (canTeleport)
            HandleTeleport(stick);

        if (canTurn && !isAiming)
            HandleSnapTurn(stickRight);
    }

    private IEnumerator MoveWithVignette(Action move)
    {
        isBusy = true;

        if (vignetteController != null)
        {
            vignetteController.BeginTunnelingVignette(this);

            yield return new WaitForSecondsRealtime(vignetteSettings.easeInTime);
        }

        move();

        if (vignetteController != null)
        {
            vignetteController.EndTunnelingVignette(this);
        }

        isBusy = false;
    }


    private void HandleSnapTurn(Vector2 stick)
    {
        if (turnReady)
        {
            if (stick.x > turnThreshold)
            {
                turnReady = false;
                StartCoroutine(MoveWithVignette(() =>
                    transform.RotateAround(head.position, Vector3.up, turnAngle)));
            }
            else if (stick.x < -turnThreshold)
            {
                turnReady = false;
                StartCoroutine(MoveWithVignette(() =>
                    transform.RotateAround(head.position, Vector3.up, -turnAngle)));
            }
        }
        else if (Mathf.Abs(stick.x) < resetThreshold)
        {
            turnReady = true;
        }
    }


    private void HandleTeleport(Vector2 stick)
    {
        if (!isAiming)
        {
            if (stick.y > aimThreshold) isAiming = true;
            else return;
        }

        if (stick.magnitude < resetThreshold)
        {
            isAiming = false;
            teleportLine.enabled = false;
            HideRing();

            if (hasValidTarget)
            {
                Vector3 target = teleportTarget;
                StartCoroutine(MoveWithVignette(() => TeleportTo(target)));
            }
            return;
        }

        UpdateArc();
    }

    private void TeleportTo(Vector3 target)
    {
        Vector3 headOffset = head.position - transform.position;
        headOffset.y = 0f;
        transform.position = target - headOffset;
    }

    private bool HasLandingSpace(Vector3 point)
    {
        if (obstacleLayers == 0) return true;

        // Starts above ankle height so kerbs and floor plates do not count as obstacles.
        return !Physics.CheckCapsule(point + Vector3.up * (0.35f + landingClearance),
                                     point + Vector3.up * 1.6f,
                                     landingClearance, obstacleLayers, QueryTriggerInteraction.Ignore);
    }

    private void UpdateArc()
    {
        Vector3 position = rightController.position;
        Vector3 velocity = -rightController.forward * arcSpeed;

        arcPoints[0] = position;
        int pointCount = 1;
        hasValidTarget = false;
        bool hitSomething = false;
        Vector3 hitPoint = Vector3.zero;
        Vector3 hitNormal = Vector3.up;

        // Pushing the hand through a wall must not let the arc start on the other side.
        bool handBlocked = obstacleLayers != 0 &&
                           Physics.Linecast(head.position, position,
                                            obstacleLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < arcSegments && !handBlocked; i++)
        {
            Vector3 nextPosition = position + velocity * segmentTime;
            velocity += Physics.gravity * segmentTime;

            if (Physics.Linecast(position, nextPosition, out RaycastHit hit,
                                 teleportLayers | obstacleLayers, QueryTriggerInteraction.Ignore))
            {
                arcPoints[pointCount++] = hit.point;
                hitSomething = true;
                hitPoint = hit.point;
                hitNormal = hit.normal;

                bool hitObstacle = (obstacleLayers & (1 << hit.collider.gameObject.layer)) != 0;

                if (!hitObstacle && Vector3.Angle(hit.normal, Vector3.up) <= maxSlopeAngle &&
                    HasLandingSpace(hit.point))
                {
                    hasValidTarget = true;
                    teleportTarget = hit.point;
                }
                break;
            }

            arcPoints[pointCount++] = nextPosition;
            position = nextPosition;
        }

        teleportLine.enabled = true;
        teleportLine.positionCount = pointCount;
        for (int i = 0; i < pointCount; i++)
        {
            teleportLine.SetPosition(i, arcPoints[i]);
        }

        Color c = hasValidTarget ? validColor : invalidColor;
        teleportLine.startColor = c;
        teleportLine.endColor = c;

        if (hitSomething) ShowRing(hitPoint, hitNormal, c);
        else HideRing();
    }
}