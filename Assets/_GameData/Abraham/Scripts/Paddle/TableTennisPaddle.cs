using UnityEngine;

public class TableTennisPaddle : GrabbableObject
{
    [SerializeField] private Collider grabCollider;

    private Vector3 startPosition;
    private Quaternion startRotation;

    protected override void Awake()
    {
        base.Awake();

        startPosition = transform.position;
        startRotation = transform.rotation;
    }

    public override void OnGrab(HandInteractor hand)
    {
        base.OnGrab(hand);

        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.Grab);

        rb.detectCollisions = true;    
        grabCollider.enabled = false;  
    }

    public override void OnRelease(Vector3 velocity)
    {
        base.OnRelease(velocity);
        grabCollider.enabled = true;   
    }

    public void ReturnToTable()
    {
        ForceRelease();

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        rb.position = startPosition;
        rb.rotation = startRotation;
        transform.SetPositionAndRotation(startPosition, startRotation);
    }
}