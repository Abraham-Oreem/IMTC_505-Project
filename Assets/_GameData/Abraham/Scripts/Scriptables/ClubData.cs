using UnityEngine;

[CreateAssetMenu(fileName = "NewClubData", menuName = "Clubs/Club Data")]
public class ClubData : ScriptableObject
{
    public ClubID id;
    public string title;

    [TextArea(3, 10)]
    public string instructions;
}