using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Booth-local gameplay; does not change GameManager, ClubID, ClubData or the prefab meshes.
/// Both hands use normal XR Grip to hold two objects at the same time.
/// Contact uses small, editable proximity markers instead of fragile OnTriggerEnter collision.
/// </summary>
[DisallowMultipleComponent]
public class IceCreamGameplay : MonoBehaviour
{
    [Header("Tuning (meters)")]
    [Tooltip("Maximum vertical deviation of spoon HEAD from the ice cream surface.")]
    [Range(0.025f, 0.15f)] public float touchDistance = 0.075f;
    [Tooltip("Horizontal contact radius within each flavor tub (meter).")]
    [Range(0.07f, 0.19f)] public float flavorContactRadius = 0.145f;
    [Range(0.06f, 0.25f)] public float depositDistance = 0.135f;
    [Range(0.06f, 0.30f)] public float pourDistance = 0.20f;
    [Range(0.06f, 0.30f)] public float decorationDistance = 0.155f;
    [Header("Shaking")]
    [Range(0.08f, 0.6f)] public float shakeDistanceNeeded = 0.17f;
    [Range(0.1f, 1f)] public float invertedThreshold = 0.65f;
    public float gestureTimeout = 0.7f;
    public float scoopCooldown = 0.45f;
    [Header("Interaction Sounds (drag AudioClips here)")]
    [Tooltip("Used for grabbing props, placing a dessert on the display stand, and showing/hiding the tutorial.")]
    public AudioClip pickupSound;
    [Tooltip("Played once when the scoop head successfully collects a flavor.")]
    public AudioClip scoopSound;
    [Tooltip("Played once when shaking a topping bottle successfully adds sprinkles.")]
    public AudioClip sprinkleSound;
    [Tooltip("Played when a scoop is deposited or fruit/decoration is attached to a dessert.")]
    public AudioClip placeSound;
    [Range(0f, 1f)] public float sfxVolume = 0.75f;
    [Tooltip("Relative volume of Place only. 0.5 = half of the other interaction sounds.")]
    [Range(0f, 1f)] public float placeVolumeMultiplier = 0.5f;

    [Header("Debug")]
    public bool verboseLogs = false;

    private AudioSource sfxSource;

    // One booth-local, 2D AudioSource for all four short interaction clips.
    // Uses a separate child so we never change existing AudioSources in the scene.
    private void EnsureAudioSource()
    {
        if (sfxSource != null) return;
        Transform child = transform.Find("IceCream_InteractionAudio");
        if (child == null)
        {
            GameObject audioObject = new GameObject("IceCream_InteractionAudio");
            child = audioObject.transform;
            child.SetParent(transform, false);
        }
        sfxSource = child.GetComponent<AudioSource>();
        if (sfxSource == null) sfxSource = child.gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f; // non-spatial; easy to hear in Quest 2
    }

    private void PlaySound(AudioClip clip, float volumeMultiplier = 1f)
    {
        if (clip == null || sfxVolume <= 0f || volumeMultiplier <= 0f) return;
        EnsureAudioSource();
        sfxSource.PlayOneShot(clip, sfxVolume * Mathf.Clamp01(volumeMultiplier));
    }

    public void PlayPickupSound() { PlaySound(pickupSound); }
    public void PlayScoopSound() { PlaySound(scoopSound); }
    public void PlaySprinkleSound() { PlaySound(sprinkleSound); }
    public void PlayPlaceSound() { PlaySound(placeSound, placeVolumeMultiplier); }

    private readonly List<IceCreamInteractionItem> items = new List<IceCreamInteractionItem>();
    private readonly List<IceCreamInteractionItem> cups = new List<IceCreamInteractionItem>();
    private readonly List<IceCreamInteractionItem> flavors = new List<IceCreamInteractionItem>();
    private readonly List<IceCreamInteractionItem> shakers = new List<IceCreamInteractionItem>();
    private readonly List<IceCreamInteractionItem> addons = new List<IceCreamInteractionItem>();
    public IReadOnlyList<IceCreamInteractionItem> Containers => cups;
    private IceCreamTutorial tutorial;
    private IceCreamInteractionItem scoop;
    private bool scoopLoaded;
    private Color loadedColor;
    private string loadedFlavor;
    private float nextScoopAllowed;

    public void RegisterItem(IceCreamInteractionItem item)
    {
        if (item == null || items.Contains(item)) return;
        items.Add(item);
        switch (item.role)
        {
            case IceCreamInteractionItem.Role.Container:
                cups.Add(item);
                item.dessert = item.GetComponent<IceCreamDessert>();
                if (item.dessert != null) item.dessert.Initialize(item.interactionPoint);
                break;
            case IceCreamInteractionItem.Role.FlavorTub: flavors.Add(item); break;
            case IceCreamInteractionItem.Role.Scoop: scoop = item; break;
            case IceCreamInteractionItem.Role.Shaker: shakers.Add(item); break;
            case IceCreamInteractionItem.Role.Fruit:
            case IceCreamInteractionItem.Role.Decoration: addons.Add(item); break;
        }
    }

