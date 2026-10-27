using UnityEngine;

public class PaddleHitter : MonoBehaviour
{
    [SerializeField] private float bounciness = 0.8f;    
    [SerializeField, Range(0f, 1f)] private float bounceAmount = 1f;  
    [SerializeField] private float maxBallSpeed = 12f;   
    [SerializeField] private float hitCooldown = 0.1f;   

    private readonly VelocityTracker tracker = new VelocityTracker(4);
    private float lastHitTime = -1f;

    private void FixedUpdate()
    {
        tracker.Track(transform.position, Time.fixedDeltaTime);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Ball")) return;
        if (Time.time - lastHitTime < hitCooldown) return;

        Rigidbody ball = other.attachedRigidbody;
        if (ball == null) return;

        Vector3 paddleVelocity = tracker.GetVelocity();

        Vector3 normal = transform.forward;
        if (Vector3.Dot(ball.position - transform.position, normal) < 0f)
            normal = -normal;

        Vector3 relative = ball.linearVelocity - paddleVelocity;

        float into = Vector3.Dot(relative, normal);
        if (into >= 0f) return;

        Vector3 bounced = relative - (1f + bounciness) * into * normal;
        Vector3 newVelocity = bounced * bounceAmount + paddleVelocity;

        ball.linearVelocity = Vector3.ClampMagnitude(newVelocity, maxBallSpeed);
        ball.angularVelocity = Vector3.zero;

        lastHitTime = Time.time;
    }
}