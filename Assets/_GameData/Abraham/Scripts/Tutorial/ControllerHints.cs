using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum ControllerButton
{
    X,
    Y,
    A,
    B,
    Menu,
    Thumbstick,
    Grip,
    Trigger
}

public class ControllerHints : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private Hand hand;
    [Tooltip("Root of the controller model. Defaults to this object.")]
    [SerializeField] private Transform modelRoot;
    [SerializeField] private Material lineMaterial;
    [SerializeField] private Sprite headerSprite;

    [Header("Button Overrides (optional)")]
    [SerializeField] private Renderer primaryButton;
    [SerializeField] private Renderer secondaryButton;
    [SerializeField] private Renderer menuButton;
    [SerializeField] private Renderer thumbstick;
    [SerializeField] private Renderer grip;
    [SerializeField] private Renderer trigger;

    [Header("Highlight")]
    [SerializeField] private Color highlightColor = new Color(0.2f, 0.62f, 1f);
    [SerializeField] private float pulseSpeed = 4f;

    [Header("Line")]
    [SerializeField] private Color lineColor = Color.white;
    [SerializeField] private float lineWidth = 0.002f;
    [SerializeField] private float startDotSize = 0.0065f;
    [SerializeField] private float dotSize = 0.0045f;
    [SerializeField] private float riseLength = 0.075f;
    [SerializeField] private float runLength = 0.04f;
    [Tooltip("Horizontal run for Trigger/Grip hints.")]
    [UnityEngine.Serialization.FormerlySerializedAs("downRunLength")]
    [SerializeField] private float sideButtonRunLength = 0.035f;
    [SerializeField] private float cornerRadius = 0.014f;
    [SerializeField] private int cornerSegments = 12;
    [SerializeField] private float stackGap = 0.01f;
    [SerializeField] private bool triggerAndGripPointDown = false;
    [Tooltip("Angle of the first leg for Trigger/Grip hints. 0 = straight up/down, 90 = straight out to the side.")]
    [Range(0f, 80f)]
    [UnityEngine.Serialization.FormerlySerializedAs("downLegAngle")]
    [SerializeField] private float sideButtonLegAngle = 45f;

    [Header("Animation")]
    [SerializeField] private float lineGrowTime = 0.45f;
    [SerializeField] private float headerFadeTime = 0.3f;
    [SerializeField] private float headerStartScale = 0.85f;

    [Header("Header")]
    [SerializeField] private float headerWidth = 170f;
    [SerializeField] private float headerScale = 0.0007f;
    [Tooltip("Where the line meets the header edge, as a fraction of its height from the top.")]
    [Range(0f, 1f)]
    [SerializeField] private float attachFromTop = 0.3f;
    [SerializeField] private Color headerBackground = new Color(0.09f, 0.09f, 0.11f, 1f);
    [SerializeField] private Color titleColor = new Color(0.45f, 0.75f, 1f);
    [SerializeField] private Color instructionColor = Color.white;
    [SerializeField] private float titleSize = 15f;
    [SerializeField] private float instructionSize = 13f;

    [Header("Press Detection")]
    [SerializeField] private float thumbstickPushThreshold = 0.6f;

    public static ControllerHints Left { get; private set; }
    public static ControllerHints Right { get; private set; }

    public Hand Hand => hand;

    private class Hint
    {
        public ControllerButton button;
        public Renderer target;
        public GameObject root;
        public Mesh lineMesh;
        public Transform startDot, endDot;
        public RectTransform header;
        public CanvasGroup headerGroup;
        public TMP_Text title, instruction;
        public float time;
        public bool showing;
        public int order;
        public Action onPressed;
        public bool hideOnPress;
        public MaterialPropertyBlock block;
        public Color originalColor;
    }

    private readonly Dictionary<ControllerButton, Hint> hints = new Dictionary<ControllerButton, Hint>();
    private readonly List<Hint> ordered = new List<Hint>();
    private readonly List<Vector3> pathPoints = new List<Vector3>();
    private readonly List<Vector3> drawPoints = new List<Vector3>();
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<int> triangles = new List<int>();
    private Transform hintRoot;
    private Material runtimeLineMaterial;
    private Camera cam;
    private InputManager input;
    private HandInteractor interactor;
    private bool thumbstickWasPushed;
    private int showCounter;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");

    private float TotalTime => Mathf.Max(0.01f, lineGrowTime) + Mathf.Max(0.01f, headerFadeTime);

    public static ControllerHints For(Hand hand) => hand == Hand.Left ? Left : Right;

    public static Hand DefaultHandFor(ControllerButton button) =>
        button == ControllerButton.A || button == ControllerButton.B ? Hand.Right : Hand.Left;

    public static void ShowHint(ControllerButton button, string instruction, string title = null, Action onPressed = null, bool hideOnPress = true)
    {
        ShowHint(DefaultHandFor(button), button, instruction, title, onPressed, hideOnPress);
    }

    public static void ShowHint(Hand hand, ControllerButton button, string instruction, string title = null, Action onPressed = null, bool hideOnPress = true)
    {
        ControllerHints hints = For(hand);
        if (hints != null) hints.Show(button, instruction, title, onPressed, hideOnPress);
        else Debug.LogWarning($"[ControllerHints] No ControllerHints registered for {hand} hand.");
    }

    public static void HideHint(Hand hand, ControllerButton button)
    {
        ControllerHints hints = For(hand);
        if (hints != null) hints.Hide(button);
    }

    public static void HideHint(ControllerButton button) => HideHint(DefaultHandFor(button), button);

    public static void HideAllHints()
    {
        if (Left != null) Left.HideAll();
        if (Right != null) Right.HideAll();
    }

    private void Awake()
    {
        if (modelRoot == null) modelRoot = transform;
        interactor = GetComponent<HandInteractor>();
        if (interactor != null) hand = interactor.Hand;
        AutoFindButtons();
    }

    private void OnEnable()
    {
        if (hand == Hand.Left) Left = this;
        else Right = this;
    }

    private void OnDisable()
    {
        if (Left == this) Left = null;
        if (Right == this) Right = null;
        HideAllImmediate();
    }

    private void Start() => TrySubscribe();

    private void OnDestroy()
    {
        Unsubscribe();
        foreach (Hint hint in hints.Values)
            if (hint.lineMesh != null) Destroy(hint.lineMesh);
        if (hintRoot != null) Destroy(hintRoot.gameObject);
        if (runtimeLineMaterial != null) Destroy(runtimeLineMaterial);
    }

    public bool IsShowing(ControllerButton button) =>
        hints.TryGetValue(button, out Hint hint) && hint.showing;

    public void Show(ControllerButton button, string instruction, string title = null, Action onPressed = null, bool hideOnPress = true)
    {
        Renderer target = GetTarget(button);
        if (target == null)
        {
            Debug.LogWarning($"[ControllerHints] {hand} controller has no renderer for {button}.");
            return;
        }

        Hint hint = GetOrCreateHint(button, target);
        hint.title.text = string.IsNullOrEmpty(title) ? DisplayName(button) : title;
        hint.instruction.text = instruction ?? string.Empty;
        hint.instruction.gameObject.SetActive(!string.IsNullOrEmpty(instruction));
        LayoutHeader(hint);

        if (!hint.showing)
        {
            hint.order = ++showCounter;
            if (interactor != null) interactor.SendHaptic(0.2f, 0.04f);
        }
        hint.showing = true;
        hint.onPressed = onPressed;
        hint.hideOnPress = hideOnPress;
        hint.root.SetActive(true);
    }

    public void Hide(ControllerButton button)
    {
        if (!hints.TryGetValue(button, out Hint hint)) return;
        hint.showing = false;
        hint.onPressed = null;
    }

    public void HideAll()
    {
        foreach (Hint hint in hints.Values)
        {
            hint.showing = false;
            hint.onPressed = null;
        }
    }

    private void HideAllImmediate()
    {
        foreach (Hint hint in hints.Values)
        {
            hint.showing = false;
            hint.onPressed = null;
            hint.time = 0f;
            if (hint.root != null) hint.root.SetActive(false);
            RestoreColor(hint);
        }
    }

    private void AutoFindButtons()
    {
        if (primaryButton == null) primaryButton = FindRenderer("Button_A");
        if (secondaryButton == null) secondaryButton = FindRenderer("Button_B");
        if (menuButton == null) menuButton = FindRenderer("Button_Home");
        if (thumbstick == null) thumbstick = FindRenderer("ThumbStick");
        if (grip == null) grip = FindRenderer("Bumper");
        if (trigger == null) trigger = FindRenderer("Trigger");
    }

    private Renderer FindRenderer(string objectName)
    {
        foreach (Renderer r in modelRoot.GetComponentsInChildren<Renderer>(true))
            if (r.gameObject.name == objectName) return r;
        return null;
    }

    private Renderer GetTarget(ControllerButton button)
    {
        switch (button)
        {
            case ControllerButton.X:
            case ControllerButton.A: return primaryButton;
            case ControllerButton.Y:
            case ControllerButton.B: return secondaryButton;
            case ControllerButton.Menu: return menuButton;
            case ControllerButton.Thumbstick: return thumbstick;
            case ControllerButton.Grip: return grip;
            case ControllerButton.Trigger: return trigger;
        }
        return null;
    }

    private string DisplayName(ControllerButton button)
    {
        switch (button)
        {
            case ControllerButton.X: return "X Button";
            case ControllerButton.Y: return "Y Button";
            case ControllerButton.A: return "A Button";
            case ControllerButton.B: return "B Button";
            case ControllerButton.Menu: return hand == Hand.Left ? "Menu Button" : "Meta Button";
            case ControllerButton.Thumbstick: return "Thumbstick";
            case ControllerButton.Grip: return "Grip";
            case ControllerButton.Trigger: return "Trigger";
        }
        return button.ToString();
    }

    private bool PointsDown(ControllerButton button) =>
        triggerAndGripPointDown && (button == ControllerButton.Trigger || button == ControllerButton.Grip);

    private Hint GetOrCreateHint(ControllerButton button, Renderer target)
    {
        if (hints.TryGetValue(button, out Hint existing)) return existing;

        if (hintRoot == null)
            hintRoot = new GameObject($"ControllerHints_{hand}").transform;

        if (runtimeLineMaterial == null)
        {
            runtimeLineMaterial = lineMaterial != null
                ? new Material(lineMaterial)
                : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (runtimeLineMaterial.HasProperty(BaseColorId)) runtimeLineMaterial.SetColor(BaseColorId, lineColor);
            if (runtimeLineMaterial.HasProperty(ColorId)) runtimeLineMaterial.SetColor(ColorId, lineColor);
        }

        Hint hint = new Hint { button = button, target = target, block = new MaterialPropertyBlock() };
        Material shared = target.sharedMaterial;
        hint.originalColor = shared != null && shared.HasProperty(BaseColorId) ? shared.GetColor(BaseColorId)
            : shared != null && shared.HasProperty(ColorId) ? shared.GetColor(ColorId) : Color.white;

        hint.root = new GameObject($"Hint_{button}");
        hint.root.transform.SetParent(hintRoot, false);

        GameObject lineObject = new GameObject("Line", typeof(MeshFilter), typeof(MeshRenderer));
        lineObject.transform.SetParent(hint.root.transform, false);
        hint.lineMesh = new Mesh { name = "HintLine" };
        hint.lineMesh.MarkDynamic();
        lineObject.GetComponent<MeshFilter>().sharedMesh = hint.lineMesh;
        MeshRenderer lineRenderer = lineObject.GetComponent<MeshRenderer>();
        lineRenderer.sharedMaterial = runtimeLineMaterial;
        lineRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;

        hint.startDot = CreateDot("StartDot", hint.root.transform, startDotSize);
        hint.endDot = CreateDot("EndDot", hint.root.transform, dotSize);

        CreateHeader(hint);

        hint.root.SetActive(false);
        hints[button] = hint;
        return hint;
    }

    private Transform CreateDot(string dotName, Transform parent, float size)
    {
        GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dot.name = dotName;
        Destroy(dot.GetComponent<Collider>());
        dot.transform.SetParent(parent, false);
        dot.transform.localScale = Vector3.one * size;
        MeshRenderer mr = dot.GetComponent<MeshRenderer>();
        mr.sharedMaterial = runtimeLineMaterial;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return dot.transform;
    }

    private void CreateHeader(Hint hint)
    {
        GameObject canvasObject = new GameObject("Header", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        canvasObject.transform.SetParent(hint.root.transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;
        hint.header = (RectTransform)canvasObject.transform;
        hint.header.localScale = Vector3.one * headerScale;
        hint.header.pivot = new Vector2(0.5f, 0.5f);
        hint.headerGroup = canvasObject.GetComponent<CanvasGroup>();
        hint.headerGroup.alpha = 0f;

        GameObject bgObject = new GameObject("Background", typeof(RectTransform), typeof(Image));
        bgObject.transform.SetParent(hint.header, false);
        RectTransform bgRect = (RectTransform)bgObject.transform;
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bg = bgObject.GetComponent<Image>();
        bg.color = headerBackground;
        bg.raycastTarget = false;
        if (headerSprite != null)
        {
            bg.sprite = headerSprite;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = 6f;
        }

        hint.title = CreateText("Title", hint.header, titleSize, FontStyles.Bold, titleColor);
        hint.instruction = CreateText("Instruction", hint.header, instructionSize, FontStyles.Normal, instructionColor);
    }

    private TMP_Text CreateText(string textName, RectTransform parent, float size, FontStyles style, Color color)
    {
        GameObject textObject = new GameObject(textName, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.raycastTarget = false;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        return text;
    }

    private void LayoutHeader(Hint hint)
    {
        const float padX = 12f;
        const float padY = 9f;
        const float spacing = 3f;
        float innerWidth = headerWidth - padX * 2f;

        float titleHeight = hint.title.GetPreferredValues(hint.title.text, innerWidth, 0f).y;
        RectTransform titleRect = hint.title.rectTransform;
        titleRect.anchoredPosition = new Vector2(0f, -padY);
        titleRect.sizeDelta = new Vector2(-padX * 2f, titleHeight);

        float height = padY + titleHeight + padY;
        if (hint.instruction.gameObject.activeSelf)
        {
            float bodyHeight = hint.instruction.GetPreferredValues(hint.instruction.text, innerWidth, 0f).y;
            RectTransform bodyRect = hint.instruction.rectTransform;
            bodyRect.anchoredPosition = new Vector2(0f, -(padY + titleHeight + spacing));
            bodyRect.sizeDelta = new Vector2(-padX * 2f, bodyHeight);
            height += spacing + bodyHeight;
        }

        hint.header.sizeDelta = new Vector2(headerWidth, height);
    }

    private void Update()
    {
        if (input == null) TrySubscribe();
        PollThumbstick();
    }

    private void LateUpdate()
    {
        if (hints.Count == 0) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        float dt = Time.unscaledDeltaTime;
        float upTop = float.NegativeInfinity;
        float downBottom = float.NegativeInfinity;

        ordered.Clear();
        ordered.AddRange(hints.Values);
        ordered.Sort((a, b) => a.order.CompareTo(b.order));

        foreach (Hint hint in ordered)
        {
            hint.time = Mathf.Clamp(hint.time + (hint.showing ? dt : -dt * 1.5f), 0f, TotalTime);

            if (hint.time <= 0f && !hint.showing)
            {
                if (hint.root.activeSelf)
                {
                    hint.root.SetActive(false);
                    RestoreColor(hint);
                }
                continue;
            }

            bool down = PointsDown(hint.button);
            float h = hint.header.sizeDelta.y * headerScale;
            float rise;
            if (down)
            {
                rise = Mathf.Max(riseLength, downBottom + stackGap + attachFromTop * h);
                downBottom = rise + (1f - attachFromTop) * h;
            }
            else
            {
                rise = Mathf.Max(riseLength, upTop + stackGap + (1f - attachFromTop) * h);
                upTop = rise + attachFromTop * h;
            }
            UpdateHint(hint, down, rise);
        }
    }

    private void BuildPath(Vector3 start, Vector3 legDirection, float legLength, Vector3 side, float run)
    {
        pathPoints.Clear();
        float r = Mathf.Min(cornerRadius, legLength * 0.9f, run * 0.9f);
        Vector3 elbow = start + legDirection * legLength;
        Vector3 cornerStart = elbow - legDirection * r;
        Vector3 cornerEnd = elbow + side * r;

        pathPoints.Add(start);
        int segments = Mathf.Max(2, cornerSegments);
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float u = 1f - t;
            pathPoints.Add(u * u * cornerStart + 2f * u * t * elbow + t * t * cornerEnd);
        }
        pathPoints.Add(elbow + side * run);
    }

    private Vector3 TrimPath(float fraction)
    {
        drawPoints.Clear();
        float total = 0f;
        for (int i = 1; i < pathPoints.Count; i++) total += Vector3.Distance(pathPoints[i - 1], pathPoints[i]);

        drawPoints.Add(pathPoints[0]);
        if (fraction >= 1f)
        {
            for (int i = 1; i < pathPoints.Count; i++) drawPoints.Add(pathPoints[i]);
            return drawPoints[drawPoints.Count - 1];
        }

        float remaining = total * fraction;
        for (int i = 1; i < pathPoints.Count; i++)
        {
            float seg = Vector3.Distance(pathPoints[i - 1], pathPoints[i]);
            if (remaining > seg)
            {
                drawPoints.Add(pathPoints[i]);
                remaining -= seg;
                continue;
            }
            if (remaining > 0.00001f) drawPoints.Add(Vector3.Lerp(pathPoints[i - 1], pathPoints[i], remaining / seg));
            break;
        }
        return drawPoints[drawPoints.Count - 1];
    }

    private void BuildRibbon(Mesh mesh, Vector3 eye)
    {
        mesh.Clear();
        if (drawPoints.Count < 2) return;

        vertices.Clear();
        triangles.Clear();
        float half = lineWidth * 0.5f;
        int count = drawPoints.Count;

        for (int i = 0; i < count; i++)
        {
            Vector3 prev = drawPoints[Mathf.Max(0, i - 1)];
            Vector3 next = drawPoints[Mathf.Min(count - 1, i + 1)];
            Vector3 tangent = next - prev;
            if (tangent.sqrMagnitude < 1e-12f) tangent = drawPoints[count - 1] - drawPoints[0];
            Vector3 normal = Vector3.Cross(tangent, drawPoints[i] - eye).normalized * half;
            vertices.Add(drawPoints[i] - normal);
            vertices.Add(drawPoints[i] + normal);

            if (i == 0) continue;
            int v = i * 2;
            triangles.Add(v - 2); triangles.Add(v - 1); triangles.Add(v);
            triangles.Add(v - 1); triangles.Add(v + 1); triangles.Add(v);
            triangles.Add(v - 2); triangles.Add(v); triangles.Add(v - 1);
            triangles.Add(v - 1); triangles.Add(v); triangles.Add(v + 1);
        }

        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    private void UpdateHint(Hint hint, bool down, float rise)
    {
        Transform camT = cam.transform;
        Vector3 up = camT.up * (down ? -1f : 1f);
        Vector3 side = camT.right * (hand == Hand.Left ? -1f : 1f);

        Vector3 start = hint.target.bounds.center;
        bool sideButton = hint.button == ControllerButton.Trigger || hint.button == ControllerButton.Grip;
        Vector3 legDirection = up;
        float legLength = rise;
        if (sideButton)
        {
            float angle = sideButtonLegAngle * Mathf.Deg2Rad;
            legDirection = (up * Mathf.Cos(angle) + side * Mathf.Sin(angle)).normalized;
            legLength = rise / Mathf.Max(0.2f, Mathf.Cos(angle));
        }
        BuildPath(start, legDirection, legLength, side, sideButton ? sideButtonRunLength : runLength);
        Vector3 end = pathPoints[pathPoints.Count - 1];

        float lineT = Mathf.Clamp01(hint.time / Mathf.Max(0.01f, lineGrowTime));
        float lineFraction = 1f - Mathf.Pow(1f - lineT, 3f);
        float headerT = Mathf.Clamp01((hint.time - lineGrowTime) / Mathf.Max(0.01f, headerFadeTime));
        float headerEase = Mathf.SmoothStep(0f, 1f, headerT);

        Vector3 tip = TrimPath(lineFraction);
        BuildRibbon(hint.lineMesh, camT.position);

        hint.startDot.position = start;
        hint.endDot.position = tip;
        hint.endDot.gameObject.SetActive(lineT >= 1f);

        float w = hint.header.sizeDelta.x * headerScale;
        float h = hint.header.sizeDelta.y * headerScale;
        Vector3 headerCenter = end + side * (w * 0.5f) + camT.up * ((0.5f - attachFromTop) * h);
        float scale = Mathf.Lerp(headerStartScale, 1f, headerEase);
        Vector3 attach = end;
        hint.header.position = attach + (headerCenter - attach) * scale;
        hint.header.localScale = Vector3.one * (headerScale * scale);
        Vector3 look = hint.header.position - camT.position;
        if (look.sqrMagnitude > 0.0001f)
            hint.header.rotation = Quaternion.LookRotation(look, camT.up);
        hint.headerGroup.alpha = headerEase;

        float appear = Mathf.Clamp01(hint.time / TotalTime);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
        Color c = Color.Lerp(hint.originalColor, highlightColor, Mathf.Lerp(0.55f, 1f, pulse) * appear);
        hint.target.GetPropertyBlock(hint.block);
        hint.block.SetColor(BaseColorId, c);
        hint.block.SetColor(ColorId, c);
        hint.target.SetPropertyBlock(hint.block);
    }

    private void RestoreColor(Hint hint)
    {
        if (hint.target == null) return;
        hint.target.GetPropertyBlock(hint.block);
        hint.block.SetColor(BaseColorId, hint.originalColor);
        hint.block.SetColor(ColorId, hint.originalColor);
        hint.target.SetPropertyBlock(hint.block);
    }

    private void TrySubscribe()
    {
        if (input != null || GameManager.Instance == null || GameManager.Instance.VRInput == null) return;
        input = GameManager.Instance.VRInput;

        if (hand == Hand.Left)
        {
            input.LeftPrimaryPressed += OnPrimary;
            input.LeftSecondaryPressed += OnSecondary;
            input.LeftTriggerPressed += OnTrigger;
            input.LeftGripPressed += OnGrip;
            input.LeftJoystickClickPressed += OnThumbstick;
            input.MenuPressed += OnMenu;
        }
        else
        {
            input.RightPrimaryPressed += OnPrimary;
            input.RightSecondaryPressed += OnSecondary;
            input.RightTriggerPressed += OnTrigger;
            input.RightGripPressed += OnGrip;
            input.RightJoystickClickPressed += OnThumbstick;
        }
    }

    private void Unsubscribe()
    {
        if (input == null) return;

        if (hand == Hand.Left)
        {
            input.LeftPrimaryPressed -= OnPrimary;
            input.LeftSecondaryPressed -= OnSecondary;
            input.LeftTriggerPressed -= OnTrigger;
            input.LeftGripPressed -= OnGrip;
            input.LeftJoystickClickPressed -= OnThumbstick;
            input.MenuPressed -= OnMenu;
        }
        else
        {
            input.RightPrimaryPressed -= OnPrimary;
            input.RightSecondaryPressed -= OnSecondary;
            input.RightTriggerPressed -= OnTrigger;
            input.RightGripPressed -= OnGrip;
            input.RightJoystickClickPressed -= OnThumbstick;
        }
        input = null;
    }

    private void PollThumbstick()
    {
        if (input == null) return;
        Vector2 stick = hand == Hand.Left ? input.LeftJoystick : input.RightJoystick;
        bool pushed = stick.magnitude > thumbstickPushThreshold;
        if (pushed && !thumbstickWasPushed) OnThumbstick();
        thumbstickWasPushed = pushed;
    }

    private void OnPrimary()
    {
        Pressed(ControllerButton.X);
        Pressed(ControllerButton.A);
    }

    private void OnSecondary()
    {
        Pressed(ControllerButton.Y);
        Pressed(ControllerButton.B);
    }

    private void OnTrigger() => Pressed(ControllerButton.Trigger);
    private void OnGrip() => Pressed(ControllerButton.Grip);
    private void OnThumbstick() => Pressed(ControllerButton.Thumbstick);
    private void OnMenu() => Pressed(ControllerButton.Menu);

    private void Pressed(ControllerButton button)
    {
        if (!hints.TryGetValue(button, out Hint hint) || !hint.showing) return;

        Action callback = hint.onPressed;
        if (hint.hideOnPress) Hide(button);
        callback?.Invoke();
    }
}
