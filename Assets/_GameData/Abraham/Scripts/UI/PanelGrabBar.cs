using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(BoxCollider))]
public class PanelGrabBar : MonoBehaviour, IGrabbable
{
    [Tooltip("Defaults to the PanelMover on a parent.")]
    [SerializeField] private PanelMover mover;
    [Tooltip("Optional visual. Leave empty on the panel body.")]
    [SerializeField] private Image barImage;

    [Header("Bar Look")]
    [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.55f);
    [SerializeField] private Color hoverColor = new Color(1f, 1f, 1f, 0.95f);
    [SerializeField] private float hoverScale = 1.25f;
    [SerializeField] private float heldScale = 1.15f;
    [SerializeField] private float animSpeed = 14f;

    public bool StaysInHand => true;
    public bool IsHeld => mover != null && mover.IsHeld;

    private Collider col;
    private Vector3 baseScale;
    private bool hovered;
    private bool holding;

    private void Awake()
    {
        if (mover == null) mover = GetComponentInParent<PanelMover>(true);
        col = GetComponent<Collider>();
        baseScale = transform.localScale;
        if (barImage != null) barImage.color = idleColor;
    }

    private void OnDisable()
    {
        if (holding) mover.ReleaseHolder();
        if (hovered) { hovered = false; mover.HoverExit(); }
        if (barImage != null)
        {
            transform.localScale = baseScale;
            barImage.color = idleColor;
        }
    }

    public void OnHoverEnter(HandInteractor hand)
    {
        if (!hovered) { hovered = true; mover.HoverEnter(); }
        hand.SendHaptic(0.15f, 0.03f);
    }

    public void OnHoverExit(HandInteractor hand)
    {
        if (hovered) { hovered = false; mover.HoverExit(); }
    }

    public void OnGrab(HandInteractor hand)
    {
        holding = true;
        hand.SendHaptic(0.35f, 0.05f);

        Vector3 grabPoint = transform.position;
        Ray ray = new Ray(hand.RayOrigin.position, hand.RayDirection);
        if (col.Raycast(ray, out RaycastHit hit, 50f)) grabPoint = hit.point;

        mover.BeginDrag(hand, grabPoint);
    }

    public void OnRelease(Vector3 velocity)
    {
        holding = false;
        mover.EndDrag();
    }

    private void LateUpdate()
    {
        if (barImage == null) return;
        float t = 1f - Mathf.Exp(-animSpeed * Time.deltaTime);
        float s = mover.IsHeld ? heldScale : mover.IsHovered ? hoverScale : 1f;
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * s, t);
        barImage.color = Color.Lerp(barImage.color, mover.IsHeld || mover.IsHovered ? hoverColor : idleColor, t);
    }
}
