using System.Collections.Generic;
using UnityEngine;

public class ArcheryClub : ClubBase
{
    [Header("Archery")]
    [SerializeField] private ArcheryBow bow;
    [SerializeField] private HandInteractor bowHand;
    [SerializeField] private ArcheryTarget target;
    [SerializeField] private int pointsToWin = 15;
    [SerializeField] private int maxArrowsInWorld = 10;

    private int score;
    private int arrowsShot;
    private int hits;
    private int lastPoints = -1;

    private readonly Queue<ArcheryArrow> arrows = new Queue<ArcheryArrow>();

    private bool Scoring => state == ClubState.Active || state == ClubState.Complete;

    protected override void Start()
    {
        base.Start();

        if (bow != null) bow.ArrowShot += OnArrowShot;
        if (target != null) target.Hit += OnTargetHit;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (bow != null) bow.ArrowShot -= OnArrowShot;
        if (target != null) target.Hit -= OnTargetHit;
    }

    protected override void StartActivity()
    {
        score = 0;
        arrowsShot = 0;
        hits = 0;
        lastPoints = -1;

        ClearArrows();
        GiveBow();
        ShowScorePanel();
    }

    protected override bool MusicStartsWithChallenge => true;

    protected override bool LocksPlayer => false;

    protected override int[] CaptureProgress() => new[] { score, arrowsShot, hits };

    protected override void RestoreProgress(int[] values)
    {
        if (values.Length > 0) score = values[0];
        if (values.Length > 1) arrowsShot = values[1];
        if (values.Length > 2) hits = values[2];
    }

    protected override bool CheckCompletion() => score >= pointsToWin;

    protected override void OnPlayerEnterZone()
    {
        base.OnPlayerEnterZone();

        if (state == ClubState.Active)
        {
            GiveBow();
            ShowScorePanel();
        }
    }

    protected override void OnPlayerExitZone()
    {
        base.OnPlayerExitZone();

        if (bow == null) return;

        if (bow.IsHeld && AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.ItemReturn);

        bow.ReturnToRack();
    }

    protected override string GetCompletionBody()
    {
        return $"{base.GetCompletionBody()}\n\nYou scored {score} points with {arrowsShot} arrow{(arrowsShot == 1 ? "" : "s")}!\n" +
               "Keep shooting for a higher score, or teleport away to leave.";
    }

    private void OnArrowShot(ArcheryArrow arrow)
    {
        if (!HasInteracted) MarkInteracted();

        arrows.Enqueue(arrow);
        while (arrows.Count > maxArrowsInWorld)
        {
            ArcheryArrow oldest = arrows.Dequeue();
            if (oldest != null) Destroy(oldest.gameObject);
        }

        arrow.Landed += OnArrowLanded;

        if (!Scoring) return;

        arrowsShot++;
        ShowScorePanel();
    }

    private void OnArrowLanded(ArcheryArrow arrow, ArcheryTarget hitTarget, int points)
    {
        if (points > 0 || state != ClubState.Active || !PlayerInZone) return;

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.Miss);
    }

    private void OnTargetHit(int points, Vector3 position)
    {
        if (!Scoring) return;

        lastPoints = points;
        if (points > 0)
        {
            score += points;
            hits++;
        }

        ShowScorePanel();
    }

    private void GiveBow()
    {
        if (bow == null || bowHand == null) return;
        if (bow.IsHeld || bowHand.IsHoldingSomething) return;

        bow.ReturnToRack();
        bowHand.ForceGrab(bow);
    }

    private void ClearArrows()
    {
        while (arrows.Count > 0)
        {
            ArcheryArrow arrow = arrows.Dequeue();
            if (arrow != null) Destroy(arrow.gameObject);
        }
    }

    private string LastShotText()
    {
        if (lastPoints < 0) return "";
        if (lastPoints == 0) return "Last shot: Missed the rings!";
        if (target != null && lastPoints == target.MaxPoints) return $"Last shot: Bullseye! +{lastPoints}";
        return $"Last shot: +{lastPoints}";
    }

    private void ShowScorePanel()
    {
        if (!PlayerInZone) return;

        bool done = state == ClubState.Complete;
        int remaining = Mathf.Max(0, pointsToWin - score);
        string stats = $"Arrows: {arrowsShot}   Hits: {hits}\n{LastShotText()}";

        string body = done
            ? $"Score: {score}\n{stats}\n\nChallenge complete! Keep shooting for a higher score."
            : $"Score: {score} / {pointsToWin}\n{stats}\n\nScore {remaining} more point{(remaining == 1 ? "" : "s")} to complete the challenge.";

        ShowPanel(data.title, body, data.logo, done ? "Free play" : "Good luck!");
    }
}
