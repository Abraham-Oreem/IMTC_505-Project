using UnityEngine;

public class IceCreamClub : ClubBase
{
    [Header("Ice Cream Completion")]
    [SerializeField]
    private IceCreamPresentationStand displayStand;

    protected override void OnActivityAccepted()
    {
        // Allow the player to move freely.
    }

    protected override void StartActivity()
    {
        Debug.Log("Ice Cream Club activity started.");
    }

    private IceCreamInteractionItem[] items;

    protected override void Start()
    {
        base.Start();
        items = FindObjectsByType<IceCreamInteractionItem>(FindObjectsInactive.Include);
    }

    protected override void Update()
    {
        base.Update();
        if (HasInteracted || items == null) return;

        foreach (IceCreamInteractionItem item in items)
        {
            if (item != null && item.role == IceCreamInteractionItem.Role.Container && item.Held)
            {
                MarkInteracted();
                return;
            }
        }
    }

    protected override bool CheckCompletion()
    {
        return displayStand != null && displayStand.IsFull;
    }
}