using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

/// <summary>
/// Standalone room-only transition. Moves Abraham's existing XR Origin
/// towards the first-page photo, then leaves the headset in a black screen.
/// Adds a lightweight stereo-compatible peripheral speed-line effect during
/// the final dive. The headset FOV is never modified (Quest/OpenXR owns it).
/// The room soundtrack fades smoothly during the dive. The room opens from
/// black with a gentle fade in. On complete blackout, CoutyardMain is loaded.
/// No new sounds, prefab edits, input changes, or XR camera replacement.
/// </summary>
public sealed class UBCOPhotoDiveTransition : MonoBehaviour
{
    private const float PhotoPenetration = 0.065f;
    // Existing book Inspector value 1.8 s -> about 3.1 s cinematic dive.
    // This is used by both the camera motion and the two-hand haptics.
    private const float DiveTimeMultiplier = 1.7f;
    public static float GetEffectiveDuration(float requestedSeconds)
    {
        return Mathf.Max(.6f, requestedSeconds * DiveTimeMultiplier);
    }
    private Camera _headCamera;
    private Transform _rig;
    private BoxCollider _photo;
    private PlayerLocomotion _locomotion;
    private float _duration;
    private AudioSource _roomMusicSource;
    private float _musicInitialVolume;
    private float _musicFadeDuration;
    private RawImage _vignette;
    private RawImage _speedStreaks;
    private RectTransform _speedStreaksRect;
    private RawImage _speedStreaksSecond;
    private RectTransform _speedStreaksSecondRect;
    private RawImage _softPortalLight;
    private RectTransform _softPortalLightRect;
    private RawImage _shockwaveA;
    private RectTransform _shockwaveARect;
    private RawImage _shockwaveB;
    private RectTransform _shockwaveBRect;
    private RawImage _finalWarmFlash;
    private Image _black;
    private Texture2D _vignetteTexture;
    private Texture2D _speedStreakTexture;
    private Texture2D _softPortalLightTexture;
    private Texture2D _finalFlashTexture;
    private static bool _isRunning;
    private bool _isIntroInstance;
    // Master audio fades in with the opening curtain. This avoids changing
    // the background AudioSource, whose volume is controlled in LateUpdate
    // by UBCOJournalAudio. The original master volume is restored afterwards.
    private bool _controlsIntroMasterVolume;
    private float _introMasterVolumeBeforeFade = 1f;

    // Run once before the first rendered frame of the book's starting room.
    // This is a camera-attached world-space UI fade, compatible with both eyes.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void SetupRoomOpeningFade()
    {
        if (FindFirstObjectByType<UBCOJournalVRController>() == null)
            return; // Not a Journal room, e.g. Courtyard.

        PlayerLocomotion player = FindFirstObjectByType<PlayerLocomotion>();
        Camera headset = player != null ? player.GetComponentInChildren<Camera>(true) : null;
        if (headset == null) headset = Camera.main;
        if (headset == null)
        {
            Debug.LogWarning("[UBCO Photo Dive] Opening fade skipped: no camera.");
            return;
        }

        GameObject opener = new GameObject("UBCO Opening Fade Controller (runtime)");
        UBCOPhotoDiveTransition fade = opener.AddComponent<UBCOPhotoDiveTransition>();
        fade._isIntroInstance = true;
        fade._introMasterVolumeBeforeFade = AudioListener.volume;
        fade._controlsIntroMasterVolume = true;
        AudioListener.volume = 0f; // silent throughout the initial 2-second black hold
        fade.StartCoroutine(fade.RunRoomOpeningFade(headset));
    }

