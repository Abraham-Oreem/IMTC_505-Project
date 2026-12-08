using UnityEngine;

/// <summary>
/// Table Tennis challenge: the AI serves, the player hits the ball back.
/// Every ball that reaches the AI's side counts as a successful return.
/// Return the ball <see cref="returnsToWin"/> times to complete the club.
/// </summary>
public class TableTennisClub : ClubBase
{
    [Header("Table Tennis")]
    [SerializeField] private Rigidbody ball;
    [SerializeField] private TableTennisAI ai;
    [SerializeField] private TableTennisNet net;
    [Tooltip("The table's collider; used to tell when the ball has dropped below the table")]
    [SerializeField] private Collider tableCollider;
    [Tooltip("Where the AI serves from (on the AI's end, above the table)")]
    [SerializeField] private Transform servePoint;
    [SerializeField] private int returnsToWin = 5;

    [Header("Paddle")]
    [Tooltip("If set, this paddle is put in the player's hand when the challenge starts")]
    [SerializeField] private TableTennisPaddle paddle;
    [SerializeField] private HandInteractor paddleHand;

    [Header("Haptics")]
    [SerializeField] private float serveHapticStrength = 0.25f;
    [SerializeField] private float returnHapticStrength = 0.45f;
    [SerializeField] private float missHapticStrength = 0.3f;

    [Header("Rally Timing")]
    [SerializeField] private float respawnDelay = 0.75f;
    [Tooltip("A ball that barely moves for this long is treated as dead")]
    [SerializeField] private float stallTime = 1.5f;
    [Tooltip("How far below the table top the ball can fall before it's a miss")]
    [SerializeField] private float missDropBelowTable = 0.25f;
    [Tooltip("How far (flat distance) from the table the ball can fly before it's a miss")]
    [SerializeField] private float outOfBoundsDistance = 4f;

    private int returns;
    private int misses;
    private int rally;
    private int bestRally;

    private bool ballLive;
    private bool awaitingServe;
    private float respawnTimer = -1f;
    private float stallTimer;
    private bool freePlay;

    private GrabbableObject ballGrab;

    private bool ShouldPlay =>
        PlayerInZone && (state == ClubState.Active || (state == ClubState.Complete && freePlay));

    protected override void Start()
    {
        base.Start();

        if (ball != null) ballGrab = ball.GetComponent<GrabbableObject>();
        if (ai != null)
        {
            ai.BallReturned += OnBallReturned;
            ai.Served += OnServed;
        }
        if (net != null) net.BallHitNet += OnBallHitNet;
        GameManager.Instance.VRInput.RightPrimaryPressed += OnServePressed;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (ai != null)
        {
            ai.BallReturned -= OnBallReturned;
            ai.Served -= OnServed;
        }
        if (net != null) net.BallHitNet -= OnBallHitNet;
        if (GameManager.Instance != null)
            GameManager.Instance.VRInput.RightPrimaryPressed -= OnServePressed;
    }

    protected override void StartActivity()
    {
        returns = 0;
        misses = 0;
        rally = 0;
        bestRally = 0;
        freePlay = false;

        GivePaddle();
        ResetBallForServe();
    }

    protected override bool MusicStartsWithChallenge => true;

    protected override bool LocksPlayer => false;

    protected override int[] CaptureProgress() => new[] { returns, misses, bestRally };

    protected override void RestoreProgress(int[] values)
    {
        if (values.Length > 0) returns = values[0];
        if (values.Length > 1) misses = values[1];
        if (values.Length > 2) bestRally = values[2];
        rally = 0;
    }

    protected override bool CheckCompletion() => returns >= returnsToWin;

    protected override void Complete()
    {
        freePlay = false;
        ballLive = false;
        awaitingServe = false;
        respawnTimer = -1f;
        base.Complete();
        PulseBothHands(0.9f, 0.1f, 3, 0.07f);
    }

    protected override string GetCompletionBody()
    {
        return $"{base.GetCompletionBody()}\n\nReturns: {returns}   Misses: {misses}   Best rally: {bestRally}\n" +
               "Press B to keep playing, or teleport away to leave.";
    }

    protected override void OnCompletionDismissed()
    {
        // Player chose to keep playing.
        freePlay = true;
        ResetBallForServe();
    }

    protected override void OnPlayerEnterZone()
    {
        base.OnPlayerEnterZone();

        if (state == ClubState.Active)
        {
            ResetBallForServe();
        }
        else if (state == ClubState.Complete)
        {
            freePlay = false;   // completion panel is showing again; wait for B
        }
    }

