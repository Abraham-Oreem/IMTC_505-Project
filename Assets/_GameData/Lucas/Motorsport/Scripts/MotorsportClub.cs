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

    // An exhibition does not need to lock the player at a fixed playing zone.
    // Remove this override and assign Playing Zone if your design requires that.
    protected override void OnActivityAccepted()
    {
    }

    protected override void StartActivity()
    {
        viewedPartIds.Clear();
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

    protected override bool CheckCompletion()
    {
        return viewedPartIds.Count >= requiredUniqueParts;
    }
}
