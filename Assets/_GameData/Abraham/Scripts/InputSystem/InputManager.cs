using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputManager : IDisposable
{
    public event Action RightTriggerPressed;
    public event Action RightTriggerReleased;
    public event Action RightPrimaryPressed;
    public event Action RightPrimaryReleased;
    public event Action RightSecondaryPressed;
    public event Action RightSecondaryReleased;
    public event Action RightGripPressed;
    public event Action RightGripReleased;
    public event Action RightJoystickClickPressed;
    public event Action RightJoystickClickReleased;

    public event Action LeftTriggerPressed;
    public event Action LeftTriggerReleased;
    public event Action LeftPrimaryPressed;
    public event Action LeftPrimaryReleased;
    public event Action LeftSecondaryPressed;
    public event Action LeftSecondaryReleased;
    public event Action LeftGripPressed;
    public event Action LeftGripReleased;
    public event Action LeftJoystickClickPressed;
    public event Action LeftJoystickClickReleased;
    public event Action MenuPressed;
    public event Action MenuReleased;


    private readonly InputActionMap vrMap;

    private readonly List<Action> unsubscribeSteps = new List<Action>();

    private readonly InputAction rightPosition, rightRotation, rightTrigger, rightGrip, rightJoystick;
    private readonly InputAction leftPosition, leftRotation, leftTrigger, leftGrip, leftJoystick;


    public InputManager(InputActionMap actionMap)
    {
        vrMap = actionMap;

        rightPosition = vrMap.FindAction("RightPosition", true);
        rightRotation = vrMap.FindAction("RightRotation", true);
        rightTrigger  = vrMap.FindAction("RightTrigger", true);
        rightGrip     = vrMap.FindAction("RightGrip", true);
        rightJoystick = vrMap.FindAction("RightJoystick", true);

        leftPosition  = vrMap.FindAction("LeftPosition", true);
        leftRotation  = vrMap.FindAction("LeftRotation", true);
        leftTrigger   = vrMap.FindAction("LeftTrigger", true);
        leftGrip      = vrMap.FindAction("LeftGrip", true);
        leftJoystick  = vrMap.FindAction("LeftJoystick", true);

        BindButton("RightTriggerButton",   () => RightTriggerPressed?.Invoke(),       () => RightTriggerReleased?.Invoke());
        BindButton("RightPrimaryButton",   () => RightPrimaryPressed?.Invoke(),       () => RightPrimaryReleased?.Invoke());
        BindButton("RightSecondaryButton", () => RightSecondaryPressed?.Invoke(),     () => RightSecondaryReleased?.Invoke());
        BindButton("RightGripButton",      () => RightGripPressed?.Invoke(),          () => RightGripReleased?.Invoke());
        BindButton("RightJoystickClick",   () => RightJoystickClickPressed?.Invoke(), () => RightJoystickClickReleased?.Invoke());

        BindButton("LeftTriggerButton",    () => LeftTriggerPressed?.Invoke(),        () => LeftTriggerReleased?.Invoke());
        BindButton("LeftPrimaryButton",    () => LeftPrimaryPressed?.Invoke(),        () => LeftPrimaryReleased?.Invoke());
        BindButton("LeftSecondaryButton",  () => LeftSecondaryPressed?.Invoke(),      () => LeftSecondaryReleased?.Invoke());
        BindButton("LeftGripButton",       () => LeftGripPressed?.Invoke(),           () => LeftGripReleased?.Invoke());
        BindButton("LeftJoystickClick",    () => LeftJoystickClickPressed?.Invoke(),  () => LeftJoystickClickReleased?.Invoke());
        BindButton("LeftMenuButton",       () => MenuPressed?.Invoke(),               () => MenuReleased?.Invoke());

        vrMap.Enable();
    }

    private void BindButton(string actionName, Action onPressed, Action onReleased)
    {
        InputAction action = vrMap.FindAction(actionName, true);

        Action<InputAction.CallbackContext> pressedHandler  = context => onPressed();
        Action<InputAction.CallbackContext> releasedHandler = context => onReleased();

        action.performed += pressedHandler;   
        action.canceled  += releasedHandler;  
        unsubscribeSteps.Add(() =>
        {
            action.performed -= pressedHandler;
            action.canceled  -= releasedHandler;
        });
    }

    public void Dispose()
    {
        foreach (Action step in unsubscribeSteps)
        {
            step();
        }
        unsubscribeSteps.Clear();
        vrMap.Disable();
    }


    public Vector3 RightPosition    => rightPosition.ReadValue<Vector3>();
    public Quaternion RightRotation => rightRotation.ReadValue<Quaternion>();
    public float RightTrigger       => rightTrigger.ReadValue<float>();
    public float RightGrip          => rightGrip.ReadValue<float>();
    public Vector2 RightJoystick    => rightJoystick.ReadValue<Vector2>();

    public Vector3 LeftPosition     => leftPosition.ReadValue<Vector3>();
    public Quaternion LeftRotation  => leftRotation.ReadValue<Quaternion>();
    public float LeftTrigger        => leftTrigger.ReadValue<float>();
    public float LeftGrip           => leftGrip.ReadValue<float>();
    public Vector2 LeftJoystick     => leftJoystick.ReadValue<Vector2>();
}