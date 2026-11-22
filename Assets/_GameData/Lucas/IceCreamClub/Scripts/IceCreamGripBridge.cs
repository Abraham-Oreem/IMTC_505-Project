using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Booth-only Grip adapter using the existing HandInteractor/InputManager.
/// The spoon has two different points: GripAnchor (handle) and ScoopTip (bowl).
/// The spoon coordinates below match the imported Unity model, NOT its raw OBJ axes.
/// No scene objects, booth furniture, or model meshes are rebuilt.
/// </summary>
[DisallowMultipleComponent]
public class IceCreamGripBridge : MonoBehaviour
{
    [Header("Direct touch grabbing")]
    [Range(0.005f, 0.12f)] public float grabReachMeters = 0.035f;
    public bool debugLogs = true;

    [Header("Scoop: hold HANDLE, scoop with BOWL")]
    [Tooltip("Quest controller tracking point can be slightly outside the visible handle.")]
    [Range(0.005f, 0.12f)] public float scoopGrabReachMeters = 0.055f;
    [Tooltip("Determine which end of the imported OBJ is the wide spoon bowl; this also handles Unity axis mirroring.")]
    public bool autoDetectScoopEnds = true;
    [Tooltip("Used only if automatic mesh detection is disabled or unavailable. Tick when the bowl is at local +X.")]
    public bool scoopHeadOnPositiveX = true;
    [Tooltip("Grip may start only on the handle side of this local X threshold, never on the bowl.")]
    public float scoopHandleRegionThreshold = 0.015f;
    [Tooltip("Distance from the spoon pivot to the handle gripping point (metres).")]
    [Range(0.10f, 0.28f)] public float scoopHandleOffset = 0.18f;
    [Tooltip("Distance from the spoon pivot to the centre of its bowl (metres).")]
    [Range(0.10f, 0.26f)] public float scoopHeadOffset = 0.17f;

    private InputManager input;
    private HandInteractor leftHand;
    private HandInteractor rightHand;
    private readonly List<IceCreamInteractionItem> candidates = new List<IceCreamInteractionItem>();
    private IceCreamGameplay gameplay;
    private bool effectiveHeadOnPositiveX = true;

    private struct HeldObject
    {
        public IceCreamInteractionItem item;
        public HandInteractor hand;
        public Vector3 localOffset;
        public Quaternion localRotation;
        public Transform gripAnchor;
    }
    private HeldObject leftHeld, rightHeld;

    private void Start()
    {
        gameplay = GetComponent<IceCreamGameplay>();
        candidates.Clear();
        foreach (var item in GetComponentsInChildren<IceCreamInteractionItem>(true))
        {
            RegisterItem(item);
            if (item.role != IceCreamInteractionItem.Role.FlavorTub && item.GetComponent<IceCreamRestockable>() == null)
                item.gameObject.AddComponent<IceCreamRestockable>();
        }
        ConfigureScoopMarkers();

        foreach (var hand in FindObjectsByType<HandInteractor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (hand.Hand == Hand.Left) leftHand = hand;
            else if (hand.Hand == Hand.Right) rightHand = hand;
        }
        if (leftHand == null || rightHand == null)
        {
            Debug.LogError("[IceCreamGrip] Missing HandInteractor on left/right controller.", this);
            return;
        }
        if (GameManager.Instance == null || GameManager.Instance.VRInput == null)
        {
            Debug.LogError("[IceCreamGrip] Missing GameManager VRInput.", this);
            return;
        }
        input = GameManager.Instance.VRInput;
        input.LeftGripPressed += LeftGripDown;
        input.RightGripPressed += RightGripDown;
        input.LeftGripReleased += LeftGripUp;
        input.RightGripReleased += RightGripUp;
        input.RightSecondaryPressed += DiscardWithB;
        Log("Ready; " + candidates.Count + " props, touch reach " + grabReachMeters +
            " m. Display desserts use visible model bounds for touch pickup; right B discards loaded scoop.");
    }

