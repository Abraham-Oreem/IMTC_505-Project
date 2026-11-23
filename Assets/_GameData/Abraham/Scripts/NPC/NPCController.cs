using UnityEngine;
using UnityEngine.AI;

public enum NPCState { Idle, Walking, Gathering, Talking, Yielding }
public enum NPCRole { Solo, Standing, GroupLeader, GroupMember }

[RequireComponent(typeof(NavMeshAgent))]
public class NPCController : MonoBehaviour
{
    [SerializeField] private NPCState state;
    [SerializeField] private NPCRole role;
    [SerializeField] private float baseSpeed;

    public NPCState State => state;
    public NPCRole Role => role;
    public float BaseSpeed => baseSpeed;
    public NPCGroup Group { get; private set; }
    public int CrowdId { get; private set; }
    public bool IsMoving => state == NPCState.Walking || state == NPCState.Gathering;
    public bool IsYieldOnCooldown => yieldCooldown > 0f;
    public Vector3 CurrentVelocity => agent != null ? agent.velocity : Vector3.zero;

    private NavMeshAgent agent;
    private Animator animator;
    private NPCManager manager;

    [Tooltip("Optional: rocks and nods while talking when there is no Animator")]
    [SerializeField] private Transform visual;
    private Vector3 visualBasePos;
    private Quaternion visualBaseRot;

    private float stateTimer;
    private float walkTimer;
    private Vector3 lookPoint;
    private bool hasLookPoint;
    private bool speaking;
    private float animTime;
    private int walkingPriority = 50;
    private NPCRole homeRole;
    private NPCState resumeState;
    private NPCController yieldBlocker;
    private Vector3 yieldForward;
    private float yieldTimer;
    private float yieldCheckTimer;
    private float yieldCooldown;

    private int speedHash;
    private int talkingHash;
    private bool hasSpeedParam;
    private bool hasTalkingParam;
    private int walkingHash;
    private bool hasWalkingParam;
    private bool isWalkingAnim;
    private Transform headBone;
    private float talkWeight;
    private float speakerWeight;

    public bool HasArrived
    {
        get
        {
            if (agent == null || !agent.isOnNavMesh) return true;
            if (agent.pathPending) return false;
            return agent.remainingDistance <= agent.stoppingDistance + 0.1f;
        }
    }

    public void Init(NPCManager owner, NPCRole npcRole, float speed, NPCGroup npcGroup, int crowdId)
    {
        manager = owner;
        role = npcRole;
        baseSpeed = speed;
        Group = npcGroup;
        CrowdId = crowdId;
        homeRole = npcRole == NPCRole.Standing ? NPCRole.Standing : NPCRole.Solo;
        yieldCheckTimer = Random.value * 0.2f;

        agent = GetComponent<NavMeshAgent>();
        agent.speed = speed;
        agent.angularSpeed = manager.angularSpeed;
        agent.acceleration = manager.acceleration;
        agent.stoppingDistance = manager.stoppingDistance;
        agent.autoBraking = true;
        walkingPriority = Random.Range(40, 90);
        agent.avoidancePriority = walkingPriority;

        if (visual != null)
        {
            visualBasePos = visual.localPosition;
            visualBaseRot = visual.localRotation;
        }

        SetupAnimator();
        animTime = Random.value * 10f;

        switch (role)
        {
            case NPCRole.Standing:
                IdleFor(manager.RandomIdleTime());
                LookAround();
                break;
            case NPCRole.Solo:
                if (Random.value < manager.soloIdleChance) IdleFor(manager.RandomIdleTime());
                else WalkTo(manager.GetFreeDestination(transform.position, manager.wanderRadius), baseSpeed);
                break;
            default:
                IdleFor(0f);
                break;
        }
    }

    private void SetupAnimator()
    {
        animator = GetComponentInChildren<Animator>();
        hasSpeedParam = false;
        hasTalkingParam = false;
        hasWalkingParam = false;
        headBone = null;
        if (animator == null || animator.runtimeAnimatorController == null) return;

        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        if (animator.isHuman) headBone = animator.GetBoneTransform(HumanBodyBones.Head);

        speedHash = Animator.StringToHash(manager.speedParameter);
        talkingHash = Animator.StringToHash(manager.talkingParameter);
        walkingHash = Animator.StringToHash(manager.walkingParameter);

        foreach (var p in animator.parameters)
        {
            if (p.nameHash == speedHash && p.type == AnimatorControllerParameterType.Float) hasSpeedParam = true;
            if (p.nameHash == talkingHash && p.type == AnimatorControllerParameterType.Bool) hasTalkingParam = true;
            if (p.nameHash == walkingHash && p.type == AnimatorControllerParameterType.Bool) hasWalkingParam = true;
        }

        int idleState = Animator.StringToHash("Idle");
        if (animator.HasState(0, idleState)) animator.Play(idleState, 0, Random.value);
    }

