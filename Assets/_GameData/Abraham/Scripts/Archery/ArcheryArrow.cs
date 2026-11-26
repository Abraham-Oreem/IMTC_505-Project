using System;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class ArcheryArrow : MonoBehaviour
{
    [SerializeField] private float length = 0.78f;
    [SerializeField] private LayerMask hitLayers = ~0;
    [SerializeField] private float penetration = 0.08f;
    [SerializeField] private float flightLifeTime = 8f;
    [SerializeField] private float stuckLifeTime = 30f;
    [SerializeField] private float killHeight = -5f;
    [SerializeField] private TrailRenderer trail;
    [SerializeField] private ParticleSystem hitParticle;
    [SerializeField] private float hitParticleOffset = 0.05f;

    public event Action<ArcheryArrow, ArcheryTarget, int> Landed;

    public bool IsFlying => flying;

    private Rigidbody rb;
    private Transform ignoreRoot;
    private bool flying;
    private bool stuck;
    private float timer;
    private Vector3 lastTip;

    private Vector3 Tip => transform.position + transform.forward * length;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = true;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        if (trail != null)
        {
            trail.emitting = false;
            trail.Clear();
        }

        if (hitParticle != null)
            hitParticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    public void Launch(Vector3 velocity, Transform ignore)
    {
        ignoreRoot = ignore;
        flying = true;
        stuck = false;
        timer = 0f;

        rb.isKinematic = false;
        rb.linearVelocity = velocity;
        rb.angularVelocity = Vector3.zero;

        if (velocity.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(velocity);

        lastTip = Tip;

        if (trail != null)
        {
            trail.Clear();
            trail.emitting = true;
        }
    }

    private void FixedUpdate()
    {
        if (!flying) return;

        Vector3 tip = Tip;
        Vector3 travel = tip - lastTip;
        float distance = travel.magnitude;

        if (distance > 0.0001f && TryFindHit(lastTip, travel / distance, distance, out RaycastHit hit))
        {
            Stick(hit, travel / distance);
            return;
        }

        lastTip = tip;

        Vector3 velocity = rb.linearVelocity;
        if (velocity.sqrMagnitude > 0.01f)
            rb.MoveRotation(Quaternion.LookRotation(velocity));
    }

    private void Update()
    {
        timer += Time.deltaTime;

        if (flying && (timer > flightLifeTime || transform.position.y < killHeight))
            Destroy(gameObject);
        else if (stuck && timer > stuckLifeTime)
            Destroy(gameObject);
    }

    private bool TryFindHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit result)
    {
        result = default;
        RaycastHit[] hits = Physics.RaycastAll(origin, direction, distance, hitLayers, QueryTriggerInteraction.Ignore);
        float closest = float.MaxValue;
        bool found = false;

        foreach (RaycastHit hit in hits)
        {
            if (ignoreRoot != null && hit.collider.transform.IsChildOf(ignoreRoot)) continue;
            if (hit.collider.transform.IsChildOf(transform)) continue;
            if (hit.collider.CompareTag("Player")) continue;

            if (hit.distance < closest)
            {
                closest = hit.distance;
                result = hit;
                found = true;
            }
        }

        return found;
    }

    private void Stick(RaycastHit hit, Vector3 direction)
    {
        flying = false;
        stuck = true;
        timer = 0f;

        if (trail != null)
            trail.emitting = false;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.None;

        transform.rotation = Quaternion.LookRotation(direction);
        transform.position = hit.point + direction * penetration - direction * length;

        ArcheryTarget target = hit.collider.GetComponentInParent<ArcheryTarget>();
        if (target != null)
            transform.SetParent(target.transform, true);

        if (hitParticle != null)
        {
            hitParticle.transform.SetPositionAndRotation(hit.point - direction * hitParticleOffset, Quaternion.LookRotation(direction));
            hitParticle.Play(true);
        }

        int points = target != null ? target.RegisterHit(hit.point) : 0;
        Landed?.Invoke(this, target, points);
    }
}
