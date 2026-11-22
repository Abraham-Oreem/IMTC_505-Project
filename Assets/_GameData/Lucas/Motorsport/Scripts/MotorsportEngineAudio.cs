using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Two-layer, stationary cockpit engine sound for MotorsportCockpitController.
/// Idle loops whenever the player is seated. The accelerator loop starts at
/// time zero on every fresh right-trigger press, grows louder with trigger
/// depth, and fades out when released. Both stop after exiting the car.
///
/// Attach this component to the SAME MotorsportBooth object that already has
/// MotorsportCockpitController. Does not change the existing controller.
/// </summary>
public class MotorsportEngineAudio : MonoBehaviour
{
    [Header("Existing Cockpit")]
    [Tooltip("MotorsportCockpitController on this MotorsportBooth. Auto-found if left empty.")]
    [SerializeField] private MotorsportCockpitController cockpit;

    [Header("Drag in your two WAV AudioClips")]
    [SerializeField] private AudioClip idleClip;
    [SerializeField] private AudioClip throttleClip;

    [Header("Volume / Mixing")]
    [Range(0f, 1f)] [SerializeField] private float idleVolume = 0.45f;
    [Range(0f, 1f)] [SerializeField] private float throttleMaxVolume = 0.80f;
    [Tooltip("How much idle volume is reduced at full throttle. 0 = no reduction; 1 = fully muted.")]
    [Range(0f, 1f)] [SerializeField] private float idleDucking = 0.70f;
    [Tooltip("1 = linear trigger-to-volume curve; greater than 1 = quieter at small trigger presses.")]
    [Min(0.1f)] [SerializeField] private float throttleVolumeExponent = 1.0f;
    [Tooltip("How rapidly volume changes, in volume units per second. 5 gives a short, smooth transition.")]
    [Min(0.1f)] [SerializeField] private float volumeChangePerSecond = 5f;

    [Header("Trigger Press / Release")]
    [Tooltip("Trigger must pass this value to start the accelerator sound.")]
    [Range(0.01f, 0.5f)] [SerializeField] private float pressThreshold = 0.06f;
    [Tooltip("Trigger dropping below this value ends the press and fades the accelerator sound out.")]
    [Range(0f, 0.4f)] [SerializeField] private float releaseThreshold = 0.03f;
    [Tooltip("Editor-only: hold R for full throttle after pressing E to enter the car.")]
    [SerializeField] private bool keyboardTestingInEditor = true;

    [Header("Optional: existing AudioSources (leave empty to create automatically)")]
    [SerializeField] private AudioSource idleSource;
    [SerializeField] private AudioSource throttleSource;

    private bool wasSeated;
    private bool triggerHeld;
    private bool warnedMissingCockpit;

    private void Awake()
    {
        FindCockpit();

        if (idleSource == null)
            idleSource = gameObject.AddComponent<AudioSource>();
        if (throttleSource == null)
            throttleSource = gameObject.AddComponent<AudioSource>();

        SetupSource(idleSource, idleClip);
        SetupSource(throttleSource, throttleClip);
    }

    private static void SetupSource(AudioSource source, AudioClip clip)
    {
        if (source == null) return;
        source.clip = clip;
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f; // 2D audio, heard consistently from cockpit
        source.dopplerLevel = 0f;
        source.volume = 0f;
        source.Stop();
    }

    private void FindCockpit()
    {
        if (cockpit != null) return;
        cockpit = GetComponent<MotorsportCockpitController>();
        if (cockpit == null)
            cockpit = GetComponentInParent<MotorsportCockpitController>();
    }

    private void Update()
    {
        if (cockpit == null)
        {
            FindCockpit();
            if (cockpit == null && !warnedMissingCockpit)
            {
                Debug.LogWarning("MotorsportEngineAudio: no MotorsportCockpitController found. Attach this script to MotorsportBooth.", this);
                warnedMissingCockpit = true;
            }
            return;
        }

        if (!cockpit.IsSeated)
        {
            if (wasSeated) StopForExit();
            return;
        }

        if (!wasSeated) StartForEntry();

        float throttle = 0f;
        if (GameManager.Instance != null && GameManager.Instance.VRInput != null)
            throttle = Mathf.Clamp01(GameManager.Instance.VRInput.RightTrigger);

#if UNITY_EDITOR
        if (keyboardTestingInEditor && Keyboard.current != null && Keyboard.current.rKey.isPressed)
            throttle = 1f;
#endif

        // Separate thresholds prevent retriggers from minor analog stick/trigger noise.
        if (!triggerHeld && throttle >= pressThreshold)
        {
            triggerHeld = true;
            if (throttleSource != null && throttleSource.clip != null)
            {
                throttleSource.Stop();  // replay from zero on EVERY new press
                throttleSource.time = 0f;
                throttleSource.volume = 0f;
                throttleSource.Play();
            }
        }
        else if (triggerHeld && throttle <= releaseThreshold)
        {
            triggerHeld = false;
        }

        float targetIdle = idleVolume * (1f - idleDucking * throttle);
        float normalizedPress = Mathf.InverseLerp(releaseThreshold, 1f, throttle);
        float targetThrottle = triggerHeld
            ? throttleMaxVolume * Mathf.Pow(normalizedPress, throttleVolumeExponent)
            : 0f;
        float step = volumeChangePerSecond * Time.deltaTime;

        if (idleSource != null)
            idleSource.volume = Mathf.MoveTowards(idleSource.volume, targetIdle, step);
        if (throttleSource != null)
        {
            throttleSource.volume = Mathf.MoveTowards(throttleSource.volume, targetThrottle, step);
            if (!triggerHeld && throttleSource.isPlaying && throttleSource.volume <= 0.001f)
                throttleSource.Stop();
        }
    }

    private void StartForEntry()
    {
        wasSeated = true;
        triggerHeld = false;

        // Pick up clips added/replaced in Inspector before this session.
        if (idleSource != null)
        {
            idleSource.clip = idleClip;
            idleSource.loop = true;
            idleSource.volume = idleVolume;
            if (idleClip != null)
            {
                idleSource.Stop();
                idleSource.Play();
            }
        }
        if (throttleSource != null)
        {
            throttleSource.Stop();
            throttleSource.clip = throttleClip;
            throttleSource.loop = true;
            throttleSource.volume = 0f;
        }
        if (idleClip == null || throttleClip == null)
            Debug.LogWarning("MotorsportEngineAudio: assign BOTH Idle Clip and Throttle Clip in Inspector.", this);
    }

    private void StopForExit()
    {
        wasSeated = false;
        triggerHeld = false;
        if (idleSource != null)
        {
            idleSource.Stop();
            idleSource.volume = 0f;
        }
        if (throttleSource != null)
        {
            throttleSource.Stop();
            throttleSource.volume = 0f;
        }
    }

    private void OnDisable()
    {
        StopForExit();
    }
}
