using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Motorsport exhibit club. ClubBase handles entering the zone, showing
/// instructions, transitioning to Active, and reporting completion.
/// </summary>
public class MotorsportClub : ClubBase
{
    [Header("Motorsport Completion")]
    [SerializeField, Min(1)] private int requiredUniqueParts = 6;

    private readonly HashSet<string> viewedPartIds = new HashSet<string>();
    private MotorsportPartSelector selector;
    private CampusMenu campusMenu;
    private bool completionDismissed;
    private bool allIntroductionsClosed;

    [Header("Entrance Hotspot")]
    [SerializeField] private Transform entranceHotspot;
    [SerializeField, Min(0.1f)] private float entranceRadius = 0.8f;
    private BoxCollider exhibitZone;
    private Camera entranceCamera;
    private MotorsportCockpitController cockpit;
    private MotorsportExhibitControls exhibitControls;
    [Header("Background Music")]
    [SerializeField] private AudioClip backgroundMusic;
    [SerializeField, Range(0f, 1f)] private float backgroundMusicVolume = 0.18f;
    public bool IsInsideExhibit => PlayerInZone;

    private AudioSource backgroundMusicSource;

    // Dedicated local source; does not register music with AudioManager.
    private void UpdateBackgroundMusic(bool inside)
    {
        if (!inside || backgroundMusic == null)
        {
            StopBackgroundMusic();
            return;
        }

        if (backgroundMusicSource == null)
        {
            backgroundMusicSource = gameObject.AddComponent<AudioSource>();
            backgroundMusicSource.playOnAwake = false;
            backgroundMusicSource.loop = true;
            backgroundMusicSource.spatialBlend = 0f;
        }
        if (backgroundMusicSource.clip != backgroundMusic)
        {
            backgroundMusicSource.Stop();
            backgroundMusicSource.clip = backgroundMusic;
        }
        backgroundMusicSource.volume = backgroundMusicVolume;
        if (!backgroundMusicSource.isPlaying) backgroundMusicSource.Play();
    }

    private void StopBackgroundMusic()
    {
        if (backgroundMusicSource != null && backgroundMusicSource.isPlaying)
            backgroundMusicSource.Stop();
    }

    private void OnDisable()
    {
        StopBackgroundMusic();
    }

    protected override void OnDestroy()
    {
        StopBackgroundMusic();
        base.OnDestroy();
    }


    protected override void Start()
    {
        selector = GetComponent<MotorsportPartSelector>();
        campusMenu = FindFirstObjectByType<CampusMenu>();
        exhibitZone = GetComponent<BoxCollider>();
        cockpit = GetComponent<MotorsportCockpitController>();
        exhibitControls = GetComponent<MotorsportExhibitControls>();
        base.Start();
    }

    public bool IsMenuOpen
    {
        get
        {
            if (campusMenu == null) campusMenu = FindFirstObjectByType<CampusMenu>();
            return campusMenu != null && campusMenu.IsOpen;
        }
    }

    // The completion panel is modal until B dismisses it. Visitors can then
    // continue exploring and use the optional cockpit even after completion.
    public bool CanInteract => isActiveAndEnabled && PlayerInZone && !IsMenuOpen &&
        (State == ClubState.Active || (State == ClubState.Complete && completionDismissed));

    // The large existing collider is an exhibit boundary, not the intro trigger.
    // Evaluate the tracked head instead of the XR Origin, so teleporting directly
    // onto the hotspot and real-world walking behave consistently.
    protected override void OnPlayerEnterZone() { }
    protected override void OnPlayerExitZone() { }

    protected override void Update()
    {
        if (entranceCamera == null)
        {
            var manager = GameManager.Instance;
            if (manager != null && manager.player != null)
                entranceCamera = manager.player.GetComponentInChildren<Camera>();
            if (entranceCamera == null) entranceCamera = Camera.main;
        }

        if (entranceCamera != null && exhibitZone != null)
        {
            Vector3 head = entranceCamera.transform.position;
            Vector3 local = exhibitZone.transform.InverseTransformPoint(head) - exhibitZone.center;
            Vector3 half = exhibitZone.size * 0.5f;
            bool inExhibit = exhibitZone.enabled && Mathf.Abs(local.x) <= half.x &&
                Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;

            if (cockpit != null && cockpit.IsSeated && PlayerInZone) inExhibit = true;

            UpdateBackgroundMusic(inExhibit);

            if (PlayerInZone && !inExhibit)
            {
                if (exhibitControls != null) exhibitControls.LeaveExhibit();
                base.OnPlayerExitZone();
            }
            else if (!PlayerInZone && inExhibit && !IsMenuOpen)
            {
                bool atEntrance = entranceHotspot == null;
                if (entranceHotspot != null)
                {
                    Vector3 delta = head - entranceHotspot.position;
                    delta.y = 0f;
                    atEntrance = delta.sqrMagnitude <= entranceRadius * entranceRadius;
                }

                // Once instructions are complete, the entire original exhibit
                // remains available for car-part inspection and the cockpit.
                if (State == ClubState.Active || atEntrance)
                {
                    if (State == ClubState.Complete) completionDismissed = false;
                    base.OnPlayerEnterZone();
                }
            }
        }
        else
        {
            StopBackgroundMusic();
        }
        base.Update();
    }

    protected override void OnCompletionDismissed()
    {
        completionDismissed = true;
    }


    // An exhibition does not need to lock the player at a fixed playing zone.
    // Remove this override and assign Playing Zone if your design requires that.
    protected override void OnActivityAccepted()
    {
    }

    protected override void OnInstructionsCompleted()
    {
        if (exhibitControls != null) exhibitControls.SetDark(true);
    }

    protected override void StartActivity()
    {
        viewedPartIds.Clear();
        allIntroductionsClosed = false;
        Debug.Log("Motorsport Club: exploration started.");
    }

    /// <summary>
    /// To be called by a future interactive car-part component when its
    /// information panel has actually been opened.
    /// </summary>
    public void RegisterPartViewed(string partId)
    {
        if (!HasInteracted) MarkInteracted();

        if (state != ClubState.Active || string.IsNullOrWhiteSpace(partId))
            return;

        viewedPartIds.Add(partId);
        Debug.Log($"Motorsport: viewed {viewedPartIds.Count}/{requiredUniqueParts} unique parts.");
    }

    // Only an explicit close of a part introduction can complete exploration.
    // Opening the sixth part leaves spotlight mode active for reading.
    public void RegisterPartClosed()
    {
        if (state != ClubState.Active || viewedPartIds.Count < requiredUniqueParts) return;
        allIntroductionsClosed = true;
        if (exhibitControls != null) exhibitControls.SetDark(false);
    }

    protected override void Complete()
    {
        if (exhibitControls != null) exhibitControls.SetDark(false);
        base.Complete();
    }

    protected override bool CheckCompletion()
    {
        // Let the sixth introduction remain readable before showing completion.
        return PlayerInZone && allIntroductionsClosed && viewedPartIds.Count >= requiredUniqueParts &&
            (selector == null || !selector.IsInfoOpen) && !IsMenuOpen;
    }
}
