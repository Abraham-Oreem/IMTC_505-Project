using UnityEngine;
using UnityEngine.InputSystem;

public class InputManager
{
    private InputActionMap vrMap;

    private InputAction rightPosition;
    private InputAction rightRotation;
    private InputAction rightTrigger;
    private InputAction rightTriggerButton;
    private InputAction rightPrimaryButton;
    private InputAction rightSecondaryButton;
    private InputAction rightJoystick;
    private InputAction rightGrip;
    private InputAction rightGripButton;
    private InputAction rightJoystickClick;

    private InputAction leftPosition;
    private InputAction leftRotation;
    private InputAction leftTrigger;
    private InputAction leftTriggerButton;
    private InputAction leftPrimaryButton;
    private InputAction leftSecondaryButton;
    private InputAction leftJoystick;
    private InputAction leftGrip;              
    private InputAction leftGripButton;         
    private InputAction leftJoystickClick;      
    private InputAction leftMenuButton;         


    public InputManager(InputActionMap actionMap)
    {
        vrMap = actionMap;

        rightPosition = vrMap.FindAction("RightPosition", true);
        rightRotation = vrMap.FindAction("RightRotation", true);
        rightTrigger = vrMap.FindAction("RightTrigger", true);
        rightTriggerButton = vrMap.FindAction("RightTriggerButton", true);
        rightPrimaryButton = vrMap.FindAction("RightPrimaryButton", true);
        rightSecondaryButton = vrMap.FindAction("RightSecondaryButton", true);
        rightJoystick = vrMap.FindAction("RightJoystick", true);
        rightGrip = vrMap.FindAction("RightGrip", true);                       
        rightGripButton = vrMap.FindAction("RightGripButton", true);           
        rightJoystickClick = vrMap.FindAction("RightJoystickClick", true);     

        leftPosition = vrMap.FindAction("LeftPosition", true);
        leftRotation = vrMap.FindAction("LeftRotation", true);
        leftTrigger = vrMap.FindAction("LeftTrigger", true);
        leftTriggerButton = vrMap.FindAction("LeftTriggerButton", true);
        leftPrimaryButton = vrMap.FindAction("LeftPrimaryButton", true);
        leftSecondaryButton = vrMap.FindAction("LeftSecondaryButton", true);
        leftJoystick = vrMap.FindAction("LeftJoystick", true);
        leftGrip = vrMap.FindAction("LeftGrip", true);                         
        leftGripButton = vrMap.FindAction("LeftGripButton", true);             
        leftJoystickClick = vrMap.FindAction("LeftJoystickClick", true);       
        leftMenuButton = vrMap.FindAction("LeftMenuButton", true);             

        vrMap.Enable();   
    }


    public Vector3 RightPosition =>
        rightPosition.ReadValue<Vector3>();

    public Quaternion RightRotation =>
        rightRotation.ReadValue<Quaternion>();

    public float RightTrigger =>
        rightTrigger.ReadValue<float>();

    public bool RightTriggerPressed =>
        rightTriggerButton.IsPressed();

    public bool RightTriggerDown =>
        rightTriggerButton.WasPressedThisFrame();

    public bool RightPrimaryPressed =>
        rightPrimaryButton.IsPressed();

    public bool RightPrimaryTriggered =>
        rightPrimaryButton.WasPressedThisFrame();

    public bool RightSecondaryPressed =>
        rightSecondaryButton.IsPressed();

    public bool RightSecondaryTriggered =>
        rightSecondaryButton.WasPressedThisFrame();

    public Vector2 RightJoystick =>
        rightJoystick.ReadValue<Vector2>();

    public float RightGrip =>
        rightGrip.ReadValue<float>();               

    public bool RightGripPressed =>
        rightGripButton.IsPressed();                

    public bool RightGripDown =>
        rightGripButton.WasPressedThisFrame();     

    public bool RightGripUp =>
        rightGripButton.WasReleasedThisFrame();     

    public bool RightJoystickClickDown =>
        rightJoystickClick.WasPressedThisFrame();


    public Vector3 LeftPosition =>
        leftPosition.ReadValue<Vector3>();

    public Quaternion LeftRotation =>
        leftRotation.ReadValue<Quaternion>();

    public float LeftTrigger =>
        leftTrigger.ReadValue<float>();

    public bool LeftTriggerPressed =>
        leftTriggerButton.IsPressed();

    public bool LeftPrimaryPressed =>
        leftPrimaryButton.IsPressed();

    public bool LeftSecondaryPressed =>
        leftSecondaryButton.IsPressed();

    public Vector2 LeftJoystick =>
        leftJoystick.ReadValue<Vector2>();
    public float LeftGrip =>
        leftGrip.ReadValue<float>();

    public bool LeftGripPressed =>
        leftGripButton.IsPressed();

    public bool LeftGripDown =>
        leftGripButton.WasPressedThisFrame();

    public bool LeftGripUp =>
        leftGripButton.WasReleasedThisFrame();
    public bool LeftJoystickClickDown =>
        leftJoystickClick.WasPressedThisFrame();

    public bool MenuDown =>
        leftMenuButton.WasPressedThisFrame();
}