using UnityEngine;

public class TableTennisNet : MonoBehaviour
{
    [SerializeField] private float dropPush = 0.3f;
    [SerializeField] private float soundCooldown = 0.2f;

    private float lastSoundTime = -1f;

    public event System.Action BallHitNet;

    private void OnCollisionEnter(Collision collision)
    {
        if (!collision.collider.CompareTag("Ball")) return;

        Rigidbody ball = collision.rigidbody;
        if (ball == null) return;

        if (AudioManager.Instance != null && Time.time - lastSoundTime >= soundCooldown)
        {
            lastSoundTime = Time.time;
            AudioManager.Instance.PlayOneShot(SoundID.BallHitNet);
        }

        Vector3 side = transform.forward;
        if (Vector3.Dot(ball.position - transform.position, side) < 0f)
            side = -side;

        side.y = 0f;         
        side.Normalize();    

        ball.linearVelocity = side * dropPush;
        ball.angularVelocity = Vector3.zero;

        BallHitNet?.Invoke();
    }
}