    private void Update()
    {
        if (manager == null) return;

        animTime += Time.deltaTime;
        yieldCooldown = Mathf.Max(0f, yieldCooldown - Time.deltaTime);

        switch (state)
        {
            case NPCState.Walking:
                CheckForYield();
                if (state == NPCState.Walking) UpdateWalking();
                break;
            case NPCState.Gathering:
                CheckForYield();
                break;
            case NPCState.Yielding:
                UpdateYielding();
                break;
            case NPCState.Idle:
                UpdateIdle();
                break;
            case NPCState.Talking:
                UpdateTalking();
                break;
        }

        if (state == NPCState.Idle || state == NPCState.Talking)
            FaceLookPoint();

        UpdateAnimator();
    }

    private void UpdateWalking()
    {
        if (role != NPCRole.Solo) return;

        walkTimer += Time.deltaTime;
        if (!HasArrived && walkTimer < manager.maxWalkTime) return;

        if (Random.value < manager.soloIdleChance) IdleFor(manager.RandomIdleTime());
        else WalkTo(manager.GetFreeDestination(transform.position, manager.wanderRadius), baseSpeed);
    }

    private void CheckForYield()
    {
        yieldCheckTimer -= Time.deltaTime;
        if (yieldCheckTimer > 0f) return;
        yieldCheckTimer = 0.1f + Random.value * 0.05f;

        if (yieldCooldown > 0f || HasArrived) return;

        Vector3 forward = TravelDirection();
        NPCController blocker = manager.FindBlocker(this, forward);
        if (blocker == null) return;

        resumeState = state;
        yieldBlocker = blocker;
        yieldForward = forward;
        yieldTimer = 0f;
        state = NPCState.Yielding;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.updateRotation = false;
        agent.avoidancePriority = 0;
    }

    private Vector3 TravelDirection()
    {
        Vector3 direction = agent.steeringTarget - transform.position;
        direction.y = 0f;
        return direction.sqrMagnitude > 0.01f ? direction.normalized : transform.forward;
    }

    private void UpdateYielding()
    {
        yieldTimer += Time.deltaTime;

        if (yieldTimer >= manager.maxYieldTime)
        {
            ResumeFromYield(1.5f);
            return;
        }

        if (yieldTimer >= manager.minYieldTime && IsWayClear())
            ResumeFromYield(0.4f);
    }

    private bool IsWayClear()
    {
        if (yieldBlocker == null || !yieldBlocker.IsMoving) return true;

        Vector3 toBlocker = yieldBlocker.transform.position - transform.position;
        toBlocker.y = 0f;
        if (toBlocker.magnitude > manager.yieldDistance) return true;
        return Vector3.Dot(yieldForward, toBlocker.normalized) < 0.2f;
    }

    private void ResumeFromYield(float cooldown)
    {
        yieldBlocker = null;
        yieldCooldown = cooldown;
        walkTimer = 0f;
        state = resumeState;

        if (agent == null || !agent.isOnNavMesh) return;
        agent.isStopped = false;
        agent.updateRotation = true;
        agent.avoidancePriority = walkingPriority;
    }

    public bool ShouldGiveWayTo(NPCController other)
    {
        if (other.IsYieldOnCooldown) return true;
        if (Group == null && other.Group != null) return true;
        if (Group != null && other.Group == null) return false;
        return CrowdId > other.CrowdId;
    }

    public void JoinGroup(NPCGroup group)
    {
        Group = group;
    }

    public void SetGroupRole(NPCRole groupRole)
    {
        role = groupRole;
    }

    public void LeaveGroup()
    {
        Group = null;
        role = homeRole;
        walkingPriority = Random.Range(40, 90);

        if (role == NPCRole.Standing)
        {
            IdleFor(manager.RandomIdleTime());
            LookAround();
        }
        else if (Random.value < manager.soloIdleChance)
        {
            IdleFor(manager.RandomIdleTime());
        }
        else
        {
            if (state == NPCState.Yielding) ResumeFromYield(0.4f);
            WalkTo(manager.GetFreeDestination(transform.position, manager.wanderRadius), baseSpeed);
        }
    }

    private void UpdateIdle()
    {
        if (role != NPCRole.Solo && role != NPCRole.Standing) return;

        stateTimer -= Time.deltaTime;
        if (stateTimer > 0f) return;

        if (role == NPCRole.Solo)
        {
            WalkTo(manager.GetFreeDestination(transform.position, manager.wanderRadius), baseSpeed);
        }
        else
        {
            IdleFor(manager.RandomIdleTime());
            LookAround();
        }
    }

