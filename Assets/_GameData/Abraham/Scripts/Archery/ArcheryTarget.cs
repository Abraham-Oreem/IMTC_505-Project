using System;
using UnityEngine;

public class ArcheryTarget : MonoBehaviour
{
    [SerializeField] private Transform face;
    [SerializeField] private float faceRadius = 0.6f;
    [SerializeField] private int[] ringPoints = { 5, 5, 4, 4, 3, 3, 2, 2, 1, 1 };

    [Header("Feedback")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip hitClip;
    [SerializeField] private ParticleSystem bullseyeParticle;

    public event Action<int, Vector3> Hit;

    public int MaxPoints => ringPoints.Length > 0 ? ringPoints[0] : 0;

    public int GetPoints(Vector3 worldPoint)
    {
        Transform center = face != null ? face : transform;
        Vector3 offset = Vector3.ProjectOnPlane(worldPoint - center.position, center.up);
        float t = offset.magnitude / Mathf.Max(0.001f, faceRadius);

        if (t >= 1f || ringPoints.Length == 0) return 0;

        int ring = Mathf.Clamp(Mathf.FloorToInt(t * ringPoints.Length), 0, ringPoints.Length - 1);
        return ringPoints[ring];
    }

    public int RegisterHit(Vector3 worldPoint)
    {
        int points = GetPoints(worldPoint);

        if (audioSource != null && hitClip != null)
        {
            audioSource.pitch = 1f + UnityEngine.Random.Range(-0.05f, 0.05f);
            audioSource.PlayOneShot(hitClip);
        }

        if (bullseyeParticle != null && points > 0 && points == MaxPoints)
        {
            bullseyeParticle.transform.position = worldPoint;
            bullseyeParticle.Play();
        }

        Hit?.Invoke(points, worldPoint);
        return points;
    }
}
