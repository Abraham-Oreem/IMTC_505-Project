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

    [Header("Other")]
    [SerializeField] private float cooldown = 0.2f;
    [SerializeField] private bool showDebugTarget = true;

    public event System.Action BallReturned;

    private float lastReturnTime = -1f;

    private Quaternion FlatRotation => Quaternion.Euler(0f, targetArea.eulerAngles.y, 0f);

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Ball")) return;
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