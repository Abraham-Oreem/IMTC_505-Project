using System.Collections.Generic;
using UnityEngine;

public class HitSound : MonoBehaviour
{
    [System.Serializable]
    public class TagSound
    {
        public string tag;
        public AudioClip clip;
        public ParticleSystem particle;
        [Range(0f, 1f)] public float volume = 1f;
    }

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private List<TagSound> sounds = new List<TagSound>();

    [Header("Options")]
    [Tooltip("Also play sounds when touching TRIGGER colliders (like the paddle's HitZone)")]
    [SerializeField] private bool includeTriggers = true;

    [Tooltip("Hits slower than this make no sound (meters per second)")]
    [SerializeField] private float minImpactSpeed = 0.3f;

    [Tooltip("Hits this fast or faster play at full volume")]
    [SerializeField] private float fullVolumeSpeed = 5f;

    [Tooltip("Shortest time between two sounds (seconds)")]
    [SerializeField] private float cooldown = 0.05f;

    [Tooltip("Random pitch change, so repeated hits don't sound identical")]
    [SerializeField, Range(0f, 0.3f)] private float pitchVariation = 0.05f;

    private float lastPlayTime = -1f;

    public event System.Action<Collider, string> Played;

    private void Awake()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    private void OnCollisionEnter(Collision collision)
    {
        float impactSpeed = collision.relativeVelocity.magnitude;

        if (impactSpeed < minImpactSpeed) return;

        float strength = Mathf.InverseLerp(minImpactSpeed, fullVolumeSpeed, impactSpeed);
        TryPlay(collision.collider, strength);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!includeTriggers) return;

        TryPlay(other, 1f);
    }

    private void TryPlay(Collider other, float strength)
    {
        if (audioSource == null) return;
        if (Time.time - lastPlayTime < cooldown) return;

        foreach (TagSound sound in sounds)
        {
            if (string.IsNullOrEmpty(sound.tag) || sound.clip == null) continue;

            if (!other.CompareTag(sound.tag)) continue;

            audioSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);

            float volume = sound.volume * Mathf.Lerp(0.3f, 1f, strength);
            Debug.Log($"[HitSound] {name} hit {other.tag}: playing {sound.clip.name} at volume {volume:0.00}");
            audioSource.PlayOneShot(sound.clip, volume);
            if(sound.particle !=null) sound.particle.Play();
            lastPlayTime = Time.time;
            Played?.Invoke(other, sound.tag);
            return;
        }
    }
}