    private void OnDestroy()
    {
        if (input == null) return;
        input.LeftGripPressed -= LeftGripDown;
        input.RightGripPressed -= RightGripDown;
        input.LeftGripReleased -= LeftGripUp;
        input.RightGripReleased -= RightGripUp;
        input.RightSecondaryPressed -= DiscardWithB;
        input = null;
    }

    public void RegisterItem(IceCreamInteractionItem item)
    {
        if (item != null && item.role != IceCreamInteractionItem.Role.FlavorTub && !candidates.Contains(item))
            candidates.Add(item);
    }
    public void UnregisterItem(IceCreamInteractionItem item) { candidates.Remove(item); }

    // Used by the existing display stand when a finished dessert is put down or discarded.
    // It must NOT run Release(), which would drop/restock a finished cup.
    public void DetachHeldItem(IceCreamInteractionItem item)
    {
        if (leftHeld.item == item)
        {
            item.EndCustomHold(leftHeld.hand);
            leftHeld = default;
        }
        if (rightHeld.item == item)
        {
            item.EndCustomHold(rightHeld.hand);
            rightHeld = default;
        }
    }

    /// <summary>
    /// Set both endpoints on the ALREADY-EXISTING scoop object. The previous
    /// setup used the opposite X directions and made the controller hold the
    /// bowl while the handle detected ice cream. Correcting only the two
    /// markers keeps all user-adjusted model transforms and the original Grip
    /// wiring. Existing marker children are reused, not duplicated.
    /// </summary>
    private void ConfigureScoopMarkers()
    {
        foreach (IceCreamInteractionItem item in GetComponentsInChildren<IceCreamInteractionItem>(true))
        {
            if (item.role != IceCreamInteractionItem.Role.Scoop) continue;
            Transform root = item.transform;
            bool headPositive = scoopHeadOnPositiveX;
            if (autoDetectScoopEnds && TryDetectScoopHeadSide(item, out bool detectedHeadPositive))
                headPositive = detectedHeadPositive;
            effectiveHeadOnPositiveX = headPositive;
            Transform grip = FindOrCreateMarker(root, "IceCream_GripAnchor");
            Transform head = FindOrCreateMarker(root, "IceCream_ScoopTip");
            float sign = effectiveHeadOnPositiveX ? 1f : -1f;
            grip.localPosition = new Vector3(-sign * scoopHandleOffset, 0.052f, 0f);
            // Align scoop head with the controller +Z axis (away from the player).
            // Previously it pointed along -Z, back toward the player.
            grip.localRotation = Quaternion.Euler(0f, sign * 90f, 0f);
            head.localPosition = new Vector3(sign * scoopHeadOffset, 0.085f, 0f);
            head.localRotation = Quaternion.identity;
            item.interactionPoint = head;
            Log("Scoop configured: GripAnchor on HANDLE (local X=" +
                grip.localPosition.x.ToString("F3") + "), ScoopTip on BOWL (local X=" +
                head.localPosition.x.ToString("F3") + "). Auto-detect=" + autoDetectScoopEnds);
        }
    }

