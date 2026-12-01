using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200)]
public class AudioManager : MonoBehaviour
{
    [Serializable]
    private class Sound
    {
        public SoundID id;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0.1f, 3f)] public float pitch = 1f;
        [Range(0f, 0.3f)] public float pitchVariation = 0f;
    }

    [Serializable]
    private class ClubMusic
    {
        public ClubID club;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.3f;
    }

    public static AudioManager Instance { get; private set; }

    [Header("Sounds")]
    [SerializeField] private List<Sound> sounds = new List<Sound>();

    [Header("Club Music")]
    [SerializeField] private List<ClubMusic> clubMusic = new List<ClubMusic>();

    [Header("Fade")]
    [SerializeField] private float fadeTime = 1f;

    private const int EffectSourceCount = 6;

    private readonly List<ClubID> clubsInside = new List<ClubID>();
    private readonly HashSet<ClubID> clubsWithMusic = new HashSet<ClubID>();

    private AudioSource musicSource;
    private AudioSource clubSource;
    private AudioSource[] effectSources;
    private SoundID[] effectSounds;
    private int nextEffectSource;

    private Sound currentMusic;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        musicSource = CreateSource(true);
        clubSource = CreateSource(true);

        effectSources = new AudioSource[EffectSourceCount];
        effectSounds = new SoundID[EffectSourceCount];
        for (int i = 0; i < EffectSourceCount; i++)
            effectSources[i] = CreateSource(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        bool inClub = clubsInside.Count > 0;
        ClubMusic club = null;

        if (inClub)
        {
            ClubID current = clubsInside[clubsInside.Count - 1];
            if (clubsWithMusic.Contains(current)) club = FindClubMusic(current);
        }

        UpdateLoop(musicSource, currentMusic?.clip, currentMusic?.volume ?? 0f, inClub);
        UpdateLoop(clubSource, club?.clip, club?.volume ?? 0f, false);
    }

    public void PlayOneShot(SoundID id, float volumeScale = 1f)
    {
        Sound sound = FindSound(id);
        if (sound == null || sound.clip == null) return;

        int index = GetFreeEffectSource();
        effectSounds[index] = id;
        AudioSource source = effectSources[index];
        source.Stop();
        source.pitch = sound.pitch + UnityEngine.Random.Range(-sound.pitchVariation, sound.pitchVariation);
        source.PlayOneShot(sound.clip, sound.volume * volumeScale);
    }

    public void StopSound(SoundID id)
    {
        for (int i = 0; i < effectSources.Length; i++)
            if (effectSounds[i] == id) effectSources[i].Stop();
    }

    public bool IsPlaying(SoundID id)
    {
        for (int i = 0; i < effectSources.Length; i++)
            if (effectSounds[i] == id && effectSources[i].isPlaying) return true;

        return false;
    }

    public void PlayMusic(SoundID id) => currentMusic = FindSound(id);

    public void StopMusic() => currentMusic = null;

    public void EnterClub(ClubID club)
    {
        clubsInside.Remove(club);
        clubsInside.Add(club);
    }

    public void StartClubMusic(ClubID club) => clubsWithMusic.Add(club);

    public void ExitClub(ClubID club)
    {
        clubsInside.Remove(club);
        clubsWithMusic.Remove(club);
    }

    private int GetFreeEffectSource()
    {
        for (int i = 0; i < effectSources.Length; i++)
            if (!effectSources[i].isPlaying) return i;

        nextEffectSource = (nextEffectSource + 1) % effectSources.Length;
        return nextEffectSource;
    }

    private AudioSource CreateSource(bool loop)
    {
        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.spatialBlend = 0f;
        source.volume = loop ? 0f : 1f;
        return source;
    }

    private void UpdateLoop(AudioSource source, AudioClip clip, float volume, bool muted)
    {
        if (source.clip != clip && (source.clip == null || source.volume <= 0f))
        {
            source.Stop();
            source.clip = clip;
            source.volume = 0f;
            if (clip != null) source.Play();
        }

        float target = source.clip == clip && clip != null && !muted ? volume : 0f;
        float range = Mathf.Max(volume, source.volume, 0.01f);
        float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
        source.volume = Mathf.MoveTowards(source.volume, target, range * delta / Mathf.Max(0.01f, fadeTime));
    }

    private Sound FindSound(SoundID id) => sounds.Find(sound => sound.id == id);

    private ClubMusic FindClubMusic(ClubID club) => clubMusic.Find(music => music.club == club);
}
