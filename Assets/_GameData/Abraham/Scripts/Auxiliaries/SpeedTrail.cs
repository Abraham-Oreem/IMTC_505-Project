using UnityEngine;

[RequireComponent(typeof(TrailRenderer))]
public class SpeedTrail : MonoBehaviour
{
    [SerializeField] private float minSpeed = 1.5f;

    [SerializeField] private float jumpDistance = 0.5f;

    private TrailRenderer trail;
    private Vector3 lastPosition;
    private float smoothedSpeed;

    private void Awake()
    {
        trail = GetComponent<TrailRenderer>();
        lastPosition = transform.position;
        trail.emitting = false;
    }

    private void LateUpdate()
    {
        Vector3 position = transform.position;
        float distance = Vector3.Distance(position, lastPosition);
        lastPosition = position;

        if (distance > jumpDistance)
        {
            trail.Clear();
            smoothedSpeed = 0f;
            return;
        }

        float speed = Time.deltaTime > 0f ? distance / Time.deltaTime : 0f;

        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, 0.3f);

        trail.emitting = smoothedSpeed > minSpeed;
    }
}