    /// <summary>An unused cup or cone at its station. Falls back to another of the same kind.</summary>
    public IceCreamInteractionItem FindFreeContainer(string key)
    {
        IceCreamInteractionItem sameKind = null;
        foreach (IceCreamInteractionItem cup in cups)
        {
            if (!IsFree(cup) || cup.dessert == null || cup.dessert.HasScoop) continue;
            if (cup.itemKey == key) return cup;
            if (sameKind == null && KindOf(cup.itemKey) == KindOf(key)) sameKind = cup;
        }
        return sameKind;
    }

    /// <summary>An unused fruit or decoration at its station.</summary>
    public IceCreamInteractionItem FindFreeAddon(string key)
    {
        foreach (IceCreamInteractionItem item in addons)
            if (IsFree(item) && item.itemKey == key) return item;
        return null;
    }

    private static bool IsFree(IceCreamInteractionItem item)
    {
        if (item == null || item.Consumed || item.Held) return false;
        IceCreamRestockable restock = item.GetComponent<IceCreamRestockable>();
        return restock == null || (!restock.IsSpent && !restock.HasBeenPresented);
    }

    // "PaperCup_172" -> "PaperCup"
    private static string KindOf(string key) => string.IsNullOrEmpty(key) ? string.Empty : key.Split('_')[0];

    public bool DiscardLoadedScoopBall(bool requireHeld = true)
    {
        if (scoop == null || !scoopLoaded || (requireHeld && !scoop.Held)) return false;
        Transform visual = scoop.transform.Find("IceCream_ScoopBall");
        if (visual != null)
        {
            // B drops the unfinished ball physically; the flavor tubs remain unlimited.
            visual.SetParent(null, true);
            // CreatePrimitive's initial Collider was removed asynchronously when the
            // ball was created, so add a fresh one explicitly for the dropped ball.
            visual.gameObject.AddComponent<SphereCollider>();
            Rigidbody ballBody = visual.gameObject.AddComponent<Rigidbody>();
            ballBody.mass = 0.05f;
            ballBody.useGravity = true;
            ballBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Destroy(visual.gameObject, 3f);
        }
        scoopLoaded = false;
        nextScoopAllowed = Time.time + 0.18f;
        Log("Discarded scoop ball, ready to choose another flavor.");
        return true;
    }

    private struct ShakeState { public Vector3 previous; public float distance; public float time; }
    private readonly Dictionary<EntityId, ShakeState> shakeStates = new Dictionary<EntityId, ShakeState>();

    private void Awake()
    {
        foreach (IceCreamInteractionItem item in GetComponentsInChildren<IceCreamInteractionItem>(true))
            RegisterItem(item);
        if (scoop == null || cups.Count == 0 || flavors.Count == 0)
            Debug.LogWarning("Ice Cream: Gameplay must be on the whole Booth root.", this);
    }

    private void Update()
    {
        if (tutorial == null) tutorial = GetComponent<IceCreamTutorial>();
        HandleScoop();
        HandleShakers();
        HandleAddons();
    }

    private void HandleScoop()
    {
        if (scoop == null || !scoop.Held) return;
        Vector3 tip = scoop.Point;
        if (!scoopLoaded && Time.time >= nextScoopAllowed)
        {
            foreach (IceCreamInteractionItem tub in flavors)
            {
                if (tub == null) continue;
                // Use actual SCOOP HEAD (tip marker) inside the flavor surface area.
                // Hand/controller position is never used for scoop-to-flavor contact.
                Vector3 delta = tip - tub.Point;
                float vertical = Mathf.Abs(Vector3.Dot(delta, tub.transform.up));
                float horizontal = Vector3.ProjectOnPlane(delta, tub.transform.up).magnitude;
                if (vertical > touchDistance || horizontal > flavorContactRadius) continue;
                // Scoop cannot pick another flavor while already loaded.
                scoopLoaded = true;
                loadedColor = tub.flavorColor;
                loadedFlavor = tub.itemKey;
                Transform existing = scoop.transform.Find("IceCream_ScoopBall");
                if (existing == null)
                {
                    GameObject ball = IceCreamVisualFactory.Sphere("IceCream_ScoopBall", scoop.transform,
                        scoop.transform.InverseTransformPoint(tip) + Vector3.up * 0.016f,
                        0.118f, loadedColor);
                }
                scoop.Vibrate(0.45f, 0.11f);
                PlayScoopSound();
                if (tutorial != null) tutorial.NotifyScooped();
                Log("Scooped " + tub.itemKey);
                break;
            }
        }
        if (!scoopLoaded) return;
        IceCreamInteractionItem cup = ClosestHeldCup(tip, depositDistance, requireSpace: true);
        if (cup == null) return;
        cup.dessert.AddScoop(loadedColor, loadedFlavor);
        Transform ballVisual = scoop.transform.Find("IceCream_ScoopBall");
        if (ballVisual != null) Destroy(ballVisual.gameObject);
        scoopLoaded = false;
        nextScoopAllowed = Time.time + scoopCooldown;
        scoop.Vibrate(0.24f, 0.075f);
        cup.Vibrate(0.18f, 0.07f);
        PlayPlaceSound();
        if (tutorial != null) tutorial.NotifyDeposited();
        Log("Placed scoop " + cup.dessert.scoops + "/" + cup.dessert.maxScoops + " in " + cup.name);
    }

