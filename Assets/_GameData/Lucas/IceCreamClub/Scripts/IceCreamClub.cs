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

    protected override bool CheckCompletion()
    {
        return displayStand != null && displayStand.IsFull;
    }
}