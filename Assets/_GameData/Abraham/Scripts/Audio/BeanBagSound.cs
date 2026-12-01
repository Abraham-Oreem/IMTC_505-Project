using UnityEngine;

[RequireComponent(typeof(GrabbableObject))]
public class BeanBagSound : MonoBehaviour
{
    [SerializeField] private Transform board;

    [Header("Throw")]
    [SerializeField] private float minThrowSpeed = 1f;
    [SerializeField] private float fullThrowSpeed = 5f;

    [Header("Board Hit")]
    [SerializeField] private float minHitSpeed = 0.5f;
    [SerializeField] private float fullHitSpeed = 5f;
    [SerializeField] private float hitCooldown = 0.3f;

    [SerializeField, Range(0f, 1f)] private float minVolume = 0.35f;

    private GrabbableObject grabbable;
    private float lastHitTime = -1f;

    private void Awake()
    {
        grabbable = GetComponent<GrabbableObject>();
    }

    private void OnEnable()
    {
        grabbable.Grabbed += OnGrabbed;
        grabbable.Released += OnReleased;
    }

    private void OnDisable()
    {
        grabbable.Grabbed -= OnGrabbed;
        grabbable.Released -= OnReleased;
    }

    private void OnGrabbed()
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayOneShot(SoundID.Grab);
    }

    private void OnReleased(Vector3 velocity)
    {
        Play(SoundID.Throw, velocity.magnitude, minThrowSpeed, fullThrowSpeed);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (board == null || !collision.collider.transform.IsChildOf(board)) return;
        if (Time.time - lastHitTime < hitCooldown) return;

        if (Play(SoundID.BagHitBoard, collision.relativeVelocity.magnitude, minHitSpeed, fullHitSpeed))
            lastHitTime = Time.time;
    }

    private bool Play(SoundID id, float speed, float minSpeed, float fullSpeed)
    {
        if (speed < minSpeed || AudioManager.Instance == null) return false;

        float strength = Mathf.InverseLerp(minSpeed, fullSpeed, speed);
        AudioManager.Instance.PlayOneShot(id, Mathf.Lerp(minVolume, 1f, strength));
        return true;
    }
}
