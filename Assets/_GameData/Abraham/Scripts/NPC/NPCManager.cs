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

    [Header("Animator (optional)")]
    public string speedParameter = "Speed";
    public string talkingParameter = "Talking";
    public string walkingParameter = "IsWalking";
    [Tooltip("Movement speed at which the walk animation plays at normal speed")]
    [Min(0.1f)] public float walkAnimationSpeed = 1.3f;

    private readonly List<NPCController> npcs = new List<NPCController>();
    private readonly List<NPCGroup> groups = new List<NPCGroup>();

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
        foreach (var g in groups) g.Tick(dt);
    }

    [ContextMenu("Respawn Crowd")]
    public void SpawnCrowd()
    {
        ClearCrowd();

        if (PickPrefab() == null)
        {
            Debug.LogWarning("NPCManager: add at least one prefab to Character Prefabs.", this);
            return;
        }

        float shares = soloShare + standingShare + groupShare;
        int standingCount = shares > 0f ? Mathf.RoundToInt(totalPopulation * standingShare / shares) : 0;
        int groupedCount = shares > 0f ? Mathf.RoundToInt(totalPopulation * groupShare / shares) : 0;
        groupedCount = Mathf.Min(groupedCount, totalPopulation - standingCount);

        List<int> groupSizes = BuildGroupSizes(groupedCount, out int ungrouped);
        int soloCount = totalPopulation - standingCount - groupedCount + ungrouped;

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
        GameObject go = Instantiate(PickPrefab(), position, rotation, transform);
        go.name = $"NPC_{npcs.Count:00}_{role}";

        var agent = go.GetComponent<NavMeshAgent>();
        if (agent == null) agent = go.AddComponent<NavMeshAgent>();
        agent.radius = AvoidanceRadius;
        agent.height = agentHeight;
        agent.obstacleAvoidanceType = avoidanceQuality;
        agent.Warp(position);

        var npc = go.GetComponent<NPCController>();
        if (npc == null) npc = go.AddComponent<NPCController>();

        group?.Add(npc);
        npc.Init(this, role, Random.Range(minSpeed, maxSpeed), group);
        npcs.Add(npc);
        return npc;
    }

    private GameObject PickPrefab()
    {
        int count = 0;
        foreach (var p in characterPrefabs) if (p != null) count++;
        if (count == 0) return null;

        int pick = Random.Range(0, count);
        foreach (var p in characterPrefabs)
        {
            if (p == null) continue;
            if (pick-- == 0) return p;
        }
        return null;
    }

    public float RandomIdleTime() => Random.Range(minIdleTime, maxIdleTime);
    public float RandomTalkTime() => Random.Range(minTalkTime, maxTalkTime);
    public float RandomSpeakerTime() => Random.Range(minSpeakerTime, maxSpeakerTime);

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
