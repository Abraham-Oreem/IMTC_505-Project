using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class InitialRoomTutorial : MonoBehaviour
{
    [System.Serializable]
    private class IntroPage
    {
        public string title;
        [TextArea(2, 4)] public string body;
    }

    [Header("References")]
    [SerializeField] private UBCOJournalRoomGuide guide;
    [SerializeField] private Transform targetPoint;
    [SerializeField] private ClubInfoPanel introPanel;

    [Header("Intro Pages")]
    [SerializeField] private string introKicker = "MOVE-IN DAY";
    [SerializeField] private string nextLabel = "Next";
    [SerializeField] private string beginLabel = "Let's begin";
    [SerializeField] private IntroPage[] introPages =
    {
        new IntroPage { title = "WELCOME TO UBCO", body = "You just moved in. Boxes unpacked… well, almost." },
        new IntroPage { title = "A FRESH START", body = "Your room is empty. No photos, no trophies, no stories, yet." },
        new IntroPage { title = "OUT THERE", body = "The courtyard is full of clubs waiting for you to try something new." },
        new IntroPage { title = "MAKE MEMORIES", body = "Every club you finish leaves a keepsake. Bring them home and watch this room come alive." },
        new IntroPage { title = "YOUR JOURNAL", body = "This journal is your way out to campus. Let's learn the basics first." }
    };
    [SerializeField] private float firstPageTextDelay = 2f;
    [SerializeField] private float pageTextDelay = 0.6f;
    [SerializeField] private float hintDelay = 2f;
    [SerializeField] private float charactersPerSecond = 30f;

    [Header("Typing Sound")]
    [Tooltip("Optional. A soft click is generated when empty.")]
    [SerializeField] private AudioClip typingClip;
    [Range(0f, 1f)]
    [SerializeField] private float typingVolume = 0.35f;
    [SerializeField] private float typingMinInterval = 0.035f;

    [Header("Steps")]
    [SerializeField] private float stepDelay = 0.5f;
    [SerializeField] private float turnDegreesNeeded = 15f;
    [SerializeField] private float targetRadius = 0.45f;

    [Header("Target Ring")]
    [SerializeField] private Color ringColor = new Color(1f, 0.87f, 0.22f);
    [SerializeField] private Color pulseColor = new Color(1f, 0.8f, 0.12f);
    [SerializeField] private float ringStartRadius = 0.05f;
    [SerializeField] private float ringRadius = 0.4f;
    [SerializeField] private float ringWidth = 0.05f;
    [SerializeField] private float pulseStartRadius = 0.3f;
    [SerializeField] private float pulseEndRadius = 0.85f;
    [SerializeField] private float pulseWidth = 0.035f;
    [SerializeField] private float ringAppearTime = 0.85f;
    [SerializeField] private float ringRetractTime = 0.4f;
    [SerializeField] private float pulseSpeed = 0.72f;
    [SerializeField] private float breatheSpeed = 3.8f;
    [SerializeField] private float floorOffset = 0.045f;
    [SerializeField] private int ringSegments = 64;

    [Header("Book")]
    [SerializeField] private float aimTriggerThreshold = 0.55f;
    [SerializeField] private float photoAimDistance = 3.5f;

    private Transform head;
    private Transform origin;
    private InputManager input;
    private HandInteractor leftHand;
    private HandInteractor rightHand;

    private GameObject marker;
    private LineRenderer ring;
    private LineRenderer pulse;
    private Material ringMaterial;
    private float markerTime;

    private Hand currentHand;
    private ControllerButton currentButton;
    private string currentText;
    private bool hasCurrent;

    private bool bPressed;
    private AudioSource typingSource;
    private AudioClip generatedClip;
    private float lastTypingSound;

    private PlayerLocomotion locomotion;

    private void Start()
    {
        locomotion = FindFirstObjectByType<PlayerLocomotion>();
        if (IsFirstVisit() && locomotion != null)
        {
            locomotion.SetCanTurn(false);
            locomotion.SetCanTeleport(false);
        }
        StartCoroutine(Run());
    }

    private bool IsFirstVisit() => introPanel != null
        ? introPanel.transform.parent.gameObject.activeInHierarchy
        : guide != null && guide.welcomeSign != null && guide.welcomeSign.gameObject.activeInHierarchy;

    private void OnDestroy()
    {
        if (input != null) input.RightSecondaryPressed -= OnBPressed;
        if (ringMaterial != null) Destroy(ringMaterial);
        if (generatedClip != null) Destroy(generatedClip);
    }

    private void OnBPressed() => bPressed = true;

    private IEnumerator Run()
    {
        if (guide == null) guide = FindFirstObjectByType<UBCOJournalRoomGuide>();

        yield return new WaitUntil(() =>
            ControllerHints.Left != null && ControllerHints.Right != null &&
            GameManager.Instance != null && GameManager.Instance.VRInput != null &&
            Camera.main != null);

        input = GameManager.Instance.VRInput;
        head = Camera.main.transform;
        if (GameManager.Instance.player != null) locomotion = GameManager.Instance.player;
        origin = locomotion != null ? locomotion.transform : head.root;
        FindHands();

        bool firstVisit = IsFirstVisit();

        if (firstVisit)
        {
            yield return IntroPages();
            yield return new WaitForSecondsRealtime(stepDelay);
            yield return TurnStep();
            yield return new WaitForSecondsRealtime(stepDelay);
            yield return TeleportStep();
            yield return new WaitForSecondsRealtime(stepDelay);
        }

        yield return BookStep();
    }

    private IEnumerator IntroPages()
    {
        if (introPanel == null || introPages == null || introPages.Length == 0)
        {
            bool pressed = false;
            ControllerHints.ShowHint(ControllerButton.B, "Press B to begin your journey", "Welcome", () => pressed = true);
            yield return new WaitUntil(() => pressed);
            yield break;
        }

        SetupTypingAudio();
        input.RightSecondaryPressed += OnBPressed;
        TMPro.TMP_Text body = introPanel.transform.Find("Body").GetComponent<TMPro.TMP_Text>();
        TMPro.TMP_Text kicker = introPanel.transform.Find("Kicker").GetComponent<TMPro.TMP_Text>();
        PlaySound(SoundID.PanelOpen);

        for (int i = 0; i < introPages.Length; i++)
        {
            bool last = i == introPages.Length - 1;
            IntroPage page = introPages[i];

            introPanel.SetContext(introKicker, i, introPages.Length, true);
            introPanel.Show(page.title, page.body, null, last ? beginLabel : nextLabel);
            if (kicker != null) kicker.text = introKicker;
            body.maxVisibleCharacters = 0;
            body.ForceMeshUpdate();
            int total = body.textInfo.characterCount;
            bPressed = false;

            float wait = i == 0 ? firstPageTextDelay : pageTextDelay;
            while (wait > 0f && !bPressed)
            {
                wait -= Time.unscaledDeltaTime;
                yield return null;
            }

            float shown = 0f;
            int visible = 0;
            while (visible < total && !bPressed)
            {
                shown += Time.unscaledDeltaTime * charactersPerSecond;
                int next = Mathf.Min(total, Mathf.FloorToInt(shown));
                for (int c = visible; c < next; c++)
                    if (!char.IsWhiteSpace(body.textInfo.characterInfo[c].character)) PlayTypingClick();
                visible = next;
                body.maxVisibleCharacters = visible;
                yield return null;
            }
            body.maxVisibleCharacters = total;
            bPressed = false;

            float hintTimer = hintDelay;
            bool hintShown = false;
            while (!bPressed)
            {
                if (!hintShown)
                {
                    hintTimer -= Time.unscaledDeltaTime;
                    if (hintTimer <= 0f)
                    {
                        hintShown = true;
                        ControllerHints.ShowHint(ControllerButton.B,
                            last ? "Press B to start the tutorial" : "Press B for the next page",
                            last ? beginLabel : nextLabel, null, true);
                    }
                }
                yield return null;
            }

            ControllerHints.HideHint(ControllerButton.B);
            PlaySound(last ? SoundID.PanelClose : SoundID.NextStep);
        }

        input.RightSecondaryPressed -= OnBPressed;
        body.maxVisibleCharacters = 99999;
        introPanel.Hide();
    }

    private void PlaySound(SoundID id)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayOneShot(id);
    }

    private void SetupTypingAudio()
    {
        if (typingSource != null) return;
        typingSource = introPanel.gameObject.AddComponent<AudioSource>();
        typingSource.playOnAwake = false;
        typingSource.spatialBlend = 0.6f;
        typingSource.volume = typingVolume;
        if (typingClip == null) typingClip = generatedClip = CreateTypingClick();
    }

    private void PlayTypingClick()
    {
        if (typingSource == null || typingClip == null) return;
        if (Time.unscaledTime - lastTypingSound < typingMinInterval) return;
        lastTypingSound = Time.unscaledTime;
        typingSource.pitch = Random.Range(0.9f, 1.12f);
        typingSource.PlayOneShot(typingClip, Random.Range(0.75f, 1f));
    }

    private static AudioClip CreateTypingClick()
    {
        const int sampleRate = 44100;
        int length = Mathf.RoundToInt(sampleRate * 0.04f);
        float[] data = new float[length];
        System.Random random = new System.Random(7);
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)sampleRate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            float click = noise * Mathf.Exp(-t * 180f) * 0.6f;
            float body = Mathf.Sin(2f * Mathf.PI * 1800f * t) * Mathf.Exp(-t * 120f) * 0.35f;
            float thump = Mathf.Sin(2f * Mathf.PI * 240f * t) * Mathf.Exp(-t * 60f) * 0.25f;
            data[i] = Mathf.Clamp(click + body + thump, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create("TypingClick", length, 1, sampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private IEnumerator TurnStep()
    {
        if (locomotion != null) locomotion.SetCanTurn(true);
        float startYaw = origin.eulerAngles.y;
        ControllerHints.ShowHint(Hand.Left, ControllerButton.Thumbstick,
            "Push the left thumbstick left or right to turn around", "Turn", null, false);
        yield return new WaitUntil(() =>
            Mathf.Abs(Mathf.DeltaAngle(origin.eulerAngles.y, startYaw)) >= turnDegreesNeeded);
        ControllerHints.HideHint(Hand.Left, ControllerButton.Thumbstick);
        if (leftHand != null) leftHand.SendHaptic(0.3f, 0.06f);
    }

    private IEnumerator TeleportStep()
    {
        if (locomotion != null) locomotion.SetCanTeleport(true);
        if (targetPoint == null) yield break;

        ShowMarker();
        ControllerHints.ShowHint(Hand.Right, ControllerButton.Thumbstick,
            "Push the right thumbstick forward, aim at the glowing circle and let go to teleport", "Teleport", null, false);

        while (!HeadNearTarget())
        {
            markerTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(markerTime / Mathf.Max(0.01f, ringAppearTime));
            DrawMarker(1f - Mathf.Pow(1f - t, 3f));
            yield return null;
        }

        ControllerHints.HideHint(Hand.Right, ControllerButton.Thumbstick);
        if (rightHand != null) rightHand.SendHaptic(0.3f, 0.06f);

        float retract = 0f;
        while (retract < ringRetractTime)
        {
            retract += Time.unscaledDeltaTime;
            markerTime += Time.unscaledDeltaTime;
            DrawMarker(1f - Mathf.SmoothStep(0f, 1f, retract / Mathf.Max(0.01f, ringRetractTime)));
            yield return null;
        }
        HideMarker();
    }

    private IEnumerator BookStep()
    {
        if (guide == null) yield break;
        yield return new WaitUntil(() => guide.Book != null);

        guide.StartGuidance();
        UBCOJournalVRController book = guide.Book;

        while (!guide.DiveStarted)
        {
            UpdateBookHint(book);
            yield return null;
        }

        ClearCurrentHint();
    }

    private void UpdateBookHint(UBCOJournalVRController book)
    {
        bool coverOpen = book.frontCover != null && book.frontCover.turnProgress > 0.94f;
        bool photoVisible = coverOpen && book.page01 != null && book.page01.turnProgress < 0.12f;

        if (!coverOpen)
        {
            SetHint(Hand.Right, ControllerButton.Grip,
                "Reach for the edge of the journal, hold Grip and pull to open the cover", "Open the Journal");
            return;
        }

        if (!photoVisible)
        {
            SetHint(Hand.Right, ControllerButton.Grip,
                "Hold Grip on the page edge and turn back to the campus photo", "Find the Photo");
            return;
        }

        HandInteractor aiming = null;
        if (IsAimingAtPhoto(rightHand, book, input.RightTrigger)) aiming = rightHand;
        else if (IsAimingAtPhoto(leftHand, book, input.LeftTrigger)) aiming = leftHand;

        if (aiming == null)
        {
            SetHint(Hand.Right, ControllerButton.Trigger,
                "Hold Trigger and point at the campus photo", "Aim at the Photo");
            return;
        }

        SetHint(aiming.Hand, ControllerButton.Grip,
            "Keep aiming and press Grip to step into the campus", "Enter the Campus");
    }

    private bool IsAimingAtPhoto(HandInteractor hand, UBCOJournalVRController book, float trigger)
    {
        if (hand == null || book.campusPhotoClickArea == null || trigger < aimTriggerThreshold) return false;
        Ray ray = new Ray(hand.RayOrigin.position, hand.RayDirection);
        return book.campusPhotoClickArea.Raycast(ray, out RaycastHit _, photoAimDistance);
    }

    private void SetHint(Hand hand, ControllerButton button, string text, string title)
    {
        if (hasCurrent && currentHand == hand && currentButton == button && currentText == text) return;

        if (hasCurrent && (currentHand != hand || currentButton != button))
            ControllerHints.HideHint(currentHand, currentButton);

        ControllerHints.ShowHint(hand, button, text, title, null, false);
        currentHand = hand;
        currentButton = button;
        currentText = text;
        hasCurrent = true;
    }

    private void ClearCurrentHint()
    {
        if (!hasCurrent) return;
        ControllerHints.HideHint(currentHand, currentButton);
        hasCurrent = false;
    }

    private void FindHands()
    {
        foreach (HandInteractor hand in FindObjectsByType<HandInteractor>(FindObjectsSortMode.None))
        {
            if (hand.Hand == Hand.Left) leftHand = hand;
            else rightHand = hand;
        }
    }

    private bool HeadNearTarget()
    {
        Vector3 offset = head.position - targetPoint.position;
        offset.y = 0f;
        return offset.magnitude <= targetRadius;
    }

    private void ShowMarker()
    {
        if (marker == null) BuildMarker();
        markerTime = 0f;
        marker.SetActive(true);
        DrawMarker(0f);
    }

    private void HideMarker()
    {
        if (marker != null) marker.SetActive(false);
    }

    private void BuildMarker()
    {
        marker = new GameObject("TeleportTargetRing");

        Shader shader = Resources.Load<Shader>("TutorialBeaconGlow");
        bool hdr = shader != null && shader.isSupported;
        if (!hdr) shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        ringMaterial = new Material(shader);
        if (hdr) ringMaterial.SetFloat("_Intensity", 3.2f);
        ringMaterial.renderQueue = 3001;

        ring = CreateRingLine("Ground ring", ringWidth);
        pulse = CreateRingLine("Pulse", pulseWidth);
    }

    private LineRenderer CreateRingLine(string lineName, float width)
    {
        GameObject go = new GameObject(lineName);
        go.transform.SetParent(marker.transform, false);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.loop = true;
        line.positionCount = ringSegments;
        line.widthMultiplier = width;
        line.numCapVertices = 3;
        line.alignment = LineAlignment.TransformZ;
        line.sharedMaterial = ringMaterial;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private void DrawMarker(float rise)
    {
        if (marker == null) return;

        float wave = Mathf.Repeat(markerTime * pulseSpeed, 1f);
        float breathe = 0.5f + 0.5f * Mathf.Sin(markerTime * breatheSpeed);
        Vector3 floor = targetPoint.position + Vector3.up * floorOffset;

        float radius = Mathf.Lerp(ringStartRadius, ringRadius, rise) * (0.96f + 0.04f * breathe);
        Circle(ring, floor, radius);
        SetLineColor(ring, new Color(ringColor.r, ringColor.g, ringColor.b, rise));

        Circle(pulse, floor + Vector3.up * 0.005f, Mathf.Lerp(pulseStartRadius, pulseEndRadius, wave) * rise);
        SetLineColor(pulse, new Color(pulseColor.r, pulseColor.g, pulseColor.b, (1f - wave) * rise * 0.7f));
    }

    private static void Circle(LineRenderer line, Vector3 center, float radius)
    {
        for (int i = 0; i < line.positionCount; i++)
        {
            float a = i * 2f * Mathf.PI / line.positionCount;
            line.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
    }

    private static void SetLineColor(LineRenderer line, Color color)
    {
        line.startColor = color;
        line.endColor = color;
    }
}
