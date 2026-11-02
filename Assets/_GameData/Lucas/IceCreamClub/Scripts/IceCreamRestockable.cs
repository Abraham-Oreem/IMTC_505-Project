using System.Collections;
using UnityEngine;

/// <summary>
/// Remembers the scene instance's ORIGINAL station pose (including the user's manual edits).
/// Tools return home; consumables fall, then a clean copy is stocked at the saved pose.
/// Does not modify a prefab asset or the booth geometry.
/// </summary>
[DisallowMultipleComponent]
public class IceCreamRestockable : MonoBehaviour
{
    [Min(0.1f)] public float despawnDelay = 3f;
    [Tooltip("If enabled, a released consumable passes through the booth's static counters on its way to the scene floor.")]
    public bool ignoreBoothCountersWhenDropped = true;

    private Transform stationParent;
    private Vector3 stationLocalPosition;
    private Quaternion stationLocalRotation;
    private Vector3 stationLocalScale;
    private bool homeRecorded;
    private bool spent;
    private bool hasBeenPresented;
    public bool HasBeenPresented => hasBeenPresented;
    public void MarkPresented() { hasBeenPresented = true; }

    public bool IsSpent => spent;

    private void Awake() { RememberHome(); }

    public void RememberHome(bool force = false)
    {
        if (homeRecorded && !force) return;
        stationParent = transform.parent;
        stationLocalPosition = transform.localPosition;
        stationLocalRotation = transform.localRotation;
        stationLocalScale = transform.localScale;
        homeRecorded = true;
    }

    public void ReturnHome()
    {
        RememberHome();
        if (spent) return;
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            // Unity 6 does not accept writing linearVelocity on a kinematic body.
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.useGravity = false;
        }
        transform.SetParent(stationParent, false);
        transform.localPosition = stationLocalPosition;
        transform.localRotation = stationLocalRotation;
        transform.localScale = stationLocalScale;
        Physics.SyncTransforms();
    }

    public void DropAndRestock()
    {
        RememberHome();
        if (spent) return;
        spent = true;

        // Released props are no longer candidates for Grip during their three-second fall.
        IceCreamInteractionItem item = GetComponent<IceCreamInteractionItem>();
        if (item != null)
        {
            IceCreamGripBridge bridge = FindFirstObjectByType<IceCreamGripBridge>();
            if (bridge != null) bridge.UnregisterItem(item);
        }

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.WakeUp();
        }
        if (ignoreBoothCountersWhenDropped)
            IgnoreStaticCounterCollisions();
        StartCoroutine(DespawnAndReplenish());
    }

    /// <summary>Called BEFORE fruit/decoration is attached to a dessert.</summary>
    public void RestockImmediately()
    {
        RememberHome();
        SpawnFreshCopy();
    }

    private IEnumerator DespawnAndReplenish()
    {
        yield return new WaitForSeconds(despawnDelay);
        if (!hasBeenPresented) SpawnFreshCopy();
        Destroy(gameObject);
    }

    private void SpawnFreshCopy()
    {
        // Instantiate the item itself (not the booth), preserving its existing model and colliders.
        GameObject next = Instantiate(gameObject);
        next.name = gameObject.name;
        next.transform.SetParent(stationParent, false);
        next.transform.localPosition = stationLocalPosition;
        next.transform.localRotation = stationLocalRotation;
        next.transform.localScale = stationLocalScale;

        var restock = next.GetComponent<IceCreamRestockable>();
        if (restock != null)
        {
            restock.spent = false;
            restock.hasBeenPresented = false;
            restock.RememberHome(true);
        }
        var rb = next.GetComponent<Rigidbody>();
        if (rb != null)
        {
            // Unity 6 does not accept writing linearVelocity on a kinematic body.
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
            rb.useGravity = false;
        }
        var item = next.GetComponent<IceCreamInteractionItem>();
        if (item != null)
        {
            // A used cup may have three scoops and decorations as children; never duplicate its recipe.
            if (item.role == IceCreamInteractionItem.Role.Container)
            {
                var dessert = next.GetComponent<IceCreamDessert>();
                if (dessert != null) dessert.ResetForRestock(item.interactionPoint);
                item.dessert = dessert;
            }
            var gameplay = GetComponentInParent<IceCreamGameplay>();
            if (gameplay == null) gameplay = FindFirstObjectByType<IceCreamGameplay>();
            if (gameplay != null) gameplay.RegisterItem(item);
            var bridge = FindFirstObjectByType<IceCreamGripBridge>();
            if (bridge != null) bridge.RegisterItem(item);
        }
        Physics.SyncTransforms();
    }

    private void IgnoreStaticCounterCollisions()
    {
        var itemColliders = GetComponentsInChildren<Collider>();
        IceCreamGameplay gameplay = GetComponentInParent<IceCreamGameplay>();
        if (gameplay == null) return;
        foreach (var other in gameplay.GetComponentsInChildren<Collider>())
        {
            if (other == null || !other.enabled || other.transform.IsChildOf(transform)) continue;
            // Exclude only static booth fixtures; keep floors and other dynamic items collidable.
            if (other.attachedRigidbody != null) continue;
            foreach (var ours in itemColliders)
                if (ours != null && ours.enabled) Physics.IgnoreCollision(ours, other, true);
        }
    }
}
