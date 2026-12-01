using UnityEngine;
using System.Collections.Generic;
using TMPro;

/// <summary>
/// Three-slot finished dessert stand. Place a completed dessert near an EMPTY pad
/// while still holding its cup/cone. It stays on display and a clean cup is restocked.
/// Put this on the PresentationStand root; no changes to the booth model are required.
/// </summary>
// Early, so restored desserts exist before WorldReveal collects the scene's renderers.
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public class IceCreamPresentationStand : MonoBehaviour
{
    [Header("References (created by the Ice Cream Club setup tool)")]
    public IceCreamGameplay gameplay;
    public Transform[] slots = new Transform[3];
    public TMP_Text countText;
    [Tooltip("The centre of the trash bin opening. Assigned by the existing Setup menu.")]
    public Transform trashOpening;
    [Range(0.10f, 0.35f)] public float trashDistance = 0.22f;

    [Header("Tuning")]
    [Range(0.12f, 0.45f)] public float placementRadius = 0.26f;
    [Min(0.06f)] public float checkInterval = 0.10f;
    [Tooltip("Allow an empty cup/cone or any partially finished dessert to be displayed. This takes priority over the old completion requirement.")]
    public bool acceptAnyContainer = true;
    [Tooltip("After lifting a displayed container, it cannot be placed again for this many seconds.")]
    [Min(0f)] public float replaceDelaySeconds = 2f;
    public bool requireToppingsFruitAndDecoration = false;
    public bool logPlacements = true;

    private readonly IceCreamInteractionItem[] displayed = new IceCreamInteractionItem[3];
    // Timed guard: previously players had to leave the whole stand area.
    // The picked-up item can return to any empty pad after 2 seconds.
    private readonly Dictionary<IceCreamInteractionItem, float> earliestReplacementTime =
        new Dictionary<IceCreamInteractionItem, float>();
    private float nextCheck;
    private IceCreamGripBridge gripBridge;
    public int Count { get; private set; }
    public bool IsFull => Count >= 3;

    private void Awake()
    {
        if (gameplay == null) gameplay = GetComponentInParent<IceCreamGameplay>();
        gripBridge = FindFirstObjectByType<IceCreamGripBridge>();
        UpdateCount();
    }

    private void Start() { RestoreDisplay(); }

    // Rebuilds what the player left here before going back to the initial room.
    private void RestoreDisplay()
    {
        if (gameplay == null || slots == null) return;
        for (int i = 0; i < displayed.Length && i < slots.Length; i++)
        {
            DessertRecord record = GameProgress.DisplayedDesserts[i];
            if (record == null || slots[i] == null || displayed[i] != null) continue;
            IceCreamInteractionItem cup = gameplay.FindFreeContainer(record.containerKey);
            if (cup == null)
            {
                Debug.LogWarning("[IceCreamStand] No container to rebuild slot " + (i + 1) + " (" + record.containerKey + ").", this);
                continue;
            }
            foreach (DessertStep step in record.steps) Replay(cup.dessert, step);
            Place(cup, i, true);
        }
    }

    private void Replay(IceCreamDessert dessert, DessertStep step)
    {
        switch (step.type)
        {
            case DessertStepType.Scoop: dessert.AddScoop(step.color, step.key); break;
            case DessertStepType.Sprinkles: dessert.TrySprinkle(step.key, step.seed); break;
            case DessertStepType.Addon:
                IceCreamInteractionItem addon = gameplay.FindFreeAddon(step.key);
                if (addon != null) dessert.TryAttach(addon);
                else Debug.LogWarning("[IceCreamStand] Could not find " + step.key + " to rebuild a dessert.", this);
                break;
        }
    }

    private static void SaveSlot(int index, IceCreamInteractionItem cup)
    {
        GameProgress.DisplayedDesserts[index] = new DessertRecord
        {
            containerKey = cup.itemKey,
            steps = cup.dessert != null ? new List<DessertStep>(cup.dessert.Steps) : new List<DessertStep>()
        };
    }

    // A displayed dessert remains a normal grabbable object. Removing it frees its slot.
    public void NotifyPickedUp(IceCreamInteractionItem cup)
    {
        for (int i = 0; i < displayed.Length; i++)
        {
            if (displayed[i] != cup) continue;
            displayed[i] = null;
            GameProgress.DisplayedDesserts[i] = null;
            earliestReplacementTime[cup] = Time.time + replaceDelaySeconds;
            Count = Mathf.Max(0, Count - 1);
            cup.transform.SetParent(gameplay != null ? gameplay.transform : transform.parent, true);
            UpdateCount();
            if (logPlacements) Debug.Log("[IceCreamStand] Slot " + (i + 1) + " freed by pickup.", this);
            return;
        }
    }

    private bool TryTrashPresentedDessert()
    {
        if (trashOpening == null || gameplay == null) return false;
        foreach (IceCreamInteractionItem cup in gameplay.Containers)
        {
            if (cup == null || !cup.Held) continue;
            IceCreamRestockable restock = cup.GetComponent<IceCreamRestockable>();
            if (restock == null || !restock.HasBeenPresented) continue;
            if (Vector3.Distance(cup.Point, trashOpening.position) > trashDistance) continue;
            if (gripBridge == null) gripBridge = FindFirstObjectByType<IceCreamGripBridge>();
            if (gripBridge != null)
            {
                gripBridge.DetachHeldItem(cup);
                gripBridge.UnregisterItem(cup);
            }
            NotifyPickedUp(cup); // Also handles a previously occupied slot, if needed.
            earliestReplacementTime.Remove(cup);
            Destroy(cup.gameObject);
            if (logPlacements) Debug.Log("[IceCreamStand] Dessert discarded in trash bin.", this);
            return true;
        }
        return false;
    }

    private void Update()
    {
        if (gameplay == null || Time.time < nextCheck) return;
        nextCheck = Time.time + checkInterval;
        if (TryTrashPresentedDessert()) return;
        if (IsFull) return;

        var containers = gameplay.Containers;
        for (int i = 0; i < containers.Count; i++)
        {
            IceCreamInteractionItem cup = containers[i];
            if (cup == null || cup.Consumed || !cup.Held) continue;
            // Use an explicit 2-second delay instead of requiring the player to
            // carry the dessert away from the display stand and bring it back.
            if (earliestReplacementTime.TryGetValue(cup, out float readyAt))
            {
                if (Time.time < readyAt) continue;
                earliestReplacementTime.Remove(cup);
            }
            if (!ReadyForDisplay(cup.dessert)) continue;

            int nearestSlot = -1;
            float nearestDistance = placementRadius;
            for (int k = 0; k < displayed.Length; k++)
            {
                if (displayed[k] != null || slots == null || k >= slots.Length || slots[k] == null) continue;
                float d = Vector3.Distance(cup.Point, slots[k].position);
                if (d < nearestDistance)
                {
                    nearestSlot = k;
                    nearestDistance = d;
                }
            }
            if (nearestSlot < 0) continue;
            Place(cup, nearestSlot);
            break;
        }
    }

    private bool ReadyForDisplay(IceCreamDessert dessert)
    {
        // Empty serving containers are valid finished-display objects for this booth.
        if (acceptAnyContainer) return true;
        if (dessert == null || !dessert.HasScoop) return false;
        if (!requireToppingsFruitAndDecoration) return true;
        return dessert.hasSprinkles && dessert.hasFruit && dessert.hasDecoration;
    }

    private void Place(IceCreamInteractionItem cup, int index, bool restoring = false)
    {
        // Restock BEFORE moving/consuming the original. Restockable preserves the
        // manually adjusted station pose and resets the clone's recipe visuals.
        IceCreamRestockable restock = cup.GetComponent<IceCreamRestockable>();
        if (restock != null && !restock.HasBeenPresented)
        {
            restock.RestockImmediately();
            restock.MarkPresented();
        }

        if (gripBridge == null) gripBridge = FindFirstObjectByType<IceCreamGripBridge>();
        if (gripBridge != null) gripBridge.DetachHeldItem(cup);
        if (cup.grab != null && cup.grab.enabled) cup.grab.enabled = false;
        Rigidbody body = cup.GetComponent<Rigidbody>();
        if (body != null)
        {
            if (!body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            body.isKinematic = true;
            body.useGravity = false;
        }
        // Keep the root grab collider active: the player must be able to pick this up later.
        Collider grabCollider = cup.GetComponent<Collider>();
        if (grabCollider != null) grabCollider.enabled = true;

        Transform slot = slots[index];
        Transform root = cup.transform;
        root.SetParent(slot, true);
        root.SetPositionAndRotation(slot.position, slot.rotation);
        // Imported OBJ pivots differ between cups and cones. Align the visible
        // base to the pad surface instead of guessing their mesh origins.
        Renderer[] renderers = cup.GetComponentsInChildren<Renderer>(true);
        float bottom = float.PositiveInfinity;
        foreach (Renderer r in renderers)
            if (r != null && r.enabled) bottom = Mathf.Min(bottom, r.bounds.min.y);
        if (!float.IsInfinity(bottom))
            root.position += Vector3.up * (slot.position.y - bottom + 0.005f);

        displayed[index] = cup;
        SaveSlot(index, cup);
        Count++;
        UpdateCount();
        if (restoring) return; // no sound or tutorial progress for a rebuilt dessert
        if (gameplay != null) gameplay.PlayPickupSound();
        IceCreamTutorial tutorial = gameplay.GetComponent<IceCreamTutorial>();
        if (tutorial != null) tutorial.NotifyPresented();
        if (logPlacements) Debug.Log("[IceCreamStand] Dessert placed in slot " + (index + 1) + "/3", this);
    }

    private void UpdateCount()
    {
        if (countText != null)
            countText.text = "FINISHED ICE CREAM   " + Count + " / 3";
    }
}
