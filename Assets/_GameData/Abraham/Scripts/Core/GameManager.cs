using UnityEngine;
using UnityEngine.InputSystem;
using System;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    [Header("Input Settings")]
    [SerializeField] private InputActionAsset inputActions;

    [SerializeField] private string actionMapName = "VR";
    [Header("Movement")]
    [SerializeField] private PlayerLocomotion playerLocomotion;

    public InputManager VRInput { get; private set; }

    public PlayerLocomotion player { get; private set; }

    public event Action<ClubID> OnClubCompleted;
    public event Action OnAllClubsCompleted;


    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        InputActionMap map = inputActions.FindActionMap(actionMapName, true);
        VRInput = new InputManager(map);
        player = playerLocomotion;
    }


    public void MarkClubComplete(ClubID id)
    {
        if (!GameProgress.MarkComplete(id)) return;

        OnClubCompleted?.Invoke(id);

        if (AllClubsComplete())
            OnAllClubsCompleted?.Invoke();
    }

    public bool IsClubComplete(ClubID id) => GameProgress.IsComplete(id);

    public bool AllClubsComplete() =>
        GameProgress.CompletedCount >= Enum.GetValues(typeof(ClubID)).Length;
}