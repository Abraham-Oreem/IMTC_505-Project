using UnityEngine;

public interface IGrabbable
{
    bool StaysInHand { get; } 
    bool IsHeld { get; }
    void OnHoverEnter(HandInteractor hand);
    void OnHoverExit(HandInteractor hand); 
    void OnGrab(HandInteractor hand);
    void OnRelease(Vector3 velocity);
}