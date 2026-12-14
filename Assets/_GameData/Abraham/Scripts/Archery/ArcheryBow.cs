using System;
using UnityEngine;

public class ArcheryBow : GrabbableObject
{
    [Header("Hands")]
    [SerializeField] private HandInteractor leftHand;
    [SerializeField] private HandInteractor rightHand;
    [SerializeField] private Vector3 aimOffsetEuler = new Vector3(50f, 0f, 0f);

    [Header("String")]
    [SerializeField] private Transform stringTop;
    [SerializeField] private Transform stringBottom;
    [SerializeField] private Transform nockRest;
    [SerializeField] private LineRenderer stringLine;
    [SerializeField] private float stringWidth = 0.004f;

    [Header("Arrow")]
    [SerializeField] private Transform nockedArrow;
    [SerializeField] private ArcheryArrow arrowPrefab;
    [SerializeField] private float grabStringDistance = 0.3f;
    [SerializeField] private float maxDraw = 0.6f;
    [SerializeField] private float minShotDraw = 0.08f;
    [SerializeField] private float minSpeed = 10f;
    [SerializeField] private float maxSpeed = 34f;
    [SerializeField] private float reloadTime = 0.5f;

    [Header("Return")]
    [SerializeField] private float groundReturnTime = 5f;

    private float droppedTimer;

    public event Action<ArcheryArrow> ArrowShot;

    public bool IsDrawing => drawing;

    private HandInteractor stringHand;
    private bool drawing;
    private float draw;
    private float reloadTimer;
    private float lastHapticDraw;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private bool subscribed;

    protected override void Awake()
    {
        base.Awake();

        startPosition = transform.position;
        startRotation = transform.rotation;

        if (stringLine != null)
        {
            stringLine.useWorldSpace = false;
            stringLine.positionCount = 3;
            stringLine.startWidth = stringWidth;
            stringLine.endWidth = stringWidth;
        }

        UpdateString();
    }

    private void Start()
    {
        if (GameManager.Instance == null) return;

        InputManager input = GameManager.Instance.VRInput;
        input.RightGripPressed += OnRightGripPressed;
        input.RightGripReleased += OnRightGripReleased;
        input.LeftGripPressed += OnLeftGripPressed;
        input.LeftGripReleased += OnLeftGripReleased;
        subscribed = true;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (!subscribed || GameManager.Instance == null) return;

        InputManager input = GameManager.Instance.VRInput;
        input.RightGripPressed -= OnRightGripPressed;
        input.RightGripReleased -= OnRightGripReleased;
        input.LeftGripPressed -= OnLeftGripPressed;
        input.LeftGripReleased -= OnLeftGripReleased;
    }

    private void OnRightGripPressed() => TryStartDraw(rightHand);
    private void OnRightGripReleased() => TryLoose(rightHand);
    private void OnLeftGripPressed() => TryStartDraw(leftHand);
    private void OnLeftGripReleased() => TryLoose(leftHand);

    public override void OnGrab(HandInteractor hand)
    {
        base.OnGrab(hand);
        PlaySound(SoundID.Grab);
    }

    public override void OnRelease(Vector3 velocity)
    {
        CancelDraw();
        base.OnRelease(velocity);
    }

    private void TryStartDraw(HandInteractor hand)
    {
        if (!IsHeld || hand == null || hand == Holder || hand.IsHoldingSomething) return;
        if (drawing || reloadTimer > 0f) return;
        if (nockRest == null) return;
        if (Vector3.Distance(hand.transform.position, nockRest.position) > grabStringDistance) return;

        stringHand = hand;
        drawing = true;
        draw = 0f;
        lastHapticDraw = 0f;

        hand.SendHaptic(0.3f, 0.05f);
        PlaySound(SoundID.BowDraw);
    }

    private void TryLoose(HandInteractor hand)
    {
        if (!drawing || hand != stringHand) return;

        if (draw >= minShotDraw)
            Shoot();

        CancelDraw();
    }

    private void CancelDraw()
    {
        if (drawing && AudioManager.Instance != null)
            AudioManager.Instance.StopSound(SoundID.BowDraw);

        drawing = false;
        draw = 0f;
        stringHand = null;
        UpdateString();
    }