    // The scoop head is much wider than its handle. Compare mesh Z extents
    // near each X end in SPOON-local space, not raw OBJ coordinates. Unity's
    // imported mesh may reverse an axis, so this avoids another guessed flip.
    private static bool TryDetectScoopHeadSide(IceCreamInteractionItem item, out bool headPositive)
    {
        headPositive = true;
        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        var filters = item.GetComponentsInChildren<MeshFilter>(true);
        foreach (MeshFilter filter in filters)
        {
            if (filter.sharedMesh == null) continue;
            try
            {
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 point = item.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    minX = Mathf.Min(minX, point.x);
                    maxX = Mathf.Max(maxX, point.x);
                }
            }
            catch (UnityException) { return false; } // read/write disabled: use checkbox fallback
        }
        float width = maxX - minX;
        if (width < 0.25f || float.IsInfinity(width)) return false;
        float negativeLimit = minX + width * 0.30f;
        float positiveLimit = maxX - width * 0.30f;
        float negativeZ = 0f, positiveZ = 0f;
        foreach (MeshFilter filter in filters)
        {
            if (filter.sharedMesh == null) continue;
            try
            {
                foreach (Vector3 vertex in filter.sharedMesh.vertices)
                {
                    Vector3 point = item.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex));
                    if (point.x <= negativeLimit) negativeZ = Mathf.Max(negativeZ, Mathf.Abs(point.z));
                    if (point.x >= positiveLimit) positiveZ = Mathf.Max(positiveZ, Mathf.Abs(point.z));
                }
            }
            catch (UnityException) { return false; }
        }
        if (Mathf.Abs(negativeZ - positiveZ) < 0.012f) return false;
        headPositive = positiveZ > negativeZ;
        return true;
    }

    private static Transform FindOrCreateMarker(Transform parent, string name)
    {
        Transform marker = parent.Find(name);
        if (marker != null) return marker;
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    private void LeftGripDown() { leftHeld = TryGrab(leftHand, leftHeld); }
    private void RightGripDown() { rightHeld = TryGrab(rightHand, rightHeld); }
    private void LeftGripUp() { Release(ref leftHeld); }
    private void RightGripUp() { Release(ref rightHeld); }

    private void DiscardWithB()
    {
        // B is dedicated to discarding the scoop ball. X/Y control the tutorial.
        if (gameplay != null && gameplay.DiscardLoadedScoopBall())
        {
            if (rightHand != null) rightHand.SendHaptic(0.18f, 0.055f);
            Log("B pressed: discarded ball on scoop.");
        }
    }

    // On the stand a dessert can have an ice-cream stack and decorations well
    // above the original container collider. Check the displayed model, without
    // enlarging the grab range for tools, bottles or fresh containers.
    private static float DistanceToPresentedDessert(IceCreamInteractionItem item, Vector3 handPosition)
    {
        float nearest = float.PositiveInfinity;
        foreach (Renderer renderer in item.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
            float distance = Vector3.Distance(renderer.bounds.ClosestPoint(handPosition), handPosition);
            if (distance < nearest) nearest = distance;
        }
        // Fall back to the root collider if its visible meshes aren't available.
        if (float.IsPositiveInfinity(nearest))
        {
            Collider collider = item.GetComponent<Collider>();
            if (collider != null && collider.enabled)
                nearest = Vector3.Distance(collider.ClosestPoint(handPosition), handPosition);
        }
        return nearest;
    }

    private HeldObject TryGrab(HandInteractor hand, HeldObject existing)
    {
        if (hand == null || existing.item != null) return existing;
        IceCreamInteractionItem best = null;
        float closest = float.PositiveInfinity;
        Vector3 position = hand.transform.position;
        foreach (var item in candidates)
        {
            if (item == null || !item.isActiveAndEnabled || item.Consumed || item.Held) continue;
            var lifecycle = item.GetComponent<IceCreamRestockable>();
            if (lifecycle != null && lifecycle.IsSpent) continue;
            Collider collider = item.GetComponent<Collider>();
            // Placing a finished dessert on the stand moves the container root.
            // The original BoxCollider may still be offset from the VISIBLE cup,
            // especially when the user's OBJ pivots differ between cup and cone.
            // For displayed desserts, detect touching the actual visible parts.
            // All other props keep their existing, strict touch-collider test.
            bool presented = item.role == IceCreamInteractionItem.Role.Container &&
                lifecycle != null && lifecycle.HasBeenPresented;
            float d;
            if (presented)
            {
                d = DistanceToPresentedDessert(item, position);
            }
            else
            {
                if (collider == null || !collider.enabled) continue;
                d = Vector3.Distance(collider.ClosestPoint(position), position);
            }
            float allowedDistance = grabReachMeters;
            if (item.role == IceCreamInteractionItem.Role.Scoop)
            {
                // The correct grip side is opposite the scoop bowl. Check
                // actual local controller position, not the pivot or head tip.
                Vector3 localHand = item.transform.InverseTransformPoint(position);
                if (effectiveHeadOnPositiveX)
                {
                    if (localHand.x > -scoopHandleRegionThreshold) continue;
                }
                else
                {
                    if (localHand.x < scoopHandleRegionThreshold) continue;
                }
                allowedDistance = Mathf.Max(grabReachMeters, scoopGrabReachMeters);
            }
            if (d <= allowedDistance && d < closest) { closest = d; best = item; }
        }
        if (best == null)
        {
            Log(hand.Hand + " Grip pressed: no Collider touching controller (" + grabReachMeters + " m).");
            return default;
        }
        var life = best.GetComponent<IceCreamRestockable>();
        if (life == null) life = best.gameObject.AddComponent<IceCreamRestockable>();
        life.RememberHome();
        Rigidbody rb = best.GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }
        if (best.grab != null && best.grab.enabled) best.grab.enabled = false;
        Transform grip = best.role == IceCreamInteractionItem.Role.Scoop
            ? best.transform.Find("IceCream_GripAnchor") : null;
        HeldObject held = new HeldObject
        {
            item = best,
            hand = hand,
            gripAnchor = grip,
            localOffset = hand.transform.InverseTransformPoint(best.transform.position),
            localRotation = Quaternion.Inverse(hand.transform.rotation) * best.transform.rotation
        };
        best.BeginCustomHold(hand);
        if (best.role == IceCreamInteractionItem.Role.Container)
        {
            IceCreamPresentationStand stand = gameplay != null
                ? gameplay.GetComponentInChildren<IceCreamPresentationStand>(true) : null;
            if (stand != null) stand.NotifyPickedUp(best);
        }
        Follow(ref held); // align the actual HANDLE marker to the controller immediately
        hand.SendHaptic(0.20f, 0.06f);
        if (gameplay != null) gameplay.PlayPickupSound();
        Log(hand.Hand + " grabbed " + best.name);
        return held;
    }

    private void Release(ref HeldObject held)
    {
        if (held.item != null)
        {
            var item = held.item;
            item.EndCustomHold(held.hand);
            var life = item.GetComponent<IceCreamRestockable>();
            if (item.role == IceCreamInteractionItem.Role.Scoop)
            {
                if (gameplay != null) gameplay.DiscardLoadedScoopBall(false);
                if (life != null) life.ReturnHome();
            }
            else if (item.role == IceCreamInteractionItem.Role.Shaker)
            {
                if (life != null) life.ReturnHome();
            }
            else if (!item.Consumed && life != null)
            {
                life.DropAndRestock();
            }
            Log(held.hand.Hand + " released " + item.name);
        }
        held = default;
    }

    private void LateUpdate()
    {
        Follow(ref leftHeld);
        Follow(ref rightHeld);
    }

    private static void Follow(ref HeldObject held)
    {
        if (held.item == null) return;
        if (held.item.Consumed || !held.item.Held || held.hand == null)
        {
            held = default;
            return;
        }
        Transform hand = held.hand.transform;
        Transform root = held.item.transform;
        if (held.gripAnchor != null)
        {
            // The GripAnchor is at the spoon HANDLE (opposite the bowl).
            // Rotation/position use the same anchor, so the handle stays in hand.
            root.rotation = hand.rotation * Quaternion.Inverse(held.gripAnchor.localRotation);
            root.position += hand.position - held.gripAnchor.position;
        }
        else
        {
            root.SetPositionAndRotation(hand.TransformPoint(held.localOffset), hand.rotation * held.localRotation);
        }
    }
    private void Log(string message)
    {
        if (debugLogs) Debug.Log("[IceCreamGrip] " + message, this);
    }
}
