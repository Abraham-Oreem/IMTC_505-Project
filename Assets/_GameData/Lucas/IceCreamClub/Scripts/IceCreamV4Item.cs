using UnityEngine;

// Logical root of one Ice Cream Club item. Each pad has its own GameObject and Transform.
// No XR Grab Interactable is added until the gameplay scripts are ready.
public class IceCreamV4Item : MonoBehaviour
{
    public enum Kind
    {
        ServingContainer, DisplayExample, FlavorTub,
        ScoopTool, Shaker, Fruit, Decoration, Pad
    }
    public string itemId;
    public Kind kind;
    [Tooltip("Metadata only, attach XR Grab Interactable and Rigidbody later where appropriate")]
    public bool intendedForGrab;
}
