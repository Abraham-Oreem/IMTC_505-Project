using System.Collections.Generic;
using UnityEngine;

public class CornholeClub : ClubBase
{
    [Header("Cornhole")]
    [Tooltip("The trigger inside the hole (plays the particle when a bag drops in)")]
    [SerializeField] private HitSound holeTrigger;
    [SerializeField] private string beanBagTag = "BeanBag";
    [SerializeField] private int bagsToWin = 4;

    [Tooltip("All bean bags; they return to their start spot when they hit the floor")]
    [SerializeField] private List<BeanBagRespawn> beanBags = new List<BeanBagRespawn>();

    private int score;

    private readonly HashSet<GameObject> scoredThisThrow = new HashSet<GameObject>();

    protected override void Start()
    {
        base.Start();

        if (holeTrigger != null)
            holeTrigger.Played += OnHolePlayed;

        foreach (BeanBagRespawn bag in beanBags)
            if (bag != null) bag.Respawned += OnBagRespawned;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (holeTrigger != null)
            holeTrigger.Played -= OnHolePlayed;

        foreach (BeanBagRespawn bag in beanBags)
            if (bag != null) bag.Respawned -= OnBagRespawned;
    }

    protected override void OnActivityAccepted()
    {
        base.OnActivityAccepted();
    }

    protected override void StartActivity()
    {
        score = 0;
        scoredThisThrow.Clear();

        foreach (BeanBagRespawn bag in beanBags)
            if (bag != null) bag.Respawn();

        ShowScorePanel();
    }

    protected override bool CheckCompletion() => score >= bagsToWin;

    protected override void OnPlayerEnterZone()
    {
        base.OnPlayerEnterZone();

        if (state == ClubState.Active)
            ShowScorePanel();
    }

    protected override string GetCompletionBody()
    {
        return $"{base.GetCompletionBody()}\n\nYou landed {score} bag{(score == 1 ? "" : "s")} in the hole!\n" +
               "Keep throwing for a higher score, or teleport away to leave.";
    }

    private void OnHolePlayed(Collider other, string tag)
    {
        if (tag != beanBagTag) return;
        if (state != ClubState.Active && state != ClubState.Complete) return;

        GameObject bag = other.attachedRigidbody != null ? other.attachedRigidbody.gameObject : other.gameObject;
        if (!scoredThisThrow.Add(bag)) return;

        score++;

        ShowScorePanel();
    }

    private void OnBagRespawned(BeanBagRespawn bag)
    {
        scoredThisThrow.Remove(bag.gameObject);
    }

    private void ShowScorePanel()
    {
        if (!PlayerInZone) return;

        bool done = state == ClubState.Complete;
        string body = done
            ? $"Score: {score}\n\nChallenge complete! Keep throwing for a higher score."
            : $"Score: {score} / {bagsToWin}\n\nSink {bagsToWin - score} more bag{(bagsToWin - score == 1 ? "" : "s")} to complete the challenge.";

        ShowPanel(data.title, body, data.logo, done ? "Free play" : "Good luck!");
    }
}
