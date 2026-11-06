using UnityEngine;

public class TableTennisNet : MonoBehaviour
{
    [SerializeField] private float dropPush = 0.3f;

    public event System.Action BallHitNet;

    private void OnCollisionEnter(Collision collision)
    {
        if (!collision.collider.CompareTag("Ball")) return;

        Rigidbody ball = collision.rigidbody;
        if (ball == null) return;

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