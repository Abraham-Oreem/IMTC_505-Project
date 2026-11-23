using System.Collections.Generic;
using UnityEngine;

public class NPCGroup
{
    private enum Phase { Walking, Gathering, Settling, Talking }

    public readonly List<NPCController> Members = new List<NPCController>();
    public NPCController Leader => Members.Count > 0 ? Members[0] : null;
    public bool Finished { get; private set; }

    private readonly NPCManager manager;
    private Phase phase;
    private float timer;
    private float followTimer;
    private float speakerTimer;
    private float groupSpeed;
    private float lifetime;
    private int speaker = -1;
    private Vector3 center;

    private float FollowSpacing => Mathf.Max(manager.followDistance, manager.MinSpacing);

    public NPCGroup(NPCManager owner)
    {
        manager = owner;
    }

    public void Add(NPCController npc)
    {
        Members.Add(npc);
    }

    public void Remove(NPCController npc)
    {
        int index = Members.IndexOf(npc);
        if (index < 0) return;

        Members.RemoveAt(index);
        if (Members.Count < 2)
        {
            Finished = true;
            return;
        }

        RefreshMembers();
        if (phase == Phase.Walking && index == 0)
        {
            StartWalking();
        }
        else if (phase == Phase.Talking)
        {
            speaker = -1;
            PickSpeaker();
        }
    }

    public void Begin()
    {
        if (Members.Count == 0) return;

        Prepare();
        if (Random.value < 0.5f) StartGathering(CurrentCentre());
        else StartWalking();
    }

    public void BeginAt(Vector3 meetingPoint)
    {
        if (Members.Count == 0) return;

        Prepare();
        StartGathering(meetingPoint);
    }

    private void Prepare()
    {
        lifetime = manager.RandomGroupLifetime();
        RefreshMembers();
    }

    private void RefreshMembers()
    {
        groupSpeed = float.MaxValue;
        for (int i = 0; i < Members.Count; i++)
        {
            groupSpeed = Mathf.Min(groupSpeed, Members[i].BaseSpeed);
            Members[i].SetGroupRole(i == 0 ? NPCRole.GroupLeader : NPCRole.GroupMember);
            Members[i].SetWalkingPriority(20 + i * 5);
        }
    }

    public void Tick(float dt)
    {
        if (Finished) return;

        Members.RemoveAll(m => m == null);
        if (Members.Count < 2)
        {
            Finished = true;
            return;
        }

        lifetime -= dt;

        switch (phase)
        {
            case Phase.Walking:
                UpdateWalking(dt);
                break;

            case Phase.Gathering:
                timer -= dt;
                if (timer <= 0f || AllArrived()) StartSettling();
                break;

            case Phase.Settling:
                timer -= dt;
                if (timer <= 0f) StartTalking();
                break;

            case Phase.Talking:
                timer -= dt;
                speakerTimer -= dt;
                if (speakerTimer <= 0f) PickSpeaker();
                if (timer <= 0f) StartWalking();
                break;
        }
    }

    private void StartWalking()
    {
        if (lifetime <= 0f)
        {
            Finished = true;
            return;
        }

        phase = Phase.Walking;
        timer = manager.maxWalkTime;
        followTimer = 0f;

        Vector3 destination = manager.GetFreeDestination(Leader.transform.position, manager.wanderRadius);
        Leader.WalkTo(destination, groupSpeed);
    }

    private void UpdateWalking(float dt)
    {
        followTimer -= dt;
        if (followTimer <= 0f)
        {
            followTimer = 0.25f;
            for (int i = 1; i < Members.Count; i++)
            {
                Vector3 target = FollowPoint(i);
                float dist = Vector3.Distance(Members[i].transform.position, target);
                float speed = dist > FollowSpacing * 2f ? groupSpeed * 1.35f : groupSpeed;
                Members[i].WalkTo(target, speed);
            }
        }

        timer -= dt;
        if (timer > 0f && !Leader.HasArrived) return;

        if (lifetime <= 0f) Finished = true;
        else if (Random.value < manager.groupTalkChance) StartGathering(CurrentCentre());
        else StartWalking();
    }

    private Vector3 FollowPoint(int index)
    {
        Transform lead = Leader.transform;
        int row = (index + 1) / 2;
        float side = Members.Count == 2 ? 0f : (index % 2 == 1 ? -1f : 1f);

        Vector3 point = lead.position
                        - lead.forward * FollowSpacing * row
                        + lead.right * side * manager.MinSpacing * 0.6f;

        return manager.SamplePoint(point, 2f, out Vector3 hit) ? hit : lead.position;
    }

    private Vector3 CurrentCentre()
    {
        Vector3 sum = Vector3.zero;
        foreach (var m in Members) sum += m.transform.position;
        return sum / Members.Count;
    }

    private void StartGathering(Vector3 point)
    {
        phase = Phase.Gathering;
        center = manager.SamplePoint(point, 2f, out Vector3 c) ? c : point;

        int n = Members.Count;
        float spacing = Mathf.Max(manager.talkSpacing, manager.MinSpacing);
        float radius = n > 1 ? spacing / (2f * Mathf.Sin(Mathf.PI / n)) : 0f;
        float start = Random.value * 360f;
        float speed = Mathf.Max(groupSpeed, 1f);
        float longest = 0f;

        var slots = new List<Vector3>();
        for (int i = 0; i < n; i++)
        {
            float a = (start + 360f * i / n) * Mathf.Deg2Rad;
            Vector3 slot = center + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            if (!manager.SamplePoint(slot, 1f, out Vector3 s)) s = slot;
            slots.Add(s);
        }

        var unassigned = new List<NPCController>(Members);
        foreach (var slot in slots)
        {
            NPCController best = null;
            float bestDist = float.MaxValue;
            foreach (var m in unassigned)
            {
                float d = (m.transform.position - slot).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = m;
                }
            }

            unassigned.Remove(best);
            longest = Mathf.Max(longest, Mathf.Sqrt(bestDist));
            best.WalkTo(slot, speed, true);
        }

        timer = Mathf.Max(10f, longest / speed * 1.5f + 5f);
    }

    private void StartSettling()
    {
        phase = Phase.Settling;
        timer = manager.RandomIdleTime();
        foreach (var m in Members) m.IdleFacing(center, timer);
    }

    private void StartTalking()
    {
        phase = Phase.Talking;
        timer = manager.RandomTalkTime();
        speaker = -1;
        foreach (var m in Members) m.StartTalking(center);
        PickSpeaker();
    }

    private void PickSpeaker()
    {
        int next = Random.Range(0, Members.Count);
        if (Members.Count > 1 && next == speaker) next = (next + 1) % Members.Count;
        speaker = next;

        for (int i = 0; i < Members.Count; i++) Members[i].SetSpeaking(i == speaker);
        speakerTimer = manager.RandomSpeakerTime();
    }

    private bool AllArrived()
    {
        foreach (var m in Members)
            if (m.State != NPCState.Gathering || !m.HasArrived) return false;
        return true;
    }
}
