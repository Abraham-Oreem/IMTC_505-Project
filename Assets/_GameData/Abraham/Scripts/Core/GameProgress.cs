using System.Collections.Generic;
using UnityEngine;

public static class GameProgress
{
    private static readonly HashSet<ClubID> completedClubs = new HashSet<ClubID>();
    private static readonly Dictionary<ClubID, int[]> clubScores = new Dictionary<ClubID, int[]>();

    public static readonly DessertRecord[] DisplayedDesserts = new DessertRecord[3];

    public static bool RoomVisited { get; set; }
    public static int CompletedCount => completedClubs.Count;

    public static bool MarkComplete(ClubID id) => completedClubs.Add(id);
    public static bool IsComplete(ClubID id) => completedClubs.Contains(id);

    private static readonly HashSet<ClubID> completedChallenges = new HashSet<ClubID>();
    public static bool MarkChallengeComplete(ClubID id) => completedChallenges.Add(id);
    public static bool IsChallengeComplete(ClubID id) => completedChallenges.Contains(id);

    public static void SaveClubScore(ClubID id, int[] values)
    {
        if (values == null) return;
        clubScores[id] = (int[])values.Clone();
    }

    public static bool TryGetClubScore(ClubID id, out int[] values)
    {
        if (clubScores.TryGetValue(id, out int[] saved))
        {
            values = (int[])saved.Clone();
            return true;
        }
        values = null;
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset()
    {
        completedClubs.Clear();
        clubScores.Clear();
        completedChallenges.Clear();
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