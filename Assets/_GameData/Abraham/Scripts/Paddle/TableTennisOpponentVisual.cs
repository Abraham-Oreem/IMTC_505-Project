using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class TableTennisOpponentVisual : MonoBehaviour
{
    private const int SwingLayer = 1;
    private const float SimulationStep = 0.005f;
    private const float MaxPredictionTime = 1.5f;

    private static readonly int ForehandState = Animator.StringToHash("Forehand");
    private static readonly int BackhandState = Animator.StringToHash("Backhand");
    private static readonly int SwingSpeedParameter = Animator.StringToHash("SwingSpeed");

    [Header("References")]
    [SerializeField] private TableTennisAI ai;
    [SerializeField] private ClubBase club;
    [SerializeField] private Rigidbody ball;
    [SerializeField] private Collider hitZone;
    [SerializeField] private Collider table;
    [SerializeField] private Transform servePoint;
    [SerializeField] private Transform batFace;

    [Header("Movement")]
    [SerializeField] private float maxSideStep = 0.75f;
    [SerializeField] private float sideSpeed = 3.5f;
    [SerializeField] private float forehandBodyOffset = 0.22f;
    [SerializeField] private float backhandBodyOffset = -0.02f;
    [SerializeField] private float stepIn = 0.1f;
    [SerializeField, Range(0f, 1f)] private float bodyLean = 0.4f;

    [Header("Swing")]
    [SerializeField] private float forehandContactTime = 0.533f;
    [SerializeField] private float backhandContactTime = 0.367f;
    [SerializeField] private float minSwingSpeed = 0.6f;
    [SerializeField] private float maxSwingSpeed = 1.8f;
    [SerializeField] private float crossFade = 0.06f;

    [Header("Arm")]
    [SerializeField] private float reachTime = 0.2f;
    [SerializeField] private float releaseTime = 0.25f;
    [SerializeField, Range(0f, 1f)] private float readyWeight = 0.8f;
    [SerializeField] private float batTilt = 12f;
    [SerializeField] private float backhandTwist = 35f;

    [Header("Stance")]
    [SerializeField] private float stanceCrouch = 0.1f;
    [SerializeField] private float maxExtraCrouch = 0.2f;
    [SerializeField] private float comfortableHeight = 1.15f;
    [SerializeField] private float crouchSpeed = 1.5f;
    [SerializeField] private float stanceSpeed = 0.35f;

    [Header("Head")]
    [SerializeField] private float maxLookAngle = 75f;
    [SerializeField] private float lookSpeed = 16f;
    [SerializeField, Range(0f, 1f)] private float neckShare = 0.4f;

    [Header("Grip (base, middle, tip joint angles)")]
    [SerializeField] private Vector3 fingerCurl = new Vector3(60f, 75f, 45f);
    [SerializeField] private Vector3 thumbCurl = new Vector3(15f, 25f, 25f);

    [Header("Ball")]
    [SerializeField] private float tableBounce = 0.85f;
    [SerializeField] private float minIncomingSpeed = 0.5f;

    private Animator animator;
    private GrabbableObject ballGrab;
    private Transform chest;
    private Transform upperArm;
    private Transform lowerArm;
    private Transform hand;
    private Transform neck;
    private Transform head;

    private readonly List<Transform> gripBones = new List<Transform>();
    private readonly List<Quaternion> gripRotations = new List<Quaternion>();
    private Quaternion headOffset;
    private Quaternion lookRotation;

    private Vector3 homePosition;
    private Vector3 towardPlayer;
    private float sideOffset;

    private bool hasContact;
    private Vector3 contactPoint;
    private float contactTime;

    private bool swinging;
    private bool swingIsForehand = true;
    private float swingClock;
    private float swingContact;
    private float serveSwingDelay = -1f;

    private float armWeight;
    private float crouch;
    private Collider clubTrigger;
    private Collider playerCollider;
    private Vector3 aimPoint;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        if (chest == null) chest = animator.GetBoneTransform(HumanBodyBones.Spine);
        upperArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        lowerArm = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);

        homePosition = transform.position;
        towardPlayer = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        aimPoint = servePoint != null ? servePoint.position : hand.position;

        neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        head = animator.GetBoneTransform(HumanBodyBones.Head);
        lookRotation = Quaternion.LookRotation(towardPlayer, Vector3.up);
        headOffset = Quaternion.Inverse(lookRotation) * head.rotation;
        BuildGrip();

        if (club != null) clubTrigger = club.GetComponent<Collider>();
        if (ball != null) ballGrab = ball.GetComponent<GrabbableObject>();
        animator.SetFloat(SwingSpeedParameter, 1f);
    }

    private void OnEnable()
    {
        if (ai != null)
        {
            ai.BallReturned += OnBallReturned;
            ai.ServeStarted += OnServeStarted;
        }
    }

    private void OnDisable()
    {
        if (ai != null)
        {
            ai.BallReturned -= OnBallReturned;
            ai.ServeStarted -= OnServeStarted;
        }
    }

    private void Update()
    {
        if (ball == null) return;

        bool held = ballGrab != null && ballGrab.IsHeld;
        Vector3 velocity = ball.linearVelocity;
        float approachSpeed = -Vector3.Dot(velocity, towardPlayer);
        bool live = !held && !ball.isKinematic;

        Vector3 point = Vector3.zero;
        float time = 0f;
        hasContact = live && approachSpeed > minIncomingSpeed && PredictContact(out point, out time);
        if (hasContact)
        {
            UpdateContact(point, time);
            if (!swinging) TryStartSwing();
        }
        else if (swinging && swingClock >= swingContact)
        {
            swinging = false;
        }

        UpdateServeSwing();
        AdvanceSwing();
        MoveBody();
        UpdateArmWeight();
        UpdateCrouch();
    }

    private void LateUpdate()
    {
        if (armWeight > 0.001f && batFace != null) PlaceBat();

        ApplyGrip();
        LookAtBall();
    }

    private void OnAnimatorIK(int layerIndex)
    {
        if (layerIndex != SwingLayer) return;

        float weight = Mathf.Clamp01(crouch / Mathf.Max(stanceCrouch, 0.01f));
        PlantFoot(AvatarIKGoal.LeftFoot, AvatarIKHint.LeftKnee, weight);
        PlantFoot(AvatarIKGoal.RightFoot, AvatarIKHint.RightKnee, weight);
        animator.bodyPosition += Vector3.down * crouch;
    }

    private void PlantFoot(AvatarIKGoal foot, AvatarIKHint knee, float weight)
    {
        Vector3 position = animator.GetIKPosition(foot);
        animator.SetIKPositionWeight(foot, weight);
        animator.SetIKRotationWeight(foot, weight);
        animator.SetIKPosition(foot, position);
        animator.SetIKRotation(foot, animator.GetIKRotation(foot));
        animator.SetIKHintPositionWeight(knee, 0.7f * weight);
        animator.SetIKHintPosition(knee, position + towardPlayer * 0.5f + Vector3.up * 0.45f);
    }

    private void UpdateCrouch()
    {
        float target = 0f;
        if (IsPlayerInTrigger())
        {
            float aimHeight = aimPoint.y - homePosition.y;
            float extra = Mathf.Clamp(comfortableHeight - aimHeight, 0f, maxExtraCrouch) * (hasContact ? 1f : armWeight);
            target = stanceCrouch + extra;
        }

        float speed = hasContact ? crouchSpeed : stanceSpeed;
        crouch = Mathf.MoveTowards(crouch, target, speed * Time.deltaTime);
    }

    private bool IsPlayerInTrigger()
    {
        if (playerCollider == null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null) playerCollider = player.GetComponent<Collider>();
        }

        return clubTrigger != null && playerCollider != null && clubTrigger.bounds.Intersects(playerCollider.bounds);
    }

    private void BuildGrip()
    {
        Transform middle = animator.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
        Transform index = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
        Transform little = animator.GetBoneTransform(HumanBodyBones.RightLittleProximal);
        if (middle == null || index == null || little == null) return;

        Vector3 fingers = (middle.position - hand.position).normalized;
        Vector3 across = (index.position - little.position).normalized;
        Vector3 palm = Vector3.Cross(fingers, across).normalized;

        AddFinger(HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal, palm, fingerCurl);
        AddFinger(HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal, palm, fingerCurl);
        AddFinger(HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal, palm, fingerCurl);
        AddFinger(HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal, palm, fingerCurl);
        AddFinger(HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal, palm, thumbCurl);
    }

    private void AddFinger(HumanBodyBones first, HumanBodyBones second, HumanBodyBones third, Vector3 palm, Vector3 curl)
    {
        Transform a = animator.GetBoneTransform(first);
        Transform b = animator.GetBoneTransform(second);
        Transform c = animator.GetBoneTransform(third);
        if (a == null || b == null || c == null) return;

        Vector3 direction = (b.position - a.position).normalized;
        Vector3 axis = Vector3.Cross(direction, palm).normalized;
        if (Vector3.Dot(Quaternion.AngleAxis(10f, axis) * direction, palm) < Vector3.Dot(direction, palm))
            axis = -axis;

        AddJoint(a, axis, curl.x);
        AddJoint(b, axis, curl.y);
        AddJoint(c, axis, curl.z);
    }

    private void AddJoint(Transform bone, Vector3 axis, float angle)
    {
        bone.rotation = Quaternion.AngleAxis(angle, axis) * bone.rotation;
        gripBones.Add(bone);
        gripRotations.Add(bone.localRotation);
    }

    private void ApplyGrip()
    {
        for (int i = 0; i < gripBones.Count; i++)
            gripBones[i].localRotation = gripRotations[i];
    }

    private void LookAtBall()
    {
        if (head == null || ball == null) return;

        Vector3 toBall = ball.position - head.position;
        if (toBall.sqrMagnitude < 0.0001f) return;

        Vector3 direction = Vector3.RotateTowards(towardPlayer, toBall.normalized, maxLookAngle * Mathf.Deg2Rad, 0f);
        Quaternion desired = Quaternion.LookRotation(direction, Vector3.up);
        lookRotation = Quaternion.Slerp(lookRotation, desired, 1f - Mathf.Exp(-lookSpeed * Time.deltaTime));

        Quaternion target = lookRotation * headOffset;
        if (neck != null)
        {
            Quaternion delta = target * Quaternion.Inverse(head.rotation);
            neck.rotation = Quaternion.Slerp(Quaternion.identity, delta, neckShare) * neck.rotation;
        }

        head.rotation = target;
    }

    private void PlaceBat()
    {
        if (chest != null)
        {
            Quaternion lean = Quaternion.FromToRotation(Vector3.up, (aimPoint - chest.position).normalized);
            chest.rotation = Quaternion.Slerp(Quaternion.identity, lean, bodyLean * armWeight) * chest.rotation;

            if (swinging && !swingIsForehand)
                chest.rotation = Quaternion.AngleAxis(-backhandTwist * armWeight, Vector3.up) * chest.rotation;
        }

        Vector3 normal = Quaternion.AngleAxis(batTilt, transform.right) * towardPlayer;
        Vector3 faceNormal = batFace.up;
        if (Vector3.Dot(faceNormal, normal) < 0f) faceNormal = -faceNormal;

        Quaternion turn = Quaternion.FromToRotation(faceNormal, normal);
        Quaternion handRotation = Quaternion.Slerp(hand.rotation, turn * hand.rotation, armWeight);

        Vector3 faceFromHand = turn * (batFace.position - hand.position);
        Vector3 solvedHand = aimPoint - faceFromHand;
        Vector3 target = Vector3.Lerp(hand.position, solvedHand, armWeight);

        SolveArm(target);
        hand.rotation = handRotation;
    }

    private void UpdateContact(Vector3 point, float time)
    {
        bool wasFar = contactTime <= 0f || (contactPoint - point).sqrMagnitude > 0.25f;
        contactPoint = wasFar ? point : Vector3.Lerp(contactPoint, point, 1f - Mathf.Exp(-30f * Time.deltaTime));
        contactTime = time;
        aimPoint = contactPoint;
    }

    private void TryStartSwing()
    {
        bool forehand = IsForehand(contactPoint);
        float lead = forehand ? forehandContactTime : backhandContactTime;
        if (contactTime > lead) return;

        PlaySwing(forehand, Mathf.Max(0f, lead - contactTime));
    }

    private bool IsForehand(Vector3 point) => Vector3.Dot(point - homePosition, transform.right) >= -0.05f;

    private void PlaySwing(bool forehand, float startOffset)
    {
        swinging = true;
        swingIsForehand = forehand;
        swingContact = forehand ? forehandContactTime : backhandContactTime;
        swingClock = startOffset;
        animator.CrossFadeInFixedTime(forehand ? ForehandState : BackhandState, crossFade, SwingLayer, startOffset);
    }

    private void AdvanceSwing()
    {
        if (!swinging)
        {
            animator.SetFloat(SwingSpeedParameter, 1f);
            return;
        }

        float speed = 1f;
        if (hasContact && swingClock < swingContact)
        {
            float remaining = swingContact - swingClock;
            speed = Mathf.Clamp(remaining / Mathf.Max(contactTime, 0.01f), minSwingSpeed, maxSwingSpeed);
        }

        animator.SetFloat(SwingSpeedParameter, speed);
        swingClock += Time.deltaTime * speed;
    }

    private void OnServeStarted(float timeToContact)
    {
        serveSwingDelay = timeToContact - backhandContactTime;
        if (serveSwingDelay <= 0f)
            StartServeSwing(-serveSwingDelay);
    }

    private void UpdateServeSwing()
    {
        if (serveSwingDelay < 0f) return;

        serveSwingDelay -= Time.deltaTime;
        if (serveSwingDelay <= 0f)
            StartServeSwing(-serveSwingDelay);
    }

    private void StartServeSwing(float offset)
    {
        serveSwingDelay = -1f;
        if (servePoint != null) aimPoint = servePoint.position;
        PlaySwing(false, Mathf.Clamp(offset, 0f, backhandContactTime));
    }

    private void MoveBody()
    {
        float desired = 0f;
        if (hasContact)
        {
            float lateral = Vector3.Dot(contactPoint - homePosition, transform.right);
            desired = IsForehand(contactPoint) ? lateral - forehandBodyOffset : lateral + backhandBodyOffset;
        }

        desired = Mathf.Clamp(desired, -maxSideStep, maxSideStep);
        sideOffset = Mathf.MoveTowards(sideOffset, desired, sideSpeed * Time.deltaTime);
        transform.position = homePosition + transform.right * sideOffset + towardPlayer * (stepIn * armWeight);
    }

    private void UpdateArmWeight()
    {
        float target = 0f;
        if (hasContact)
        {
            target = 1f - Mathf.Clamp01(contactTime / reachTime);
        }
        else if (!swinging && club != null && club.State == ClubState.Active && servePoint != null)
        {
            target = readyWeight;
            aimPoint = Vector3.Lerp(aimPoint, servePoint.position, 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        if (target > armWeight && hasContact)
            armWeight = target;
        else
            armWeight = Mathf.MoveTowards(armWeight, target, Time.deltaTime / releaseTime);
    }

    private bool PredictContact(out Vector3 point, out float time)
    {
        point = Vector3.zero;
        time = 0f;
        if (hitZone == null) return false;

        Bounds zone = hitZone.bounds;
        Vector3 front = zone.ClosestPoint(zone.center + towardPlayer * 100f);
        Vector3 position = ball.position;
        Vector3 velocity = ball.linearVelocity;
        float damping = Mathf.Clamp01(1f - ball.linearDamping * SimulationStep);

        Bounds tableBounds = table != null ? table.bounds : new Bounds();
        float tableTop = tableBounds.max.y;

        while (time < MaxPredictionTime)
        {
            if (Vector3.Dot(position - front, towardPlayer) <= 0f)
            {
                point = position;
                zone.Expand(0.1f);
                return zone.Contains(position);
            }

            velocity += Physics.gravity * SimulationStep;
            velocity *= damping;
            position += velocity * SimulationStep;
            time += SimulationStep;

            if (table != null && velocity.y < 0f && position.y <= tableTop + 0.025f &&
                position.x >= tableBounds.min.x && position.x <= tableBounds.max.x &&
                position.z >= tableBounds.min.z && position.z <= tableBounds.max.z)
            {
                position.y = tableTop + 0.025f;
                velocity.y = -velocity.y * tableBounce;
            }

            if (position.y < zone.min.y) return false;
        }

        return false;
    }

    private void SolveArm(Vector3 target)
    {
        Vector3 shoulder = upperArm.position;
        float upperLength = Vector3.Distance(shoulder, lowerArm.position);
        float lowerLength = Vector3.Distance(lowerArm.position, hand.position);

        Vector3 toTarget = target - shoulder;
        float distance = Mathf.Clamp(toTarget.magnitude,
            Mathf.Abs(upperLength - lowerLength) + 0.001f,
            upperLength + lowerLength - 0.001f);
        Vector3 direction = toTarget.normalized;

        Vector3 elbowDirection = swinging && !swingIsForehand
            ? towardPlayer + transform.right * 0.8f
            : transform.right - transform.up;
        Vector3 hint = lowerArm.position + elbowDirection * 0.25f - shoulder;
        Vector3 bend = Vector3.ProjectOnPlane(hint, direction).normalized;

        float cosine = (upperLength * upperLength + distance * distance - lowerLength * lowerLength) /
                       (2f * upperLength * distance);
        float sine = Mathf.Sqrt(Mathf.Max(0f, 1f - cosine * cosine));
        Vector3 elbow = shoulder + direction * (upperLength * cosine) + bend * (upperLength * sine);

        upperArm.rotation = Quaternion.FromToRotation(lowerArm.position - shoulder, elbow - shoulder) * upperArm.rotation;
        Vector3 wrist = shoulder + direction * distance;
        lowerArm.rotation = Quaternion.FromToRotation(hand.position - lowerArm.position, wrist - lowerArm.position) * lowerArm.rotation;
    }

    private void OnBallReturned()
    {
        hasContact = false;
        contactTime = 0f;
    }
}
