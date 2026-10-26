using UnityEngine;
using System.Collections.Generic;
using System;

[CreateAssetMenu(fileName = "NewClubData", menuName = "Clubs/Club Data")]
public class ClubData : ScriptableObject
{
    public ClubID id;

    public Sprite logo;
    public string title;
    public List<InstructionStep> instructions;

    public InstructionStep completionText;
}

[Serializable]
public class InstructionStep
{
    public string title;
    public Sprite photo;        
    [TextArea(2, 5)]
    public string instructionText;
}
