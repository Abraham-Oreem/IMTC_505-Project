using UnityEngine;

public class PanelMover : MonoBehaviour
{
    [Header("Drag")]
    [Tooltip("Higher = snappier follow, lower = smoother.")]
    [SerializeField] private float followSharpness = 18f;
    [SerializeField] private float minDistance = 0.3f;

    [Header("Face Player While Held")]
    [SerializeField] private bool faceHeadWhileHeld = true;
    [Tooltip("Only turn left/right, never tilt up/down.")]
    [SerializeField] private bool keepUpright = false;
    [SerializeField] private float turnSharpness = 10f;

    [Header("Scale (thumbstick Y while gripping)")]
    [SerializeField] private float scaleSpeed = 1.2f;
    [SerializeField] private float stickDeadzone = 0.15f;
    [SerializeField] private float minScaleFactor = 0.4f;
    [SerializeField] private float maxScaleFactor = 2.5f;

    public bool IsHeld => holder != null;
    public bool IsHovered => hoverCount > 0;

    private HandInteractor holder;
    private int hoverCount;
    private Vector3 grabLocalPoint;
    private float grabDistance;
    private PlayerLocomotion locomotion;
    private Transform head;

    private Vector3 originalLocalPosition;
    private Quaternion originalLocalRotation;
    private Vector3 originalLocalScale;

    private void Awake()
    {
        originalLocalPosition = transform.localPosition;
        originalLocalRotation = transform.localRotation;
        originalLocalScale = transform.localScale;
    }

    public void HoverEnter() => hoverCount++;
    public void HoverExit() => hoverCount = Mathf.Max(0, hoverCount - 1);

    public void BeginDrag(HandInteractor hand, Vector3 grabPoint)
    {
        holder = hand;
        grabLocalPoint = transform.InverseTransformPoint(grabPoint);
        grabDistance = Mathf.Max(minDistance, Vector3.Distance(hand.RayOrigin.position, grabPoint));

        if (head == null && Camera.main != null) head = Camera.main.transform;
        if (locomotion == null) locomotion = FindFirstObjectByType<PlayerLocomotion>();
        if (locomotion != null) locomotion.BlockStickInput();
    }

    public void EndDrag()
    {
        if (holder == null) return;
        holder.ClearHeldRay();
        holder = null;
        if (locomotion != null) locomotion.UnblockStickInput();
    }

    public void ReleaseHolder()
    {
        if (holder != null) holder.ForceRelease();
        EndDrag();
    }

    public void ResetToOriginal()
    {
        ReleaseHolder();
        hoverCount = 0;
        transform.localPosition = originalLocalPosition;
        transform.localRotation = originalLocalRotation;
        transform.localScale = originalLocalScale;
    }

    private void LateUpdate()
    {
        if (holder == null) return;

        Vector3 rayPoint = holder.RayOrigin.position + holder.RayDirection * grabDistance;

        InputManager input = GameManager.Instance.VRInput;
        float y = holder.Hand == Hand.Right ? input.RightJoystick.y : input.LeftJoystick.y;
        if (Mathf.Abs(y) > stickDeadzone)
        {
            float ratio = transform.localScale.x / originalLocalScale.x * Mathf.Exp(y * scaleSpeed * Time.deltaTime);
            transform.localScale = originalLocalScale * Mathf.Clamp(ratio, minScaleFactor, maxScaleFactor);
        }

        if (faceHeadWhileHeld && head != null)
        {
            Vector3 look = transform.position - head.position;
            if (keepUpright) look.y = 0f;
            if (look.sqrMagnitude > 0.0001f)
            {
                Quaternion wantedRot = Quaternion.LookRotation(look.normalized, Vector3.up);
                float r = 1f - Mathf.Exp(-turnSharpness * Time.deltaTime);
                transform.rotation = Quaternion.Slerp(transform.rotation, wantedRot, r);
            }
        }

        Vector3 grabOffset = transform.TransformPoint(grabLocalPoint) - transform.position;
        Vector3 wantedPos = rayPoint - grabOffset;
        float k = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, wantedPos, k);

        holder.DrawHeldRay(transform.TransformPoint(grabLocalPoint));
    }
}
