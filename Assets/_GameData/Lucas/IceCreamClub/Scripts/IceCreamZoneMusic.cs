using UnityEngine;

/// <summary>
/// Loops background music while the VR headset is inside a BoxCollider.
/// Music rises non-linearly near the boundary and reaches full volume
/// after walking a short distance into the zone.
///
/// Does not depend on OnTriggerEnter/OnTriggerExit, so it works with
/// XR rigs that move the camera without a physics Rigidbody.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public class IceCreamZoneMusic : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AudioClip backgroundMusic;
    [Tooltip("Optional. Drag XR Origin > Camera Offset > Main Camera here. If empty, uses Camera.main.")]
    [SerializeField] private Transform playerHead;
    [SerializeField] private BoxCollider musicZone;

    [Header("Volume Inside the Zone")]
    [Range(0f, 1f)]
    [SerializeField] private float maximumVolume = 0.22f;

    [Tooltip("Distance walked inward from the nearest side of the Box Collider to reach full volume, in world metres.")]
    [Min(0.05f)]
    [SerializeField] private float fullVolumeAfterMeters = 0.8f;

    [Tooltip("Higher values make the music grow louder more quickly just after entering.")]
    [Range(1f, 6f)]
    [SerializeField] private float easeOutPower = 3f;

    [Header("Smooth Transitions")]
    [Tooltip("Approximate time in seconds for the music to reach the target volume.")]
    [Min(0.05f)]
    [SerializeField] private float fadeInSeconds = 0.35f;

    [Min(0.05f)]
    [SerializeField] private float fadeOutSeconds = 0.8f;

    private AudioSource musicSource;

    private void Awake()
    {
        if (musicZone == null)
            musicZone = GetComponent<BoxCollider>();

        // A separate source avoids modifying any audio already used by the booth.
        GameObject soundObject = new GameObject("IceCream_ZoneMusicAudio");
        soundObject.transform.SetParent(transform, false);

        musicSource = soundObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f; // 2D music: no additional distance attenuation.
        musicSource.volume = 0f;
        musicSource.clip = backgroundMusic;
    }

    private void Update()
    {
        if (musicZone == null || musicSource == null)
            return;

        if (playerHead == null)
        {
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
                playerHead = mainCamera.transform;
        }

        if (musicSource.clip != backgroundMusic)
            musicSource.clip = backgroundMusic;

        if (backgroundMusic == null || playerHead == null || !musicZone.enabled)
        {
            FadeToward(0f);
            return;
        }

        float depth = GetDepthInsideBoxInMeters(playerHead.position);
        float targetVolume = 0f;

        if (depth > 0f)
        {
            float t = Mathf.Clamp01(depth / Mathf.Max(0.05f, fullVolumeAfterMeters));
            float eased = 1f - Mathf.Pow(1f - t, easeOutPower);
            targetVolume = maximumVolume * eased;

            if (!musicSource.isPlaying)
                musicSource.Play();
        }

        FadeToward(targetVolume);
    }

    /// <summary>
    /// Returns the nearest side-wall distance within the collider's XZ footprint.
    /// A negative result means the headset is outside the box.
    /// The vertical dimension is checked for inclusion but does not affect volume.
    /// </summary>
    private float GetDepthInsideBoxInMeters(Vector3 worldPosition)
    {
        Vector3 localPoint = musicZone.transform.InverseTransformPoint(worldPosition);
        Vector3 offset = localPoint - musicZone.center;
        Vector3 half = musicZone.size * 0.5f;

        if (Mathf.Abs(offset.y) > half.y)
            return -1f;

        float xDistance = (half.x - Mathf.Abs(offset.x)) *
                          Mathf.Abs(musicZone.transform.lossyScale.x);
        float zDistance = (half.z - Mathf.Abs(offset.z)) *
                          Mathf.Abs(musicZone.transform.lossyScale.z);

        return Mathf.Min(xDistance, zDistance);
    }

    private void FadeToward(float targetVolume)
    {
        float seconds = targetVolume > musicSource.volume
            ? Mathf.Max(0.05f, fadeInSeconds)
            : Mathf.Max(0.05f, fadeOutSeconds);

        float changePerSecond = maximumVolume / seconds;
        musicSource.volume = Mathf.MoveTowards(
            musicSource.volume,
            targetVolume,
            changePerSecond * Time.deltaTime);

        if (targetVolume <= 0f && musicSource.volume <= 0.0001f && musicSource.isPlaying)
            musicSource.Stop();
    }

    private void OnDisable()
    {
        if (musicSource != null)
        {
            musicSource.Stop();
            musicSource.volume = 0f;
        }
    }
}
