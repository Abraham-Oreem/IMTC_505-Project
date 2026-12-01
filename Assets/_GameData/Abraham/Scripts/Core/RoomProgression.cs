using System;
using UnityEngine;

[DefaultExecutionOrder(-100)]
public class RoomProgression : MonoBehaviour
{
    [Serializable]
    private struct ClubGroup
    {
        public ClubID club;
        public GameObject objects;
    }

    [SerializeField] private GameObject groupsRoot;
    [SerializeField] private GameObject firstVisitObjects;
    [SerializeField] private ClubGroup[] clubGroups;
    [SerializeField] private int clubsForHappyMusic = 3;

    private void Awake()
    {
        foreach (ClubGroup group in clubGroups)
        {
            if (group.objects != null)
                group.objects.SetActive(GameProgress.IsComplete(group.club));
        }

        if (firstVisitObjects != null)
            firstVisitObjects.SetActive(!GameProgress.RoomVisited);

        if (groupsRoot != null)
            groupsRoot.SetActive(true);

        GameProgress.RoomVisited = true;
    }

    private void Start()
    {
        if (AudioManager.Instance == null) return;

        bool happy = GameProgress.CompletedCount >= clubsForHappyMusic;
        AudioManager.Instance.PlayMusic(happy ? SoundID.RoomHappy : SoundID.RoomSad);
    }
}