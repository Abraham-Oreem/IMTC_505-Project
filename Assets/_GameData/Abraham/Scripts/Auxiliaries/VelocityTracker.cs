using System.Collections.Generic;
using UnityEngine;

public class VelocityTracker
{
    private readonly Queue<Vector3> samples = new Queue<Vector3>();
    private readonly int frameWindow;

    private Vector3 lastPosition;
    private bool hasLastPosition;

    public VelocityTracker(int frameWindow)
    {
        this.frameWindow = frameWindow;
    }

    public void Track(Vector3 position, float deltaTime)
    {
        if (hasLastPosition && deltaTime > 0f)
        {
            Vector3 frameVelocity = (position - lastPosition) / deltaTime;
            samples.Enqueue(frameVelocity);

            if (samples.Count > frameWindow)
                samples.Dequeue();
        }

        lastPosition = position;
        hasLastPosition = true;
    }

    public Vector3 GetVelocity()
    {
        if (samples.Count == 0)
            return Vector3.zero;

        Vector3 sum = Vector3.zero;
        foreach (Vector3 v in samples)
            sum += v;

        return sum / samples.Count;
    }
}