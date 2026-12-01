using System;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class BeanBagRespawn : MonoBehaviour
{
    [Tooltip("Layers that count as 'the floor'. Touching these sends the bag back.")]
    [SerializeField] private LayerMask floorLayers;

    [Tooltip("Seconds to wait on the floor before respawning")]
    [SerializeField] private float respawnDelay = 0.75f;

    [Tooltip("Safety net: respawn if the bag falls below this height")]
    [SerializeField] private float killHeight = -5f;

    [Tooltip("Respawn a bag that has sat still away from its start spot (e.g. on the board) for this long. 0 = off")]
    [SerializeField] private float idleRespawnTime = 4f;

    public event Action<BeanBagRespawn> Respawned;
    public event Action<BeanBagRespawn> HitFloor;

    private Rigidbody rb;
    private GrabbableObject grabbable;
    private Vector3 startPosition;
    private Quaternion startRotation;
    private Coroutine pending;
    private float idleTimer;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        grabbable = GetComponent<GrabbableObject>();
        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (pending != null) return;
        if (grabbable != null && grabbable.IsHeld) return;
        if ((floorLayers.value & (1 << collision.gameObject.layer)) == 0) return;

        pending = StartCoroutine(RespawnAfterDelay());
        HitFloor?.Invoke(this);
    }

    private void Update()
    {
        if (pending != null) return;

        if (transform.position.y < killHeight)
        {
            Respawn();
            return;
        }

        bool restingAwayFromStart = idleRespawnTime > 0f
            && (grabbable == null || !grabbable.IsHeld)
            && rb.linearVelocity.sqrMagnitude < 0.01f
            && (transform.position - startPosition).sqrMagnitude > 0.25f;

        idleTimer = restingAwayFromStart ? idleTimer + Time.deltaTime : 0f;
        if (idleTimer >= idleRespawnTime)
            Respawn();
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);

        if (grabbable == null || !grabbable.IsHeld)
            Respawn();

        pending = null;
    }

    public void Respawn()
    {
        if (grabbable != null && grabbable.IsHeld)
            grabbable.ForceRelease();

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = startPosition;
        rb.rotation = startRotation;
        transform.SetPositionAndRotation(startPosition, startRotation);
        idleTimer = 0f;

        Respawned?.Invoke(this);
    }
}