    private void Update()
    {
        if (reloadTimer > 0f)
            reloadTimer -= Time.deltaTime;

        if (drawing)
        {
            if (!IsHeld || stringHand == null)
            {
                CancelDraw();
            }
            else
            {
                float rest = nockRest != null ? -nockRest.localPosition.z : 0.11f;
                float pull = Vector3.Distance(Holder.transform.position, stringHand.transform.position) - rest;
                draw = Mathf.Clamp(pull, 0f, maxDraw);

                if (Mathf.Abs(draw - lastHapticDraw) >= 0.05f)
                {
                    lastHapticDraw = draw;
                    stringHand.SendHaptic(Mathf.Lerp(0.1f, 0.5f, draw / maxDraw), 0.02f);
                }
            }
        }

        if (nockedArrow != null)
        {
            bool show = IsHeld && reloadTimer <= 0f;
            if (nockedArrow.gameObject.activeSelf != show)
                nockedArrow.gameObject.SetActive(show);
        }

        UpdateString();
        UpdateDroppedReturn();
    }

    private void UpdateDroppedReturn()
    {
        bool awayFromRack = (transform.position - startPosition).sqrMagnitude > 0.01f;
        bool resting = rb == null || rb.isKinematic || rb.linearVelocity.sqrMagnitude < 0.04f;

        if (IsHeld || !awayFromRack || !resting)
        {
            droppedTimer = 0f;
            return;
        }

        droppedTimer += Time.deltaTime;
        if (droppedTimer < groundReturnTime) return;

        droppedTimer = 0f;
        PlaySound(SoundID.ItemReturn);
        ReturnToRack();
    }

    protected override void FixedUpdate()
    {
        if (drawing && Holder != null && stringHand != null)
        {
            Transform bowHand = Holder.transform;
            Vector3 aim = bowHand.position - stringHand.transform.position;

            if (aim.sqrMagnitude > 0.0001f)
            {
                Pose offset = Holder.Hand == Hand.Left ? holdOffsetLeft : holdOffsetRight;
                Quaternion handAim = bowHand.rotation * Quaternion.Euler(aimOffsetEuler);
                rb.MovePosition(bowHand.TransformPoint(offset.position));
                rb.MoveRotation(Quaternion.LookRotation(aim.normalized, handAim * Vector3.up));
                return;
            }
        }

        base.FixedUpdate();
    }

    private void UpdateString()
    {
        Vector3 nock = CurrentNockLocal();

        if (nockedArrow != null)
        {
            nockedArrow.localPosition = nock;
            nockedArrow.localRotation = Quaternion.identity;
        }

        if (stringLine == null || stringTop == null || stringBottom == null) return;

        stringLine.SetPosition(0, transform.InverseTransformPoint(stringTop.position));
        stringLine.SetPosition(1, nock);
        stringLine.SetPosition(2, transform.InverseTransformPoint(stringBottom.position));
    }

    private Vector3 CurrentNockLocal()
    {
        Vector3 rest = nockRest != null ? transform.InverseTransformPoint(nockRest.position) : new Vector3(0f, 0f, -0.11f);
        return rest + Vector3.back * draw;
    }

    private void Shoot()
    {
        if (arrowPrefab == null || nockedArrow == null) return;

        float power = Mathf.InverseLerp(minShotDraw, maxDraw, draw);
        Vector3 velocity = nockedArrow.forward * Mathf.Lerp(minSpeed, maxSpeed, power);

        ArcheryArrow arrow = Instantiate(arrowPrefab, nockedArrow.position, nockedArrow.rotation);
        arrow.Launch(velocity, transform);

        reloadTimer = reloadTime;
        nockedArrow.gameObject.SetActive(false);

        if (stringHand != null) stringHand.SendHaptic(0.8f, 0.08f);
        if (Holder != null) Holder.SendHaptic(0.6f, 0.06f);
        PlaySound(SoundID.BowRelease);
        PlaySound(SoundID.ArrowFlight);

        ArrowShot?.Invoke(arrow);
    }

    private static void PlaySound(SoundID id)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(id);
    }

    public void ReturnToRack()
    {
        CancelDraw();
        ForceRelease();

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = startPosition;
        rb.rotation = startRotation;
        transform.SetPositionAndRotation(startPosition, startRotation);
    }
}