    private IceCreamInteractionItem ClosestHeldCup(Vector3 point, float maxDist, bool requireSpace = false)
    {
        IceCreamInteractionItem nearest = null;
        float best = maxDist;
        foreach (IceCreamInteractionItem cup in cups)
        {
            if (cup == null || !cup.Held || cup.dessert == null) continue;
            if (requireSpace ? !cup.dessert.CanAcceptScoop : !cup.dessert.HasScoop) continue;
            float d = Vector3.Distance(point, cup.dessert.TopWorld);
            if (d < best) { best = d; nearest = cup; }
        }
        return nearest;
    }

    private void HandleShakers()
    {
        foreach (IceCreamInteractionItem bottle in shakers)
        {
            if (bottle == null) continue;
            EntityId id = bottle.GetEntityId();
            ShakeState state;
            if (!shakeStates.TryGetValue(id, out state))
                state = new ShakeState { previous = bottle.Point, distance = 0f, time = Time.time };

            Vector3 now = bottle.Point;
            float delta = Vector3.Distance(now, state.previous);
            float elapsed = Time.time - state.time;
            bool inverted = Vector3.Dot(bottle.transform.up, Vector3.down) > invertedThreshold;
            IceCreamInteractionItem target = bottle.Held && inverted
                ? ClosestHeldCup(now, pourDistance) : null;

            if (target == null || target.dessert.hasSprinkles)
            {
                state.distance = 0;
                state.time = Time.time;
            }
            else
            {
                // Tiny controller jitter is ignored. Continuous purposeful movement is required.
                if (delta >= 0.007f && delta < 0.18f)
                {
                    if (elapsed > gestureTimeout) state.distance = 0;
                    state.distance += delta;
                    state.time = Time.time;
                }
                else if (elapsed > gestureTimeout)
                {
                    state.distance = 0;
                    state.time = Time.time;
                }
                if (state.distance >= shakeDistanceNeeded && target.dessert.TrySprinkle(bottle.itemKey))
                {
                    bottle.Vibrate(0.27f, 0.095f);
                    target.Vibrate(0.15f, 0.06f);
                    PlaySprinkleSound();
                    if (tutorial != null) tutorial.NotifySprinkled();
                    Log("Sprinkles: " + bottle.itemKey);
                    state.distance = 0;
                }
            }
            state.previous = now;
            shakeStates[id] = state;
        }
    }

    private void HandleAddons()
    {
        // A successful attachment immediately restocks a clone. Snapshot the count so
        // adding to this list during the update never invalidates an enumerator.
        int countAtStart = addons.Count;
        for (int i = 0; i < countAtStart; i++)
        {
            IceCreamInteractionItem item = addons[i];
            if (item == null || !item.Held) continue;
            IceCreamInteractionItem cup = ClosestHeldCup(item.Point, decorationDistance);
            if (cup == null) continue;
            bool valid = item.role == IceCreamInteractionItem.Role.Fruit
                ? !cup.dessert.hasFruit : !cup.dessert.hasDecoration;
            if (!valid) continue;
            item.Vibrate(0.19f, 0.06f);
            if (cup.dessert.TryAttach(item))
            {
                cup.Vibrate(0.16f, 0.06f);
                PlayPlaceSound();
                if (tutorial != null)
                {
                    if (item.role == IceCreamInteractionItem.Role.Fruit) tutorial.NotifyFruitAdded();
                    else tutorial.NotifyDecorationAdded();
                }
                Log("Attached " + item.itemKey + " to " + cup.name);
            }
        }
    }

    private void Log(string message)
    {
        if (verboseLogs) Debug.Log("[IceCreamGameplay] " + message, this);
    }
}
