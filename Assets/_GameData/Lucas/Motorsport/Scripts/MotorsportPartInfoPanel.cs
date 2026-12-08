using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// An independent, head-following WORLD-SPACE panel for individual car parts.
/// It is not ClubInfoPanel, which is reserved for the Club introduction.
/// UI is built once at runtime, so no TMP canvas hierarchy is required by hand.
/// </summary>
public sealed class MotorsportPartInfoPanel : MonoBehaviour
{
    [Header("Panel CENTER in headset viewport (0 = left/bottom, 1 = right/top)")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private Vector2 viewportPosition = new Vector2(0.57f, 0.61f);
    [SerializeField, Range(0.8f, 3.0f)] private float distanceFromHead = 1.50f;
    [SerializeField, Range(1f, 25f)] private float followSpeed = 12f;

    private GameObject canvasObject;
    private TMP_Text titleText;
    private TMP_Text bodyText;
    private Image image;
    private bool isVisible;
    private Texture2D roundedTexture;
    private Sprite roundedSprite;
    public bool IsVisible => isVisible;

    private void Awake()
    {
        // Migrate the centre placement serialized by the previous movable-panel patch.
        if (viewportPosition == new Vector2(0.5f, 0.53f))
            viewportPosition = new Vector2(0.57f, 0.61f);
        // Avoid inherited scale/rotation from MotorsportBooth. Placement is
        // expressed in camera viewport coordinates and is independent of booth.
        transform.SetParent(null, true);
        transform.localScale = Vector3.one;
        if (playerCamera == null) playerCamera = Camera.main;
        BuildUI();
        Hide();
    }

    public void Show(string title, string intro, Sprite picture)
    {
        if (canvasObject == null) BuildUI();
        titleText.text = title;
        bodyText.text = string.IsNullOrWhiteSpace(intro) ? "Introduction coming soon." : intro;
        bool hasPicture = picture != null;
        image.gameObject.SetActive(hasPicture);
        if (hasPicture) image.sprite = picture;
        // Use more horizontal space if there is no photo.
        RectTransform body = (RectTransform)bodyText.transform;
        body.sizeDelta = hasPicture ? new Vector2(344f, 288f) : new Vector2(554f, 288f);
        isVisible = true;
        SnapToHead();
        canvasObject.SetActive(true);
    }

    public void Hide()
    {
        isVisible = false;
        if (canvasObject != null) canvasObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (!isVisible) return;
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return;
        Vector3 targetPosition = GetViewportPosition();
        Quaternion targetRotation = playerCamera.transform.rotation;
        float t = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, targetPosition, t);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, t);
    }

    private void SnapToHead()
    {
        if (playerCamera == null) playerCamera = Camera.main;
        if (playerCamera == null) return;
        transform.SetPositionAndRotation(
            GetViewportPosition(), playerCamera.transform.rotation);
    }

    private Vector3 GetViewportPosition()
    {
        // Viewport coordinates are a clearer left/right placement than a fixed
        // world-axis offset, especially after rotating the headset.
        return playerCamera.ViewportToWorldPoint(new Vector3(
            Mathf.Clamp01(viewportPosition.x),
            Mathf.Clamp01(viewportPosition.y),
            distanceFromHead));
    }

    private void BuildUI()
    {
        if (canvasObject != null) return;
        canvasObject = new GameObject("Motorsport Part Info Canvas", typeof(RectTransform), typeof(Canvas));
        canvasObject.transform.SetParent(transform, false);
        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(610f, 435f);
        canvasRect.localScale = Vector3.one * 0.00120f; // ~0.73 m x 0.52 m, still within a comfortable central-right region

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;
        canvas.worldCamera = playerCamera;

        Image background = MakeImage("Background", canvasRect,
            Color.white);
        background.sprite = MakeRoundedSprite();
        SetRect((RectTransform)background.transform, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(610f, 435f));

        titleText = MakeText("Part Title", canvasRect, 44f, FontStyles.Bold, Color.white);
        SetRect((RectTransform)titleText.transform, new Vector2(0f, 1f),
            new Vector2(25f, -56f), new Vector2(560f, 74f));
        titleText.alignment = TextAlignmentOptions.Left;

        GameObject separator = new GameObject("Accent line", typeof(RectTransform), typeof(Image));
        separator.transform.SetParent(canvasRect, false);
        separator.GetComponent<Image>().color = new Color(0.21f, 0.64f, 1f, 1f);
        SetRect((RectTransform)separator.transform, new Vector2(0f, 1f),
            new Vector2(25f, -105f), new Vector2(558f, 4f));

        bodyText = MakeText("Description", canvasRect, 32f, FontStyles.Normal,
            new Color(0.92f, 0.95f, 1f));
        SetRect((RectTransform)bodyText.transform, new Vector2(0f, 1f),
            new Vector2(25f, -133f), new Vector2(554f, 288f));
        bodyText.alignment = TextAlignmentOptions.TopLeft;
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.enableAutoSizing = true;
        bodyText.fontSizeMin = 25f;
        bodyText.fontSizeMax = 32f;
        bodyText.overflowMode = TextOverflowModes.Ellipsis;

        image = MakeImage("Optional Part Photo", canvasRect, Color.white);
        SetRect((RectTransform)image.transform, new Vector2(1f, 0.5f),
            new Vector2(-24f, -10f), new Vector2(165f, 180f));
        image.preserveAspect = true;

        TMP_Text closeHint = MakeText("Close Hint", canvasRect, 26f, FontStyles.Normal,
            new Color(0.68f, 0.82f, 1f));
        closeHint.text = "Press Grip to close";
        closeHint.alignment = TextAlignmentOptions.Right;
        SetRect((RectTransform)closeHint.transform, new Vector2(1f, 0f),
            new Vector2(-27f, 27f), new Vector2(285f, 40f));
    }

    private Sprite MakeRoundedSprite()
    {
        const int w = 610, h = 435;
        const float radius = 24f, border = 4f;
        roundedTexture = new Texture2D(w, h, TextureFormat.RGBA32, false);
        roundedTexture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[w * h];
        Color fill = new Color(0.04f, 0.09f, 0.18f, 0.96f);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Abs(x + 0.5f - w * 0.5f) - (w * 0.5f - radius);
                float dy = Mathf.Abs(y + 0.5f - h * 0.5f) - (h * 0.5f - radius);
                float d = new Vector2(Mathf.Max(dx, 0), Mathf.Max(dy, 0)).magnitude + Mathf.Min(Mathf.Max(dx, dy), 0) - radius;
                Color c = Color.Lerp(fill, Color.white, Mathf.Clamp01(d + border));
                c.a *= Mathf.Clamp01(0.5f - d);
                pixels[y * w + x] = c;
            }
        roundedTexture.SetPixels32(pixels);
        roundedTexture.Apply(false, false);
        roundedSprite = Sprite.Create(roundedTexture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return roundedSprite;
    }

    private void OnDestroy()
    {
        if (roundedSprite != null) Destroy(roundedSprite);
        if (roundedTexture != null) Destroy(roundedTexture);
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image result = go.GetComponent<Image>();
        result.color = color;
        result.raycastTarget = false;
        return result;
    }

    private static TMP_Text MakeText(string name, Transform parent, float size,
                                     FontStyles style, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }

    private static void SetRect(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