    protected override void OnPlayerExitZone()
    {
        base.OnPlayerExitZone();
        ballLive = false;
        awaitingServe = false;
        respawnTimer = -1f;
        if (ai != null) ai.CancelServe();
    }

    protected override void Update()
    {
        base.Update();

        if (!ShouldPlay || ball == null) return;

        // Player is holding the ball: wait until they let go.
        if (ballGrab != null && ballGrab.IsHeld)
        {
            if (ai != null && ai.IsServing) ai.CancelServe();
            ballLive = false;
            awaitingServe = false;
            respawnTimer = -1f;
            return;
        }

        if (respawnTimer >= 0f)
        {
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f) ResetBallForServe();
            return;
        }

        if (awaitingServe || (ai != null && ai.IsServing)) return;

        if (ballLive)
        {
            if (IsBallDead()) RegisterMiss();
        }
        else if (IsBallDead())
        {
            QueueRespawn();
        }
    }

    // ---------- Rally ----------

    private void OnServePressed()
    {
        if (!ShouldPlay || !awaitingServe) return;
        if (ai == null || servePoint == null || ai.IsServing) return;
        if (ballGrab != null && ballGrab.IsHeld) return;

        awaitingServe = false;
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.ServePress);
        ai.TossAndServe(ball, servePoint.position);
        HandInteractor hand = PaddleHolder();
        if (hand != null) hand.SendHaptic(serveHapticStrength, 0.04f);
        ShowScorePanel();
    }

    private void OnServed()
    {
        if (!ShouldPlay) return;

        ballLive = true;
        stallTimer = 0f;
        ShowScorePanel();
    }

    private void ResetBallForServe()
    {
        ballLive = false;
        respawnTimer = -1f;
        stallTimer = 0f;

        if (ball == null || servePoint == null) return;
        if (ballGrab != null && ballGrab.IsHeld) return;
        if (ai != null) ai.CancelServe();

        ball.linearVelocity = Vector3.zero;
        ball.angularVelocity = Vector3.zero;
        ball.isKinematic = true;
        ball.position = servePoint.position;
        ball.transform.position = servePoint.position;

        awaitingServe = true;
        ShowScorePanel();
    }

    private void QueueRespawn()
    {
        ballLive = false;
        awaitingServe = false;
        respawnTimer = respawnDelay;
    }

    private bool IsBallDead()
    {
        Vector3 pos = ball.position;

        if (tableCollider != null)
        {
            Bounds table = tableCollider.bounds;

            if (pos.y < table.max.y - missDropBelowTable)
                return true;

            Vector3 flat = pos - table.center;
            flat.y = 0f;
            if (flat.magnitude > outOfBoundsDistance)
                return true;
        }

        stallTimer = ball.linearVelocity.sqrMagnitude < 0.04f ? stallTimer + Time.deltaTime : 0f;
        return stallTimer >= stallTime;
    }

    private void OnBallReturned()
    {
        if (!ShouldPlay || !ballLive) return;

        if (!HasInteracted) MarkInteracted();
        returns++;
        rally++;
        bestRally = Mathf.Max(bestRally, rally);
        stallTimer = 0f;

        HandInteractor hand = PaddleHolder();
        if (hand != null) hand.SendHapticPattern(returnHapticStrength, 0.05f, 2, 0.05f);

        ShowScorePanel();
    }

    private void OnBallHitNet()
    {
        if (ShouldPlay && ballLive)
            RegisterMiss();
    }

    private void RegisterMiss()
    {
        misses++;
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.Miss);
        rally = 0;
        HandInteractor hand = PaddleHolder();
        if (hand != null) hand.SendHaptic(missHapticStrength, 0.18f);
        QueueRespawn();
        ShowScorePanel();
    }

    private HandInteractor PaddleHolder()
    {
        if (paddle != null && paddle.Holder != null) return paddle.Holder;
        return paddleHand;
    }

    private void GivePaddle()
    {
        if (paddle == null || paddleHand == null) return;
        if (paddle.IsHeld || paddleHand.IsHoldingSomething) return;

        paddle.ReturnToTable();
        paddleHand.ForceGrab(paddle);
    }

    // ---------- UI ----------

    private void ShowScorePanel()
    {
        if (!PlayerInZone) return;

        bool done = state == ClubState.Complete;
        string goal = done
            ? $"Returns: {returns}"
            : $"Returns: {returns} / {returnsToWin}";

        string body = $"{goal}\nMisses: {misses}\nRally: {rally}   Best: {bestRally}";
        if (awaitingServe) body += "\n\nPress A to have your opponent serve.";
        if (done) body += "\n\nChallenge complete! Free play.";

        ShowPanel(data.title, body, data.logo, done ? "Free play" : "Good luck!");
    }
}
