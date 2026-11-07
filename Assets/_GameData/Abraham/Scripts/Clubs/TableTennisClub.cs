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

    [Header("Rally Timing")]
    [SerializeField] private float firstServeDelay = 2f;
    [SerializeField] private float serveDelay = 1.25f;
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
    private float serveTimer = -1f;
    private float stallTimer;
    private bool freePlay;

    private GrabbableObject ballGrab;

    private bool ShouldPlay =>
        PlayerInZone && (state == ClubState.Active || (state == ClubState.Complete && freePlay));

    protected override void Start()
    {
        base.Start();

        if (ball != null) ballGrab = ball.GetComponent<GrabbableObject>();
        if (ai != null) ai.BallReturned += OnBallReturned;
        if (net != null) net.BallHitNet += OnBallHitNet;
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();

        if (ai != null) ai.BallReturned -= OnBallReturned;
        if (net != null) net.BallHitNet -= OnBallHitNet;
    }

    protected override void StartActivity()
    {
        returns = 0;
        misses = 0;
        rally = 0;
        bestRally = 0;
        freePlay = false;

        GivePaddle();
        QueueServe(firstServeDelay);
        ShowScorePanel();
    }

    protected override bool CheckCompletion() => returns >= returnsToWin;

    protected override void Complete()
    {
        freePlay = false;
        ballLive = false;
        serveTimer = -1f;
        base.Complete();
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
        QueueServe(serveDelay);
        ShowScorePanel();
    }

    protected override void OnPlayerEnterZone()
    {
        base.OnPlayerEnterZone();

        if (state == ClubState.Active)
        {
            ShowScorePanel();
            QueueServe(serveDelay);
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
        serveTimer = -1f;
    }

    protected override void Update()
    {
        base.Update();

        if (!ShouldPlay || ball == null) return;

        // Player is holding the ball: wait until they let go.
        if (ballGrab != null && ballGrab.IsHeld)
        {
            ballLive = false;
            if (serveTimer < 0f) QueueServe(serveDelay);
            return;
        }

        if (serveTimer >= 0f)
        {
            serveTimer -= Time.deltaTime;
            if (serveTimer <= 0f) Serve();
            return;
        }

        if (ballLive && IsBallDead())
            RegisterMiss();
    }

    // ---------- Rally ----------

    private void Serve()
    {
        serveTimer = -1f;
        if (ai == null || servePoint == null) return;

        ai.Serve(ball, servePoint.position);
        ballLive = true;
        stallTimer = 0f;
    }

    private void QueueServe(float delay)
    {
        ballLive = false;
        serveTimer = delay;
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

        returns++;
        rally++;
        bestRally = Mathf.Max(bestRally, rally);
        stallTimer = 0f;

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
        rally = 0;
        QueueServe(serveDelay);
        ShowScorePanel();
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
        if (done) body += "\n\nChallenge complete! Free play.";

        ShowPanel(data.title, body, data.logo, done ? "Free play" : "Good luck!");
    }
}