    private void UpdateTalking()
    {
        if (visual == null) return;

        if (speaking)
        {
            float bob = Mathf.Abs(Mathf.Sin(animTime * 8f)) * 0.03f;
            visual.localPosition = visualBasePos + Vector3.up * bob;
            visual.localRotation = visualBaseRot * Quaternion.Euler(Mathf.Sin(animTime * 5f) * 4f, Mathf.Sin(animTime * 2.3f) * 8f, 0f);
        }
        else
        {
            visual.localPosition = visualBasePos;
            visual.localRotation = visualBaseRot * Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(animTime * 1.7f)) * 5f, 0f, 0f);
        }
    }

    private void UpdateAnimator()
    {
        if (animator == null) return;

        float velocity = agent.velocity.magnitude;
        bool moving = state == NPCState.Walking || state == NPCState.Gathering;
        isWalkingAnim = moving && velocity > (isWalkingAnim ? 0.05f : 0.15f);

        if (hasSpeedParam) animator.SetFloat(speedHash, velocity);
        if (hasTalkingParam) animator.SetBool(talkingHash, state == NPCState.Talking);
        if (hasWalkingParam) animator.SetBool(walkingHash, isWalkingAnim);

        float targetSpeed = isWalkingAnim
            ? Mathf.Clamp(velocity / Mathf.Max(0.1f, manager.walkAnimationSpeed), 0.6f, 1.6f)
            : 1f;
        animator.speed = Mathf.MoveTowards(animator.speed, targetSpeed, Time.deltaTime * 4f);
    }

    private void LateUpdate()
    {
        if (manager == null || headBone == null) return;

        float dt = Time.deltaTime;
        talkWeight = Mathf.MoveTowards(talkWeight, state == NPCState.Talking ? 1f : 0f, dt * 3f);
        speakerWeight = Mathf.MoveTowards(speakerWeight, speaking ? 1f : 0f, dt * 3f);
        if (talkWeight <= 0f) return;

        float listenPitch = Mathf.Max(0f, Mathf.Sin(animTime * 1.7f)) * 6f;
        float listenYaw = Mathf.Sin(animTime * 0.8f) * 4f;
        float speakPitch = Mathf.Sin(animTime * 5f) * 7f;
        float speakYaw = Mathf.Sin(animTime * 2.3f) * 10f;

        float pitch = Mathf.Lerp(listenPitch, speakPitch, speakerWeight) * talkWeight;
        float yaw = Mathf.Lerp(listenYaw, speakYaw, speakerWeight) * talkWeight;

        headBone.rotation = Quaternion.AngleAxis(pitch, transform.right)
                            * Quaternion.AngleAxis(yaw, transform.up)
                            * headBone.rotation;
    }

    private void FaceLookPoint()
    {
        if (!hasLookPoint) return;

        Vector3 dir = lookPoint - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        Quaternion target = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, manager.turnSpeed * Time.deltaTime);
    }

    private void LookAround()
    {
        float angle = Random.Range(-manager.standingLookAroundAngle, manager.standingLookAroundAngle);
        Vector3 dir = Quaternion.Euler(0f, angle, 0f) * transform.forward;
        lookPoint = transform.position + dir * 3f;
        hasLookPoint = true;
    }

    public void WalkTo(Vector3 destination, float speed, bool gathering = false)
    {
        if (agent == null || !agent.isOnNavMesh) return;

        if (state == NPCState.Yielding)
        {
            resumeState = gathering ? NPCState.Gathering : NPCState.Walking;
            agent.speed = speed;
            agent.SetDestination(destination);
            return;
        }

        ResetVisual();
        hasLookPoint = false;
        agent.updateRotation = true;
        agent.isStopped = false;
        agent.avoidancePriority = walkingPriority;
        agent.speed = speed;
        agent.SetDestination(destination);

        walkTimer = 0f;
        state = gathering ? NPCState.Gathering : NPCState.Walking;
    }

    public void IdleFor(float time)
    {
        yieldBlocker = null;
        StopAgent();
        ResetVisual();
        hasLookPoint = false;
        stateTimer = time;
        state = NPCState.Idle;
    }

    public void IdleFacing(Vector3 point, float time)
    {
        IdleFor(time);
        lookPoint = point;
        hasLookPoint = true;
    }

    public void StartTalking(Vector3 point)
    {
        yieldBlocker = null;
        StopAgent();
        lookPoint = point;
        hasLookPoint = true;
        speaking = false;
        state = NPCState.Talking;
    }

    public void SetSpeaking(bool value)
    {
        speaking = value;
    }

    private void StopAgent()
    {
        if (agent == null || !agent.isOnNavMesh) return;
        agent.isStopped = true;
        agent.ResetPath();
        agent.velocity = Vector3.zero;
        agent.updateRotation = false;
        if (manager != null && manager.stationaryNPCsHoldGround) agent.avoidancePriority = 0;
    }

    public void SetWalkingPriority(int priority)
    {
        walkingPriority = Mathf.Clamp(priority, 1, 99);
        if (agent != null && (state == NPCState.Walking || state == NPCState.Gathering))
            agent.avoidancePriority = walkingPriority;
    }

    private void ResetVisual()
    {
        speaking = false;
        if (visual == null) return;
        visual.localPosition = visualBasePos;
        visual.localRotation = visualBaseRot;
    }
}
