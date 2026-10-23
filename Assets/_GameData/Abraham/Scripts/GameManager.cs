using UnityEngine;
using UnityEngine.InputSystem;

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
}