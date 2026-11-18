using System.Collections.Generic;
using UnityEngine;

public class NPCGroup
{
    private enum Phase { Walking, Gathering, Settling, Talking }

    public readonly List<NPCController> Members = new List<NPCController>();
    public NPCController Leader => Members.Count > 0 ? Members[0] : null;

    private readonly NPCManager manager;
    private Phase phase;
    private float timer;
    private float followTimer;
    private float speakerTimer;
    private float groupSpeed;
    private int speaker = -1;
    private Vector3 center;

    public NPCGroup(NPCManager owner)
    {
        manager = owner;
    }

    public void Add(NPCController npc)
    {
        Members.Add(npc);
    }

    public void Begin()
    {
        if (Members.Count == 0) return;

        groupSpeed = float.MaxValue;
        foreach (var m in Members) groupSpeed = Mathf.Min(groupSpeed, m.BaseSpeed);

        for (int i = 0; i < Members.Count; i++)
            Members[i].SetWalkingPriority(20 + i * 5);

        if (Random.value < 0.5f) StartGathering();
        else StartWalking();
    }

    public void Tick(float dt)
    {
        Members.RemoveAll(m => m == null);
        if (Members.Count == 0) return;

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

        if (Random.value < manager.groupTalkChance) StartGathering();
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

    private void StartGathering()
    {
        phase = Phase.Gathering;
        timer = 10f;

        Vector3 sum = Vector3.zero;
        foreach (var m in Members) sum += m.transform.position;
        center = sum / Members.Count;
        if (manager.SamplePoint(center, 2f, out Vector3 c)) center = c;

        int n = Members.Count;
        float spacing = Mathf.Max(manager.talkSpacing, manager.MinSpacing);
        float radius = n > 1 ? spacing / (2f * Mathf.Sin(Mathf.PI / n)) : 0f;
        float start = Random.value * 360f;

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
                if (d < bestDist) { bestDist = d; best = m; }
            }
            unassigned.Remove(best);
            best.WalkTo(slot, Mathf.Max(groupSpeed, 1f), true);
        }
    }

    private float FollowSpacing => Mathf.Max(manager.followDistance, manager.MinSpacing);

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
            if (!m.HasArrived) return false;
        return true;
    }
}
