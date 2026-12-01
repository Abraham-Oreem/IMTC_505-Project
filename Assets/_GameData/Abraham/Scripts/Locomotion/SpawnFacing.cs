using UnityEngine;

/// <summary>
/// Makes the player start out looking the way the XR Origin points in the editor, whichever way
/// they are physically facing. Turns the rig around the head, so the player's position is kept.
/// </summary>
[DefaultExecutionOrder(1000)]
public class SpawnFacing : MonoBehaviour
{
    [SerializeField] private Transform head;
    [Tooltip("Keeps correcting this long after the first tracked pose, while tracking settles.")]
    [SerializeField] private float settleTime = 0.15f;

    private float spawnYaw;
    private float trackedSince = -1f;

    private void Awake()
    {
        spawnYaw = transform.eulerAngles.y;
        if (head == null) head = GetComponentInChildren<Camera>().transform;
    }

    private void OnEnable() => Application.onBeforeRender += Align;
    private void OnDisable() => Application.onBeforeRender -= Align;

    private void LateUpdate() => Align();

    // After head tracking has been applied, so the first visible frame is already correct.
    [BeforeRenderOrder(1000)]
    private void Align()
    {
        // Exactly identity means the headset pose has not arrived yet.
        if (head == null || head.localRotation == Quaternion.identity) return;

        if (trackedSince < 0f) trackedSince = Time.unscaledTime;

        transform.RotateAround(head.position, Vector3.up, Mathf.DeltaAngle(HeadYaw(head), spawnYaw));

        if (Time.unscaledTime - trackedSince >= settleTime) enabled = false;
    }

    /// <summary>Which way a head faces horizontally, also when looking almost straight up or down.</summary>
    public static float HeadYaw(Transform head)
    {
        Vector3 facing = head.forward;
        if (facing.y < -0.9f) facing = head.up;
        else if (facing.y > 0.9f) facing = -head.up;

        return Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
    }
}