    // Set the initial HMD-facing direction to the welcome board once, while
    // the room is still fully black. The user's normal headset tracking is
    // left untouched afterwards.
    private static void FaceWelcomeBoardOnce(Camera headset)
    {
        if (headset == null) return;

        Unity.XR.CoreUtils.XROrigin origin =
            headset.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>();
        if (origin == null)
        {
            Debug.LogWarning("[UBCO Photo Dive] Opening facing: XR Origin not found.");
            return;
        }

        // The existing room guide owns the sign. Resolve it automatically so
        // no scene, prefab, or Inspector reference must be edited.
        Transform board = null;
        UBCOJournalRoomGuide roomGuide = FindFirstObjectByType<UBCOJournalRoomGuide>();
        if (roomGuide != null) board = roomGuide.welcomeSign;
        if (board == null)
        {
            GameObject signObject = GameObject.Find("WelcomeSign_EDIT_ME");
            if (signObject != null) board = signObject.transform;
        }
        if (board == null)
        {
            Debug.LogWarning("[UBCO Photo Dive] Opening facing: welcome board not found. Keeping the headset's current direction.");
            return;
        }

        // The welcome sign's transform is placed at its base; its board face
        // is centred 1.48 metres above that point (see GuideBuilder).
        Vector3 boardCentre = board.TransformPoint(new Vector3(0f, 1.48f, 0f));
        Vector3 heading = Vector3.ProjectOnPlane(
            boardCentre - headset.transform.position, Vector3.up);
        if (heading.sqrMagnitude < 0.0001f) return;

        // XROrigin rotates around the tracked camera so its world position
        // remains fixed. Only the horizontal heading is changed, not pitch.
        if (!origin.MatchOriginUpCameraForward(Vector3.up, heading.normalized))
            Debug.LogWarning("[UBCO Photo Dive] Opening facing: XR Origin could not match camera forward.");
    }

