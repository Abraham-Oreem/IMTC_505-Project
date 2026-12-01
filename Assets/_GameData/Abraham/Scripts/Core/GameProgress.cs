using System.Collections.Generic;
using UnityEngine;

public static class GameProgress
{
    private static readonly HashSet<ClubID> completedClubs = new HashSet<ClubID>();

    public static readonly DessertRecord[] DisplayedDesserts = new DessertRecord[3];

    public static bool RoomVisited { get; set; }
    public static int CompletedCount => completedClubs.Count;

    public static bool MarkComplete(ClubID id) => completedClubs.Add(id);
    public static bool IsComplete(ClubID id) => completedClubs.Contains(id);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        completedClubs.Clear();
        RoomVisited = false;
        System.Array.Clear(DisplayedDesserts, 0, DisplayedDesserts.Length);
    }
}

public enum DessertStepType { Scoop, Sprinkles, Addon }

public struct DessertStep
{
    public DessertStepType type;
    public string key;      
    public Color color;    
    public int seed;        
}

public class DessertRecord
{
    public string containerKey;
    public List<DessertStep> steps;
}