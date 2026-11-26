using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class NPCManager : MonoBehaviour
{
    [Header("Characters")]
    public List<GameObject> characterPrefabs = new List<GameObject>();
    public bool spawnOnStart = true;

    [Header("Population")]
    [Tooltip("Exact number of NPCs spawned")]
    [Min(0)] public int totalPopulation = 24;
    [Tooltip("Share of the population walking alone, relative to the other two shares")]
    [Range(0f, 100f)] public float soloShare = 35f;
    [Tooltip("Share of the population standing in one spot, relative to the other two shares")]
    [Range(0f, 100f)] public float standingShare = 15f;
    [Tooltip("Share of the population in groups, relative to the other two shares")]
    [Range(0f, 100f)] public float groupShare = 50f;
    [Min(2)] public int minGroupSize = 2;
    [Min(2)] public int maxGroupSize = 4;

    [Header("Area")]
    public float spawnRadius = 25f;
    public float wanderRadius = 15f;
    public bool keepInsideSpawnArea = true;

    [Header("Movement")]
    [Min(0.1f)] public float minSpeed = 0.8f;
    [Min(0.1f)] public float maxSpeed = 1.8f;
    public float angularSpeed = 300f;
    public float acceleration = 8f;
    public float turnSpeed = 240f;
    public float stoppingDistance = 0.3f;
    public float agentRadius = 0.3f;
    public float agentHeight = 1.8f;

    [Header("Avoidance")]
    [Tooltip("Extra gap NPCs keep from each other")]
    [Min(0f)] public float personalSpace = 0.3f;
    public ObstacleAvoidanceType avoidanceQuality = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
    [Tooltip("Idle and talking NPCs are not pushed by walkers; walkers steer around them")]
    public bool stationaryNPCsHoldGround = true;

    [Header("Giving Way")]
    [Tooltip("How close another walking NPC must be before someone stops to let them pass")]
    [Min(0.5f)] public float yieldDistance = 1.6f;
    [Tooltip("Half-angle of the cone in front of an NPC that counts as being in the way")]
    [Range(10f, 90f)] public float yieldAngle = 60f;
    [Min(0f)] public float minYieldTime = 0.5f;
    [Min(0.1f)] public float maxYieldTime = 3f;

    [Header("Walking")]
    [Tooltip("Pick a new destination if one takes longer than this")]
    public float maxWalkTime = 30f;

    [Header("Idle")]
    [Min(0f)] public float minIdleTime = 2f;
    [Min(0f)] public float maxIdleTime = 6f;
    [Range(0f, 1f)] public float soloIdleChance = 0.4f;
    [Range(0f, 180f)] public float standingLookAroundAngle = 60f;

    [Header("Groups")]
    [Range(0f, 1f)] public float groupTalkChance = 0.7f;
    [Min(0f)] public float minTalkTime = 6f;
    [Min(0f)] public float maxTalkTime = 14f;
    public float talkSpacing = 0.9f;
    public float followDistance = 1.1f;
    [Min(0.1f)] public float minSpeakerTime = 1.5f;
    [Min(0.1f)] public float maxSpeakerTime = 4f;

    [Header("Group Reshuffle")]
    public bool reshuffleGroups = true;
    [Tooltip("How long a group stays together before it breaks up")]
    [Min(1f)] public float minGroupLifetime = 25f;
    [Min(1f)] public float maxGroupLifetime = 60f;
    [Tooltip("How often a new group tries to form from idle NPCs and members of other groups")]
    [Min(1f)] public float minReformInterval = 8f;
    [Min(1f)] public float maxReformInterval = 20f;
    [Tooltip("How far from the chosen NPCs their new meeting point can be")]
    [Min(1f)] public float meetingPointRadius = 8f;

    [Header("Animator (optional)")]
    public string speedParameter = "Speed";
    public string talkingParameter = "Talking";
    public string walkingParameter = "IsWalking";
    [Tooltip("Movement speed at which the walk animation plays at normal speed")]
    [Min(0.1f)] public float walkAnimationSpeed = 1.3f;

    private readonly List<NPCController> npcs = new List<NPCController>();
    private readonly List<NPCGroup> groups = new List<NPCGroup>();
    private readonly List<GameObject> prefabDeck = new List<GameObject>();
    private float reformTimer;
    private int desiredGroupedPeople;

    public IReadOnlyList<NPCController> NPCs => npcs;
    public float AvoidanceRadius => agentRadius + personalSpace * 0.5f;
    public float MinSpacing => AvoidanceRadius * 2f + 0.1f;

    private void Start()
    {
        if (spawnOnStart) SpawnCrowd();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        for (int i = groups.Count - 1; i >= 0; i--)
        {
            groups[i].Tick(dt);
            if (groups[i].Finished) DisbandGroup(i);
        }

        if (!reshuffleGroups || npcs.Count == 0) return;

        reformTimer -= dt;
        if (reformTimer <= 0f)
        {
            reformTimer = Random.Range(minReformInterval, maxReformInterval);
            TryFormGroup();
        }
    }

    private void DisbandGroup(int index)
    {
        var members = new List<NPCController>(groups[index].Members);
        groups.RemoveAt(index);
        foreach (var member in members)
            if (member != null) member.LeaveGroup();
    }

    private void TryFormGroup()
    {
        int grouped = 0;
        foreach (var g in groups) grouped += g.Members.Count;
        if (grouped >= desiredGroupedPeople + maxGroupSize) return;

        int size = Random.Range(minGroupSize, Mathf.Max(minGroupSize, maxGroupSize) + 1);
        var picks = new List<NPCController>();

        var donors = new List<NPCGroup>(groups);
        Shuffle(donors);
        if (donors.Count > 0)
        {
            var donor = donors[0];
            picks.Add(donor.Members[Random.Range(0, donor.Members.Count)]);
            donors.RemoveAt(0);
        }

        var idle = new List<NPCController>();
        var walking = new List<NPCController>();
        foreach (var npc in npcs)
        {
            if (npc == null || npc.Group != null) continue;
            if (npc.State == NPCState.Idle) idle.Add(npc);
            else if (npc.Role == NPCRole.Solo) walking.Add(npc);
        }
        Shuffle(idle);
        Shuffle(walking);

        foreach (var npc in idle)
        {
            if (picks.Count >= size) break;
            picks.Add(npc);
        }
        foreach (var npc in walking)
        {
            if (picks.Count >= size) break;
            picks.Add(npc);
        }
        foreach (var donor in donors)
        {
            if (picks.Count >= size) break;
            picks.Add(donor.Members[Random.Range(0, donor.Members.Count)]);
        }

        if (picks.Count < minGroupSize) return;

        Vector3 meetingPoint = FindMeetingPoint(picks);
        var group = new NPCGroup(this);
        foreach (var npc in picks)
        {
            npc.Group?.Remove(npc);
            npc.JoinGroup(group);
            group.Add(npc);
        }

        groups.Add(group);
        group.BeginAt(meetingPoint);

        for (int i = groups.Count - 1; i >= 0; i--)
            if (groups[i].Finished) DisbandGroup(i);
    }

    private Vector3 FindMeetingPoint(List<NPCController> people)
    {
        Vector3 centre = Vector3.zero;
        foreach (var npc in people) centre += npc.transform.position;
        centre /= people.Count;

        float spacing = Mathf.Max(talkSpacing, MinSpacing);
        float clearance = spacing / (2f * Mathf.Sin(Mathf.PI / people.Count)) + MinSpacing;

        for (int i = 0; i < 20; i++)
        {
            Vector3 point = GetRandomPoint(centre, meetingPointRadius);
            if (IsAreaClear(point, clearance, people)) return point;
        }

        return SamplePoint(centre, 3f, out Vector3 fallback) ? fallback : centre;
    }

    private bool IsAreaClear(Vector3 point, float radius, List<NPCController> ignore)
    {
        foreach (var npc in npcs)
        {
            if (npc == null || ignore.Contains(npc)) continue;
            Vector3 d = npc.transform.position - point;
            d.y = 0f;
            if (d.sqrMagnitude < radius * radius) return false;
        }
        return true;
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    public NPCController FindBlocker(NPCController self, Vector3 forward)
    {
        Vector3 position = self.transform.position;
        float range = yieldDistance * yieldDistance;
        float cone = Mathf.Cos(yieldAngle * Mathf.Deg2Rad);
        NPCController closest = null;
        float closestDistance = float.MaxValue;

        foreach (var other in npcs)
        {
            if (other == null || other == self || !other.IsMoving) continue;
            if (self.Group != null && other.Group == self.Group) continue;

            Vector3 offset = other.transform.position - position;
            offset.y = 0f;
            float distance = offset.sqrMagnitude;
            if (distance > range || distance < 0.0001f) continue;
            if (Vector3.Dot(forward, offset.normalized) < cone) continue;

            Vector3 relative = other.CurrentVelocity - self.CurrentVelocity;
            if (Vector3.Dot(relative, offset) >= 0f) continue;
            if (!self.ShouldGiveWayTo(other)) continue;

            if (distance < closestDistance)
            {
                closestDistance = distance;
                closest = other;
            }
        }
        return closest;
    }

    [ContextMenu("Respawn Crowd")]
    public void SpawnCrowd()
    {
        ClearCrowd();
        prefabDeck.Clear();

        if (PickPrefab() == null)
        {
            Debug.LogWarning("NPCManager: Character Prefabs needs at least one prefab with a NavMeshAgent and NPCController.", this);
            return;
        }

        float shares = soloShare + standingShare + groupShare;
        int standingCount = shares > 0f ? Mathf.RoundToInt(totalPopulation * standingShare / shares) : 0;
        int groupedCount = shares > 0f ? Mathf.RoundToInt(totalPopulation * groupShare / shares) : 0;
        groupedCount = Mathf.Min(groupedCount, totalPopulation - standingCount);

        List<int> groupSizes = BuildGroupSizes(groupedCount, out int ungrouped);
        int soloCount = totalPopulation - standingCount - groupedCount + ungrouped;
        desiredGroupedPeople = groupedCount - ungrouped;
        reformTimer = Random.Range(minReformInterval, maxReformInterval);

        for (int i = 0; i < soloCount; i++)
            Create(NPCRole.Solo, null, GetFreePoint(transform.position, spawnRadius));

        for (int i = 0; i < standingCount; i++)
            Create(NPCRole.Standing, null, GetFreePoint(transform.position, spawnRadius));

        foreach (int size in groupSizes)
        {
            var group = new NPCGroup(this);
            Vector3 groupCenter = GetFreePoint(transform.position, spawnRadius);
            float groupArea = MinSpacing * size * 0.6f;

            for (int i = 0; i < size; i++)
            {
                Vector3 pos = GetFreePoint(groupCenter, Mathf.Max(groupArea, 1.5f), false);
                Create(i == 0 ? NPCRole.GroupLeader : NPCRole.GroupMember, group, pos);
            }

            groups.Add(group);
            group.Begin();
        }
    }

    private List<int> BuildGroupSizes(int people, out int leftover)
    {
        var sizes = new List<int>();
        int largest = Mathf.Max(minGroupSize, maxGroupSize);
        int remaining = people;

        while (remaining >= minGroupSize)
        {
            int size = Random.Range(minGroupSize, Mathf.Min(largest, remaining) + 1);
            int left = remaining - size;

            if (left > 0 && left < minGroupSize)
            {
                if (remaining <= largest) size = remaining;
                else if (remaining - minGroupSize >= minGroupSize) size = remaining - minGroupSize;
            }

            sizes.Add(size);
            remaining -= size;
        }

        leftover = remaining;
        return sizes;
    }

    [ContextMenu("Clear Crowd")]
    public void ClearCrowd()
    {
        foreach (var npc in npcs)
            if (npc != null) Destroy(npc.gameObject);

        npcs.Clear();
        groups.Clear();
    }

    private NPCController Create(NPCRole role, NPCGroup group, Vector3 position)
    {
        Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        GameObject go = Instantiate(TakePrefab(), position, rotation, transform);
        go.name = $"NPC_{npcs.Count:00}_{role}";

        var agent = go.GetComponent<NavMeshAgent>();
        agent.radius = AvoidanceRadius;
        agent.height = agentHeight;
        agent.obstacleAvoidanceType = avoidanceQuality;
        agent.Warp(position);

        var npc = go.GetComponent<NPCController>();

        group?.Add(npc);
        npc.Init(this, role, Random.Range(minSpeed, maxSpeed), group, npcs.Count);
        npcs.Add(npc);
        return npc;
    }

    private GameObject PickPrefab()
    {
        if (prefabDeck.Count == 0)
        {
            foreach (var p in characterPrefabs)
                if (IsValidPrefab(p) && !prefabDeck.Contains(p)) prefabDeck.Add(p);
            Shuffle(prefabDeck);
        }

        return prefabDeck.Count > 0 ? prefabDeck[prefabDeck.Count - 1] : null;
    }

    private GameObject TakePrefab()
    {
        GameObject prefab = PickPrefab();
        if (prefab != null) prefabDeck.RemoveAt(prefabDeck.Count - 1);
        return prefab;
    }

    private static bool IsValidPrefab(GameObject prefab) =>
        prefab != null && prefab.GetComponent<NPCController>() != null && prefab.GetComponent<NavMeshAgent>() != null;

    public float RandomIdleTime() => Random.Range(minIdleTime, maxIdleTime);
    public float RandomTalkTime() => Random.Range(minTalkTime, maxTalkTime);
    public float RandomSpeakerTime() => Random.Range(minSpeakerTime, maxSpeakerTime);
    public float RandomGroupLifetime() => Random.Range(minGroupLifetime, maxGroupLifetime);

    public bool SamplePoint(Vector3 point, float range, out Vector3 result)
    {
        if (NavMesh.SamplePosition(point, out NavMeshHit hit, range, NavMesh.AllAreas))
        {
            result = hit.position;
            return true;
        }
        result = point;
        return false;
    }

    public Vector3 GetRandomPoint(Vector3 around, float radius)
    {
        for (int i = 0; i < 20; i++)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            Vector3 candidate = around + new Vector3(r.x, 0f, r.y);

            if (keepInsideSpawnArea)
            {
                Vector3 flat = candidate - transform.position;
                flat.y = 0f;
                if (flat.magnitude > spawnRadius) continue;
                candidate.y = transform.position.y;
            }

            if (SamplePoint(candidate, 3f, out Vector3 hit)) return hit;
        }

        return SamplePoint(around, 5f, out Vector3 fallback) ? fallback : around;
    }

    public bool IsFree(Vector3 point, NPCController ignore = null)
    {
        float min = MinSpacing;
        foreach (var npc in npcs)
        {
            if (npc == null || npc == ignore) continue;
            Vector3 d = npc.transform.position - point;
            d.y = 0f;
            if (d.sqrMagnitude < min * min) return false;
        }
        return true;
    }

    public Vector3 GetFreeDestination(Vector3 around, float radius) => GetFreePoint(around, radius);

    private Vector3 GetFreePoint(Vector3 around, float radius, bool useSpawnArea = true)
    {
        Vector3 point = around;
        for (int i = 0; i < 30; i++)
        {
            if (useSpawnArea)
            {
                point = GetRandomPoint(around, radius);
            }
            else
            {
                Vector2 r = Random.insideUnitCircle * radius;
                if (!SamplePoint(around + new Vector3(r.x, 0f, r.y), 2f, out point)) continue;
            }

            if (IsFree(point)) return point;
        }
        return point;
    }

    private void OnValidate()
    {
        maxGroupSize = Mathf.Max(maxGroupSize, minGroupSize);
        maxSpeed = Mathf.Max(maxSpeed, minSpeed);
        maxIdleTime = Mathf.Max(maxIdleTime, minIdleTime);
        maxTalkTime = Mathf.Max(maxTalkTime, minTalkTime);
        maxSpeakerTime = Mathf.Max(maxSpeakerTime, minSpeakerTime);
        maxYieldTime = Mathf.Max(maxYieldTime, minYieldTime);
        maxGroupLifetime = Mathf.Max(maxGroupLifetime, minGroupLifetime);
        maxReformInterval = Mathf.Max(maxReformInterval, minReformInterval);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
        const int segments = 64;
        Vector3 prev = transform.position + new Vector3(spawnRadius, 0f, 0f);
        for (int i = 1; i <= segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            Vector3 next = transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * spawnRadius;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}
