using UnityEngine;

public interface IGrabbable
{
    void OnGrab(HandInteractor hand);
    void OnRelease(Vector3 velocity);
}