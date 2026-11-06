using UnityEngine;

public class AutoGrab : MonoBehaviour
{
    [SerializeField] private GrabbableObject target;      
    [SerializeField] private HandInteractor leftHand;
    [SerializeField] private HandInteractor rightHand;
    [SerializeField] private float holdTime = 1f;       

    private bool rightButtonHeld;
    private float rightTimer;

    private bool leftButtonHeld;
    private float leftTimer;

    private void Start()
    {
        InputManager input = GameManager.Instance.VRInput;

        input.RightSecondaryPressed  += OnRightPressed;    
        input.RightSecondaryReleased += OnRightReleased;
        input.LeftSecondaryPressed   += OnLeftPressed;   
        input.LeftSecondaryReleased  += OnLeftReleased;
    }

    private void OnDestroy()
    {
        if (GameManager.Instance == null) return;
        InputManager input = GameManager.Instance.VRInput;

        input.RightSecondaryPressed  -= OnRightPressed;
        input.RightSecondaryReleased -= OnRightReleased;
        input.LeftSecondaryPressed   -= OnLeftPressed;
        input.LeftSecondaryReleased  -= OnLeftReleased;
    }

    private void OnRightPressed()  { rightButtonHeld = true;  rightTimer = 0f; }
    private void OnRightReleased() { rightButtonHeld = false; rightTimer = 0f; }
    private void OnLeftPressed()   { leftButtonHeld = true;   leftTimer = 0f; }
    private void OnLeftReleased()  { leftButtonHeld = false;  leftTimer = 0f; }

    private void Update()
    {
        UpdateHold(ref rightButtonHeld, ref rightTimer, rightHand);
        UpdateHold(ref leftButtonHeld, ref leftTimer, leftHand);
    }

    private void UpdateHold(ref bool buttonHeld, ref float timer, HandInteractor hand)
    {
        if (!buttonHeld) return;

        timer += Time.deltaTime;
        if (timer < holdTime) return;

        buttonHeld = false;
        timer = 0f;

        if (target != null && hand != null)
        {
            if (hand.ForceGrab(target))
                hand.SendHaptic(0.4f, 0.08f); 
        }
    }
}