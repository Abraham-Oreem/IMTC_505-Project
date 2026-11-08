using UnityEngine;

/// <summary>
/// Optional sound component for the existing UBCO Journal Book.
/// Does not change Grip input, page bending, room guidance or scene transition.
/// Attach to UBCO_Journal_Book and assign the two existing AudioClips.
/// </summary>
[DisallowMultipleComponent]
public sealed class UBCOJournalAudio : MonoBehaviour
{
    [Header("Drag existing clips here")]
    public AudioClip roomBackground;
    public AudioClip pageTurn;

    [Header("Volume")]
    [Range(0f, 1f)] public float backgroundVolume = 0.35f;
    [Range(0f, 1f)] public float pageVolume = 0.85f;

    private AudioSource _music;
    private AudioSource _pageSound;
    private UBCOJournalDeformablePage[] _pages;
    private bool[] _turned;

    private void Awake()
    {
        // Both sound sources are 2D to avoid distance attenuation in Quest 2.
        _music = gameObject.AddComponent<AudioSource>();
        _music.playOnAwake = false;
        _music.loop = true;
        _music.spatialBlend = 0f;
        _music.volume = backgroundVolume;

        _pageSound = gameObject.AddComponent<AudioSource>();
        _pageSound.playOnAwake = false;
        _pageSound.loop = false;
        _pageSound.spatialBlend = 0f;
        _pageSound.volume = pageVolume;
    }

    private void Start()
    {
        _pages = GetComponentsInChildren<UBCOJournalDeformablePage>(true);
        _turned = new bool[_pages.Length];
        for (int i = 0; i < _pages.Length; i++)
            _turned[i] = _pages[i].turnProgress >= 0.5f;

        if (roomBackground != null)
        {
            _music.clip = roomBackground;
            _music.Play();
        }
        else
        {
            Debug.LogWarning("[UBCO Journal Audio] Assign initialroombackground.mp3 in Inspector.", this);
        }
    }

    private void LateUpdate()
    {
        if (_music != null)
            _music.volume = backgroundVolume;
        if (_pageSound != null)
            _pageSound.volume = pageVolume;

        if (_pages == null) return;

        for (int i = 0; i < _pages.Length; i++)
        {
            if (_pages[i] == null) continue;
            float progress = _pages[i].turnProgress;

            // Hysteresis prevents repeated sounds when a page hovers near halfway.
            if (!_turned[i] && progress > 0.55f)
            {
                _turned[i] = true;
                PlayTurn();
            }
            else if (_turned[i] && progress < 0.45f)
            {
                _turned[i] = false;
                PlayTurn();
            }
        }
    }

    private void PlayTurn()
    {
        if (pageTurn != null && _pageSound != null)
            _pageSound.PlayOneShot(pageTurn);
    }
}
