using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Dedicated narration channel; never shares the tutorial's feedback AudioSource.
[DisallowMultipleComponent]
public sealed class CampusTutorialVoice : MonoBehaviour
{
    public const string ResourceFolder = "TutorialVoice/";
    private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    private AudioSource source;
    private Coroutine sequence;
    private string currentClipName;

    // Logical key for the clip currently playing, used by the menu annotations.
    public string CurrentClipName => source && source.isPlaying ? currentClipName : null;

    private void EnsureSource()
    {
        if (source) return;
        var channel = new GameObject("Tutorial Narration (2D)");
        channel.transform.SetParent(transform, false);
        source = channel.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.priority = 64;
        source.pitch = 1f;
    }

    public void PlaySequence(float volume, params string[] names)
    {
        StopNarration();
        if (!isActiveAndEnabled || names == null || names.Length == 0) return;
        EnsureSource();
        source.volume = Mathf.Clamp01(volume);
        sequence = StartCoroutine(PlayClips(names));
    }

    private IEnumerator PlayClips(string[] names)
    {
        // Yield once so the coroutine handle is assigned before the sequence can finish.
        yield return null;
        foreach (string clipName in names)
        {
            if (string.IsNullOrEmpty(clipName)) continue;
            if (!clips.TryGetValue(clipName, out AudioClip clip) || !clip)
            {
                clip = Resources.Load<AudioClip>(ResourceFolder + clipName);
                if (!clip)
                {
                    Debug.LogWarning("[Campus Tutorial Voice] Missing MP3: Resources/" + ResourceFolder + clipName + ".mp3", this);
                    continue;
                }
                clips[clipName] = clip;
            }
            currentClipName = clipName;
            source.clip = clip;
            source.Play();
            // Finish this narration before starting the next clip in the same lesson.
            yield return null;
            while (source && source.isPlaying) yield return null;
            currentClipName = null;
        }
        if (source) source.clip = null;
        sequence = null;
    }

    public void StopNarration()
    {
        if (sequence != null) { StopCoroutine(sequence); sequence = null; }
        currentClipName = null;
        if (source) { source.Stop(); source.clip = null; }
    }

    private void OnDisable() { StopNarration(); }
    private void OnDestroy() { StopNarration(); if (source) Destroy(source.gameObject); }
}