    private IEnumerator RunRoomOpeningFade(Camera headset)
    {
        // Create black overlay immediately, before yielding to Unity's first frame.
        // All positions are relative to the XR tracked Camera; turning the user's
        // head cannot reveal the edges of the room during this intro.
        GameObject root = new GameObject("UBCO Opening Curtain (runtime)",
            typeof(RectTransform), typeof(Canvas));
        root.transform.SetParent(headset.transform, false);
        RectTransform canvasRect = (RectTransform)root.transform;
        canvasRect.localPosition = new Vector3(0f, 0f, 0.40f);
        canvasRect.localRotation = Quaternion.identity;
        canvasRect.localScale = Vector3.one * .001f;
        canvasRect.sizeDelta = new Vector2(1600f, 1600f);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = headset;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30000;

        GameObject curtain = new GameObject("Black to Room", typeof(RectTransform), typeof(Image));
        curtain.transform.SetParent(root.transform, false);
        RectTransform area = curtain.GetComponent<RectTransform>();
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = Vector2.zero;
        area.offsetMax = Vector2.zero;
        area.localPosition = Vector3.zero;
        area.localRotation = Quaternion.identity;
        area.localScale = Vector3.one;
        Image black = curtain.GetComponent<Image>();
        black.color = Color.black;
        black.raycastTarget = false;

        // A full two-second black hold, then a slow three-second reveal.
        // Use unscaled time so pausing player locomotion cannot affect it.
        const float holdSeconds = 2.0f;
        const float revealSeconds = 3.0f;
        yield return new WaitForSecondsRealtime(holdSeconds);
        // XR tracking has settled by the end of the two-second black hold.
        // Face the board before any room pixels become visible.
        FaceWelcomeBoardOnce(headset);
        float elapsed = 0f;
        while (elapsed < revealSeconds)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / revealSeconds);
            float smooth = t * t * (3f - 2f * t);
            black.color = new Color(0f, 0f, 0f, 1f - smooth);
            // Precisely match the room reveal: brightness up, sound up.
            AudioListener.volume = _introMasterVolumeBeforeFade * smooth;
            yield return null;
        }
        AudioListener.volume = _introMasterVolumeBeforeFade;
        _controlsIntroMasterVolume = false;
        Destroy(root);
        Destroy(gameObject);
    }

    // The existing book controller calls TryBegin(photo, duration) without an
    // AudioSource reference. Detect only a currently playing looping track,
    // never the page-turn one-shot AudioSource.
    private static AudioSource FindRoomMusicSource()
    {
        AudioSource fallback = null;
        foreach (AudioSource source in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
        {
            if (source == null || source.clip == null || !source.isPlaying || !source.loop)
                continue;

            string name = source.clip.name.ToLowerInvariant();
            if (name.Contains("initialroombackground")) return source;
            if (fallback == null &&
                (name.Contains("background") || name.Contains("bgm") || name.Contains("music")))
                fallback = source;
        }
        return fallback;
    }

    private static void StopAudioDriverFromResettingVolume(AudioSource source)
    {
        if (source == null) return;
        // The optional UBCOJournalAudio script resets its AudioSource volume
        // on every LateUpdate. Disable it only once the final dive has begun,
        // otherwise a volume fade would not be audible.
        foreach (MonoBehaviour component in source.GetComponents<MonoBehaviour>())
        {
            if (component != null && component.GetType().Name == "UBCOJournalAudio")
            {
                component.enabled = false;
                return;
            }
        }
    }

    // A fixed cinematic world-space camera pose, independent of subsequent
    // tracked headset movement. Corrected in LateUpdate AND before rendering.
    private Vector3 _wantedHeadPosition;
    private Quaternion _wantedHeadRotation;
    private bool _lockPose;
    private bool _beforeRenderRegistered;

    /// <returns>True only if a tracked headset and Abraham's rig were found.</returns>
    // Resolve room music automatically if the book controller provides none.
    // Optional parameters retain compatibility with other callers.
    public static bool TryBegin(BoxCollider photo, float duration,
        AudioSource roomMusicSource = null, float musicFadeDuration = 0f)
    {
        if (_isRunning || photo == null) return false;

        PlayerLocomotion locomotion =
            GameManager.Instance != null ? GameManager.Instance.player : null;
        if (locomotion == null)
            locomotion = FindFirstObjectByType<PlayerLocomotion>();

        if (locomotion == null)
        {
            Debug.LogError("[UBCO Photo Dive] Abraham's PlayerLocomotion was not found. No transition started.");
            return false;
        }

        Transform rig = locomotion.transform;
        Camera camera = rig.GetComponentInChildren<Camera>(true);
        if (camera == null)
        {
            Debug.LogError("[UBCO Photo Dive] No headset Camera under PlayerLocomotion / XR Origin.");
            return false;
        }

        if (!camera.gameObject.activeInHierarchy)
        {
            Debug.LogError("[UBCO Photo Dive] The XR Camera is inactive.");
            return false;
        }

        GameObject runner = new GameObject("UBCO Photo Dive (runtime)");
        UBCOPhotoDiveTransition transition = runner.AddComponent<UBCOPhotoDiveTransition>();
        transition._headCamera = camera;
        transition._rig = rig;
        transition._photo = photo;
        transition._locomotion = locomotion;
        transition._duration = GetEffectiveDuration(duration);
        transition._roomMusicSource = roomMusicSource != null
            ? roomMusicSource : FindRoomMusicSource();
        transition._musicInitialVolume = transition._roomMusicSource != null
            ? transition._roomMusicSource.volume : 0f;
        StopAudioDriverFromResettingVolume(transition._roomMusicSource);
        if (transition._roomMusicSource == null)
            Debug.LogWarning("[UBCO Photo Dive] No looping room music AudioSource found for fade out.");
        // Fade throughout the ENTIRE cinematic dive, not the older optional
        // musicFadeDuration (which may be shorter than the 3.1-second dive).
        // The final black frame is also the final silent frame.
        transition._musicFadeDuration = transition._duration;
        _isRunning = true;
        transition.StartCoroutine(transition.Run());
        return true;
    }

    private IEnumerator Run()
    {
        // This runs only after a valid photo trigger, not during book handling.
        _locomotion.DisableMovement();
        SetupHeadLockedFade();

        // Snapshot: the controller freezes the held book immediately after
        // TryBegin returns. No waypoint tracks the moving headset afterwards.
        Vector3 startHead = _headCamera.transform.position;
        Quaternion startRotation = _headCamera.transform.rotation;
        Vector3 photoCenter = _photo.bounds.center;

        // Local Y is the normal of the image plane in this prefab.
        Vector3 normal = _photo.transform.up;
        if (Vector3.Dot(startHead - photoCenter, normal) < 0f)
            normal = -normal;
        normal.Normalize();

        // Orient the image right-side up. Local +Z is the page's top edge.
        Vector3 imageUp = Vector3.ProjectOnPlane(_photo.transform.forward, normal);
        if (imageUp.sqrMagnitude < 0.0001f)
            imageUp = Vector3.ProjectOnPlane(startRotation * Vector3.up, normal);
        if (imageUp.sqrMagnitude < 0.0001f)
            imageUp = Vector3.ProjectOnPlane(Vector3.forward, normal);
        imageUp.Normalize();

        const float aboveDistance = 0.32f;
        // A shorter, calm alignment phase leaves more time for a visibly
        // accelerating descent. Keep the authored "above, then down" path.
        const float alignEnd = 0.42f;
        const float descendStart = 0.47f;
        Vector3 abovePhoto = photoCenter + normal * aboveDistance;
        Vector3 throughPhoto = photoCenter - normal * PhotoPenetration;
        Quaternion facePhoto = Quaternion.LookRotation(-normal, imageUp);

        // The same authored path is used whatever direction the HMD turns.
        // It deliberately locks the *virtual* view for this short cutscene.
        _wantedHeadPosition = startHead;
        _wantedHeadRotation = startRotation;
        _lockPose = true;
        Application.onBeforeRender += ApplyPoseBeforeRender;
        _beforeRenderRegistered = true;

        float elapsed = 0f;
        while (elapsed < _duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _duration);

            // Smoothly lower the room music from the moment the photo dive starts.
            // Only the existing room soundtrack is faded; no new audio.
            if (_roomMusicSource != null)
            {
                float fadeT = Mathf.Clamp01(elapsed / _musicFadeDuration);
                float easedFade = fadeT * fadeT * (3f - 2f * fadeT);
                _roomMusicSource.volume = Mathf.Lerp(_musicInitialVolume, 0f, easedFade);
            }

            if (t < alignEnd)
            {
                // First move directly above the photo and turn the view
                // towards its CENTER. Both converge together smoothly.
                float u = Mathf.SmoothStep(0f, 1f, t / alignEnd);
                _wantedHeadPosition = Vector3.Lerp(startHead, abovePhoto, u);
                Vector3 toPhoto = photoCenter - _wantedHeadPosition;
                Quaternion look = toPhoto.sqrMagnitude > 0.00001f
                    ? Quaternion.LookRotation(toPhoto, imageUp) : facePhoto;
                _wantedHeadRotation = Quaternion.Slerp(startRotation, look, u);
            }
            else if (t < descendStart)
            {
                _wantedHeadPosition = abovePhoto;
                _wantedHeadRotation = facePhoto;
            }
            else
            {
                // The image remains centered while moving perpendicularly
                // through its plane. There is no head-driven curve here.
                float u = Mathf.Clamp01((t - descendStart) / (1f - descendStart));
                // Ease IN, not ease out: almost stationary when the plunge
                // starts, then continually accelerate towards the photo.
                // No camera shake, no artificial FOV changes.
                float eased = Mathf.Pow(u, 2.45f);
                _wantedHeadPosition = Vector3.Lerp(abovePhoto, throughPhoto, eased);
                _wantedHeadRotation = facePhoto;
            }

            ApplyLockedHeadPose();

            // Build a visual crescendo rather than a uniform fade.
            // All effects are cheap, transparent World Space UI in the
            // tracked XR camera (no screen-space blur, no FOV modification).
            float diveT = Mathf.Clamp01((t - descendStart) / (1f - descendStart));
            float finishFade = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((t - 0.94f) / 0.055f));

            // Tunnel-like peripheral stretch, not a full-screen blur:
            // two staggered copies of the existing radial-line texture
            // repeatedly expand outwards. Their speed increases with the
            // descent, while the photograph stays clear in the centre.
            float tunnelT = Mathf.Clamp01((t - descendStart) / (0.96f - descendStart));
            UpdateTunnelStretch(_speedStreaks, _speedStreaksRect,
                tunnelT, 0.04f, 0.80f, finishFade);
            UpdateTunnelStretch(_speedStreaksSecond, _speedStreaksSecondRect,
                tunnelT, 0.54f, 0.62f, finishFade);

            // The existing warm ring brightens before the final plunge.
            float lightIn = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((t - 0.60f) / 0.16f));
            _softPortalLight.color = new Color(1f, 1f, 1f,
                0.96f * lightIn * finishFade);
            _softPortalLightRect.localScale = Vector3.one *
                Mathf.Lerp(0.56f, 1.52f, Mathf.Pow(diveT, 0.77f));

            // Two successive expanding rings create an unmistakable portal
            // activation. They are image overlays, not physical world shocks.
            UpdateShockwave(_shockwaveA, _shockwaveARect, t, 0.64f, 0.24f, 0.84f);
            UpdateShockwave(_shockwaveB, _shockwaveBRect, t, 0.77f, 0.18f, 0.67f);

            // One soft, non-strobing warm highlight right at penetration.
            // No abrupt all-white frame (uncomfortable in a headset).
            float flashIn = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((t - 0.86f) / 0.055f));
            float flashOut = 1f - Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((t - 0.925f) / 0.055f));
            _finalWarmFlash.color = new Color(1f, 1f, 1f,
                0.60f * flashIn * flashOut);

            // The border of the room contracts to darkness while the photo
            // stays visible through the center until the penetration point.
            float vignetteT = Mathf.Clamp01((t - 0.70f) / 0.25f);
            _vignette.color = new Color(1f, 1f, 1f,
                Mathf.SmoothStep(0f, 0.87f, vignetteT));
            float blackoutT = Mathf.Clamp01((t - 0.94f) / 0.06f);
            _black.color = new Color(0f, 0f, 0f,
                Mathf.SmoothStep(0f, 1f, blackoutT));
            yield return null;
        }

        // Finish on a black screen, then load the existing Courtyard Scene.
        _black.color = Color.black;
        // No background music should be left playing after the black screen.
        if (_roomMusicSource != null)
        {
            _roomMusicSource.volume = 0f;
            _roomMusicSource.Stop();
        }
        _vignette.color = Color.white;
        _speedStreaks.color = new Color(1f, 1f, 1f, 0f);
        _speedStreaksSecond.color = new Color(1f, 1f, 1f, 0f);
        _softPortalLight.color = new Color(1f, 1f, 1f, 0f);
        _shockwaveA.color = new Color(1f, 1f, 1f, 0f);
        _shockwaveB.color = new Color(1f, 1f, 1f, 0f);
        _finalWarmFlash.color = new Color(1f, 1f, 1f, 0f);
        _headCamera.clearFlags = CameraClearFlags.SolidColor;
        _headCamera.backgroundColor = Color.black;
        _headCamera.cullingMask = 0;
        _lockPose = false;
        if (_beforeRenderRegistered)
        {
            Application.onBeforeRender -= ApplyPoseBeforeRender;
            _beforeRenderRegistered = false;
        }
        Debug.Log("[UBCO Photo Dive] Black screen reached. Loading CoutyardMain.");

        // Abraham's GameManager survives LoadSceneMode.Single by using
        // DontDestroyOnLoad. Remove the room instance first, so the new
        // CoutyardMain GameManager can bind to its own XR Origin and input.
        if (GameManager.Instance != null)
        {
            Destroy(GameManager.Instance.gameObject);
            yield return null; // Complete destruction before the new scene's Awake.
        }

        // Keep all existing dive visuals and audio fades unchanged.
        // CoutyardMain is intentionally spelled without the first 'r',
        // matching Assets/_GameData/Abraham/Scene/CoutyardMain.unity.
        yield return SceneManager.LoadSceneAsync(
            "CoutyardMain", LoadSceneMode.Single);
    }

    // A simple Quest-friendly illusion of the surroundings stretching
    // outward. The pre-generated texture never changes; only two transparent
    // Canvas images are scaled. No URP motion blur or per-frame texture work.
    private static void UpdateTunnelStretch(RawImage image, RectTransform rect,
        float progress, float offset, float maxAlpha, float finishFade)
    {
        // The number of outward pulses grows cubically, so there is almost
        // no motion at first, then increasingly rapid radial flow.
        float acceleratedCycles = 2.25f * progress * progress * progress;
        float phase = Mathf.Repeat(offset + acceleratedCycles, 1f);
        float pulse = Mathf.Sin(phase * Mathf.PI);
        float appear = Mathf.SmoothStep(0f, 1f,
            Mathf.Clamp01(progress / 0.24f));
        float strength = Mathf.Lerp(0.35f, 1f,
            progress * progress);
        image.color = new Color(1f, 1f, 1f,
            maxAlpha * pulse * appear * strength * finishFade);
        rect.localScale = Vector3.one * Mathf.Lerp(0.45f, 3.0f, phase);
    }

    private static void UpdateShockwave(RawImage ring, RectTransform rect,
        float time, float start, float length, float peakAlpha)
    {
        float u = Mathf.Clamp01((time - start) / length);
        float visible = Mathf.Sin(u * Mathf.PI);
        ring.color = new Color(1f, 1f, 1f,
            time >= start && time <= start + length ? peakAlpha * visible : 0f);
        rect.localScale = Vector3.one * Mathf.Lerp(0.34f, 1.90f, u);
    }

    private void LateUpdate()
    {
        // Head tracking may update after the coroutine's movement.
        ApplyLockedHeadPose();
    }

    private void ApplyPoseBeforeRender()
    {
        // Input System TrackedPoseDriver may also update just before render.
        // This callback is registered after the existing XR rig's callbacks.
        ApplyLockedHeadPose();
    }

    private void ApplyLockedHeadPose()
    {
        if (!_lockPose || _rig == null || _headCamera == null) return;

        // Never change the camera's tracked local Transform or its driver.
        // Instead counter-transform its parent (Abraham's XR Origin), so the
        // final world-space HMD pose is our cinematic path, not the live pose.
        Quaternion rigRotation = _rig.rotation;
        Vector3 headLocalPosition = _rig.InverseTransformPoint(_headCamera.transform.position);
        Quaternion headLocalRotation = Quaternion.Inverse(rigRotation) *
                                       _headCamera.transform.rotation;

        _rig.rotation = _wantedHeadRotation * Quaternion.Inverse(headLocalRotation);
        Vector3 worldHeadOffset = _rig.TransformPoint(headLocalPosition) - _rig.position;
        _rig.position = _wantedHeadPosition - worldHeadOffset;
    }

    private void SetupHeadLockedFade()
    {
        // World-space UGUI works with the existing stereo/XR camera and URP.
        // Unlike ScreenSpaceOverlay, it remains attached to both VR eyes.
        GameObject canvasObject = new GameObject("Photo Dive Headset Fade",
            typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(_headCamera.transform, false);
        RectTransform canvasRect = (RectTransform)canvasObject.transform;
        canvasRect.localPosition = new Vector3(0f, 0f, 0.40f);
        canvasRect.localRotation = Quaternion.identity;
        canvasRect.localScale = Vector3.one * 0.001f;
        canvasRect.sizeDelta = new Vector2(1600f, 1600f);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = _headCamera;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 1000;

        GameObject vignetteObject = new GameObject("Soft Black Tunnel",
            typeof(RectTransform), typeof(RawImage));
        vignetteObject.transform.SetParent(canvasObject.transform, false);
        Stretch(vignetteObject.GetComponent<RectTransform>());
        _vignette = vignetteObject.GetComponent<RawImage>();
        _vignette.raycastTarget = false;
        _vignetteTexture = MakeVignetteTexture();
        _vignette.texture = _vignetteTexture;
        _vignette.color = new Color(1f, 1f, 1f, 0f);

        // An annular, translucent warm light cue expands near the image
        // plane. Kept outside the center to avoid hiding the photograph.
        GameObject portalLightObject = new GameObject("Soft expanding portal light",
            typeof(RectTransform), typeof(RawImage));
        portalLightObject.transform.SetParent(canvasObject.transform, false);
        _softPortalLightRect = portalLightObject.GetComponent<RectTransform>();
        Stretch(_softPortalLightRect);
        _softPortalLight = portalLightObject.GetComponent<RawImage>();
        _softPortalLight.raycastTarget = false;
        _softPortalLightTexture = MakeSoftPortalLightTexture();
        _softPortalLight.texture = _softPortalLightTexture;
        _softPortalLight.color = new Color(1f, 1f, 1f, 0f);

        GameObject shockAObject = new GameObject("Portal shockwave A",
            typeof(RectTransform), typeof(RawImage));
        shockAObject.transform.SetParent(canvasObject.transform, false);
        _shockwaveARect = shockAObject.GetComponent<RectTransform>();
        Stretch(_shockwaveARect);
        _shockwaveA = shockAObject.GetComponent<RawImage>();
        _shockwaveA.raycastTarget = false;
        _shockwaveA.texture = _softPortalLightTexture;
        _shockwaveA.color = new Color(1f, 1f, 1f, 0f);

        GameObject shockBObject = new GameObject("Portal shockwave B",
            typeof(RectTransform), typeof(RawImage));
        shockBObject.transform.SetParent(canvasObject.transform, false);
        _shockwaveBRect = shockBObject.GetComponent<RectTransform>();
        Stretch(_shockwaveBRect);
        _shockwaveB = shockBObject.GetComponent<RawImage>();
        _shockwaveB.raycastTarget = false;
        _shockwaveB.texture = _softPortalLightTexture;
        _shockwaveB.color = new Color(1f, 1f, 1f, 0f);

        // The lines are drawn once into a tiny procedural RGBA texture, not
        // rendered by an expensive VR post-process/motion-blur pass.
        GameObject streakObject = new GameObject("Peripheral Wide-Angle Flow",
            typeof(RectTransform), typeof(RawImage));
        streakObject.transform.SetParent(canvasObject.transform, false);
        _speedStreaksRect = streakObject.GetComponent<RectTransform>();
        Stretch(_speedStreaksRect);
        _speedStreaks = streakObject.GetComponent<RawImage>();
        _speedStreaks.raycastTarget = false;
        _speedStreakTexture = MakeSpeedStreakTexture();
        _speedStreaks.texture = _speedStreakTexture;
        _speedStreaks.color = new Color(1f, 1f, 1f, 0f);

        // A second copy of the SAME texture, phase-shifted in time.
        // This creates a continuous tunnel pull without new art assets.
        GameObject secondStreakObject = new GameObject("Peripheral Stretch Flow B",
            typeof(RectTransform), typeof(RawImage));
        secondStreakObject.transform.SetParent(canvasObject.transform, false);
        _speedStreaksSecondRect = secondStreakObject.GetComponent<RectTransform>();
        Stretch(_speedStreaksSecondRect);
        _speedStreaksSecond = secondStreakObject.GetComponent<RawImage>();
        _speedStreaksSecond.raycastTarget = false;
        _speedStreaksSecond.texture = _speedStreakTexture;
        _speedStreaksSecond.color = new Color(1f, 1f, 1f, 0f);

        // Final flash is a separate, single gentle glow. It does not
        // flicker or use URP post-processing.
        GameObject flashObject = new GameObject("Penetration warm light",
            typeof(RectTransform), typeof(RawImage));
        flashObject.transform.SetParent(canvasObject.transform, false);
        Stretch(flashObject.GetComponent<RectTransform>());
        _finalWarmFlash = flashObject.GetComponent<RawImage>();
        _finalWarmFlash.raycastTarget = false;
        _finalFlashTexture = MakeFinalFlashTexture();
        _finalWarmFlash.texture = _finalFlashTexture;
        _finalWarmFlash.color = new Color(1f, 1f, 1f, 0f);

        GameObject blackObject = new GameObject("Final Blackout",
            typeof(RectTransform), typeof(Image));
        blackObject.transform.SetParent(canvasObject.transform, false);
        Stretch(blackObject.GetComponent<RectTransform>());
        _black = blackObject.GetComponent<Image>();
        _black.raycastTarget = false;
        _black.color = new Color(0f, 0f, 0f, 0f);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localPosition = Vector3.zero;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
    }

    private static Texture2D MakeVignetteTexture()
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "PhotoDive_RadialBlack";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            float fade = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((radius - 0.16f) / 0.72f));
            pixels[y * size + x] = new Color(0f, 0f, 0f, fade);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D MakeSoftPortalLightTexture()
    {
        const int size = 192;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "PhotoDive_SoftWarmLight";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + .5f) / size * 2f - 1f;
            float dy = (y + .5f) / size * 2f - 1f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            // Gaussian-like annular highlights: soft instead of flashing.
            float r1 = (radius - .61f) / .18f;
            float r2 = (radius - .92f) / .31f;
            float alpha = .56f * Mathf.Exp(-r1 * r1)
                        + .18f * Mathf.Exp(-r2 * r2);
            alpha *= Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((radius - .27f) / .18f));
            pixels[y * size + x] = new Color(1f, .78f, .45f,
                Mathf.Clamp01(alpha));
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D MakeFinalFlashTexture()
    {
        const int size = 128;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "PhotoDive_OneSoftFlash";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + .5f) / size * 2f - 1f;
            float dy = (y + .5f) / size * 2f - 1f;
            float r2 = dx * dx + dy * dy;
            float alpha = .85f * Mathf.Exp(-r2 * 2.7f);
            pixels[y * size + x] = new Color(1f, .87f, .67f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    // Radial speed cues remain transparent in the center, so the photo stays
    // clearly visible as it grows. Pseudo-random placement is deterministic.
    private static Texture2D MakeSpeedStreakTexture()
    {
        const int size = 256;
        const int sectors = 64;
        const float twoPi = Mathf.PI * 2f;
        float step = twoPi / sectors;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "PhotoDive_PeripheralFlow";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f) / size * 2f - 1f;
            float dy = (y + 0.5f) / size * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            if (r < 0.30f)
            {
                pixels[y * size + x] = Color.clear;
                continue;
            }

            float angle = Mathf.Atan2(dy, dx) + Mathf.PI;
            int index = Mathf.Min(sectors - 1, Mathf.FloorToInt(angle / step));
            float seed = Mathf.Repeat(Mathf.Sin((index + 1) * 12.9898f) * 43758.5453f, 1f);
            float centerAngle = (index + 0.22f + 0.56f * seed) * step;
            float delta = Mathf.Abs(angle - centerAngle);
            float halfWidth = step * (0.055f + seed * 0.018f);
            float line = 1f - Mathf.SmoothStep(halfWidth * 0.3f, halfWidth, delta);
            float begin = 0.32f + 0.27f * seed;
            float inner = Mathf.SmoothStep(begin, begin + 0.18f, r);
            float outer = 1f - Mathf.SmoothStep(1.12f, 1.43f, r);
            float alpha = line * inner * outer * 0.70f;
            pixels[y * size + x] = new Color(0.84f, 0.92f, 1f, alpha);
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void OnDestroy()
    {
        // In case the starting room is unloaded during the opening fade,
        // never leave the next scene globally muted.
        if (_controlsIntroMasterVolume)
        {
            AudioListener.volume = _introMasterVolumeBeforeFade;
            _controlsIntroMasterVolume = false;
        }
        if (_beforeRenderRegistered)
        {
            Application.onBeforeRender -= ApplyPoseBeforeRender;
            _beforeRenderRegistered = false;
        }
        if (!_isIntroInstance) _isRunning = false;
        if (_vignetteTexture != null) Destroy(_vignetteTexture);
        if (_speedStreakTexture != null) Destroy(_speedStreakTexture);
        if (_softPortalLightTexture != null) Destroy(_softPortalLightTexture);
        if (_finalFlashTexture != null) Destroy(_finalFlashTexture);
    }
}
