using UnityEngine;

[RequireComponent(typeof(Collider))]
public class TableTennisAI : MonoBehaviour
{
    [Header("Where to send the ball (player's side)")]
    [SerializeField] private Transform targetArea;
    [SerializeField] private Vector2 targetAreaSize = new Vector2(1.2f, 1.0f);

    [Header("Shot speed (sideways, meters per second)")]
    [SerializeField] private float minShotSpeed = 3.5f;
    [SerializeField] private float maxShotSpeed = 5f;

    [Header("Serve Toss")]
    [SerializeField] private float tossSpeed = 2.6f;
    [SerializeField] private float strikeHeight = 0.12f;

    [Header("Other")]
    [SerializeField] private float cooldown = 0.2f;
    [SerializeField] private bool showDebugTarget = true;

    public event System.Action BallReturned;
    public event System.Action<float> ServeStarted;
    public event System.Action Served;

    public bool IsServing => serving;

    private float lastReturnTime = -1f;
    private bool serving;

    private Quaternion FlatRotation => Quaternion.Euler(0f, targetArea.eulerAngles.y, 0f);

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Ball")) return;
        if (serving) return;
        if (Time.time - lastReturnTime < cooldown) return;

        Rigidbody ball = other.attachedRigidbody;
        if (ball == null) return;

        Vector3 towardPlayer = targetArea.position - transform.position;
        towardPlayer.y = 0f;
        if (Vector3.Dot(ball.linearVelocity, towardPlayer) > 0f) return;

        lastReturnTime = Time.time;

        Vector3 target = GetRandomTargetPoint();
        float speed = Random.Range(minShotSpeed, maxShotSpeed);

        // BallGravity ballGravity = ball.GetComponent<BallGravity>();
        // float gravity = ballGravity != null ? -ballGravity.Gravity.y : -Physics.gravity.y;

        ball.linearVelocity = GetLaunchVelocity(ball.position, target, speed, 9.8f);
        ball.angularVelocity = Vector3.zero;

        PlayHitSound();
        BallReturned?.Invoke();
    }

    /// <summary>Places the ball at 'from' and launches it at a random spot on the player's side.</summary>
    public void Serve(Rigidbody ball, Vector3 from)
    {
        ball.isKinematic = false;
        ball.linearVelocity = Vector3.zero;
        ball.angularVelocity = Vector3.zero;
        ball.position = from;
        ball.transform.position = from;

        ball.linearVelocity = GetLaunchVelocity(from, GetRandomTargetPoint(), minShotSpeed, 9.8f);
        lastReturnTime = Time.time;
        PlayHitSound();
    }

    private static void PlayHitSound()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.OpponentPaddleHit);
    }

    public void TossAndServe(Rigidbody ball, Vector3 from)
    {
        if (serving || ball == null) return;
        StartCoroutine(TossRoutine(ball, from));
    }

    public void CancelServe()
    {
        StopAllCoroutines();
        serving = false;
    }

    private System.Collections.IEnumerator TossRoutine(Rigidbody ball, Vector3 from)
    {
        serving = true;

        ball.isKinematic = false;
        ball.linearVelocity = Vector3.zero;
        ball.angularVelocity = Vector3.zero;
        ball.position = from;
        ball.transform.position = from;
        ball.linearVelocity = Vector3.up * tossSpeed;

        float gravity = -Physics.gravity.y;
        float peak = tossSpeed * tossSpeed / (2f * gravity);
        float fall = Mathf.Max(0f, peak - strikeHeight);
        float duration = tossSpeed / gravity + Mathf.Sqrt(2f * fall / gravity);

        ServeStarted?.Invoke(duration);

        float timer = 0f;
        while (timer < duration)
        {
            yield return new WaitForFixedUpdate();
            timer += Time.fixedDeltaTime;
        }

        serving = false;
        Serve(ball, ball.position);
        Served?.Invoke();
    }

    private Vector3 GetRandomTargetPoint()
    {
        Vector3 localPoint = new Vector3(
            Random.Range(-targetAreaSize.x / 2f, targetAreaSize.x / 2f),
            0f,
            Random.Range(-targetAreaSize.y / 2f, targetAreaSize.y / 2f));

        Vector3 target = targetArea.position + FlatRotation * localPoint;

        if (showDebugTarget)
            Debug.DrawRay(target, Vector3.up * 0.3f, Color.red, 2f);

        return target;
    }

    private Vector3 GetLaunchVelocity(Vector3 start, Vector3 target, float speed, float gravity)
    {
        Vector3 flatDistance = target - start;
        flatDistance.y = 0f;

        float distance = flatDistance.magnitude;
        if (distance < 0.01f) return Vector3.up;   

        float time = distance / speed;

        Vector3 velocity = flatDistance / time;

        float heightDifference = target.y - start.y;
        velocity.y = heightDifference / time + 0.5f * gravity * time;

        return velocity;
    }

    private void OnDrawGizmosSelected()
    {
        if (targetArea == null) return;

        Gizmos.color = Color.cyan;
        Gizmos.matrix = Matrix4x4.TRS(targetArea.position, FlatRotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(targetAreaSize.x, 0.01f, targetAreaSize.y));
    }
}