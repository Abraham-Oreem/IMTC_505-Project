using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>Gameplay metadata attached to the EXISTING v4 model root. Does not move the model.</summary>
[DisallowMultipleComponent]
public class IceCreamInteractionItem : MonoBehaviour
{
    public enum Role { Container, FlavorTub, Scoop, Shaker, Fruit, Decoration }
    public Role role;
    [Tooltip("Used for colors and sprinkle identity; e.g. FlavorTub_Vanilla")]
    public string itemKey;
    [Tooltip("Editable locator, placed in object-local coordinates by the installation tool.")]
    public Transform interactionPoint;
    public Color flavorColor = Color.white;
    [HideInInspector] public XRGrabInteractable grab;
    [HideInInspector] public IceCreamDessert dessert;

    // The team project uses HandInteractor + InputManager, not an XRI Select interactor.
    // Keep optional XRI fallback for scenes using a full XRI Origin.
    private HandInteractor customHolder;
    public bool Consumed { get; private set; }
    public bool Held => !Consumed && (customHolder != null || (grab != null && grab.enabled && grab.isSelected));

    public void BeginCustomHold(HandInteractor hand)
    {
        if (!Consumed) customHolder = hand;
    }

    public void EndCustomHold(HandInteractor hand)
    {
        if (customHolder == hand) customHolder = null;
    }

    public void MarkConsumed()
    {
        Consumed = true;
        customHolder = null;
    }
    public Vector3 Point => interactionPoint != null ? interactionPoint.position : transform.position;

    private void OnDrawGizmosSelected()
    {
        if (interactionPoint == null) return;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(interactionPoint.position, 0.035f);
    }

    public void Vibrate(float intensity = 0.35f, float duration = 0.08f)
    {
        if (customHolder != null)
        {
            customHolder.SendHaptic(Mathf.Clamp01(intensity), Mathf.Max(0.01f, duration));
            return;
        }
        if (grab == null || !grab.enabled || !grab.isSelected || grab.interactorsSelecting.Count == 0) return;
        XRBaseInputInteractor interactor = grab.interactorsSelecting[0] as XRBaseInputInteractor;
        if (interactor != null)
            interactor.SendHapticImpulse(Mathf.Clamp01(intensity), Mathf.Max(0.01f, duration));
    }
}
