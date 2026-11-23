using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ClubInfoPanel : MonoBehaviour
{
    [Header("Theme")]
    [Tooltip("Top header colour. Match it to the booth. Title, step dots and shadow adapt automatically.")]
    [SerializeField] private Color headerColor = new Color(0.788f, 0.227f, 0.161f);
    [SerializeField] private Color actionFooterColor = new Color(0.949f, 0.702f, 0.239f);
    [SerializeField] private Color infoFooterColor = new Color(0.961f, 0.91f, 0.796f);

    [Header("Content")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text bodyText;
    [SerializeField] private TMP_Text btnTxt;
    [SerializeField] private Image image;

    [Header("Panel Parts")]
    [SerializeField] private Image header;
    [SerializeField] private Image shadow;
    [SerializeField] private Image footer;
    [SerializeField] private TMP_Text kickerText;
    [SerializeField] private Image dotTemplate;
    [SerializeField] private GameObject buttonIcon;
    [SerializeField] private GameObject arrow;

    private static readonly Color DarkText = new Color(0.169f, 0.129f, 0.106f);

    private readonly List<Image> dots = new List<Image>();
    private int currentStep = -1;
    private int stepTotal;

    private void Awake()
    {
        ApplyTheme();
        Hide();
    }

    private void OnValidate() => ApplyTheme();

    public void SetHeaderColor(Color color)
    {
        headerColor = color;
        ApplyTheme();
    }

    public void SetContext(string clubName, int step, int total, bool needsButton)
    {
        currentStep = step;
        stepTotal = total;

        if (kickerText != null)
            kickerText.text = step > 0 && total > 0 ? $"Step {step + 1} of {total}" : clubName;

        RefreshDots();

        if (buttonIcon != null) buttonIcon.SetActive(needsButton);
        if (arrow != null) arrow.SetActive(needsButton);
        if (footer != null) footer.color = needsButton ? actionFooterColor : infoFooterColor;
        if (btnTxt != null)
            btnTxt.alignment = needsButton ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center;

        if (btnTxt != null)
        {
            RectTransform rect = btnTxt.rectTransform;
            if (!buttonLayoutStored)
            {
                storedPosition = rect.anchoredPosition;
                storedSize = rect.sizeDelta;
                buttonLayoutStored = true;
            }

            RectTransform footerRect = footer != null ? footer.rectTransform : null;
            if (needsButton || footerRect == null)
            {
                rect.anchoredPosition = storedPosition;
                rect.sizeDelta = storedSize;
            }
            else
            {
                rect.anchoredPosition = new Vector2(footerRect.localPosition.x, storedPosition.y);
                rect.sizeDelta = new Vector2(footerRect.rect.width / rect.localScale.x, storedSize.y);
            }
        }
    }

    private bool buttonLayoutStored;
    private Vector2 storedPosition;
    private Vector2 storedSize;

    public void Show(string title, string body, Sprite picture, string BtnTxt)
    {
        gameObject.SetActive(true);
        titleText.text = title;
        bodyText.text = body;
        image.sprite = picture;
        image.enabled = picture != null;
        btnTxt.text = BtnTxt;
    }

    public void Hide() => gameObject.SetActive(false);

    private void ApplyTheme()
    {
        if (header != null) header.color = headerColor;

        if (shadow != null)
        {
            Color.RGBToHSV(headerColor, out float h, out float s, out float v);
            shadow.color = Color.HSVToRGB(h, Mathf.Clamp01(s * 1.05f), v * 0.62f);
        }

        Color text = HeaderTextColor();
        if (titleText != null) titleText.color = text;
        if (kickerText != null) kickerText.color = text;
        RefreshDots();
    }

    private Color HeaderTextColor()
    {
        float luminance = Luminance(headerColor);
        float whiteContrast = 1.05f / (luminance + 0.05f);
        float darkContrast = (luminance + 0.05f) / (Luminance(DarkText) + 0.05f);
        return whiteContrast >= darkContrast ? Color.white : DarkText;
    }

    private static float Luminance(Color color)
    {
        Color linear = color.linear;
        return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
    }

    private void RefreshDots()
    {
        if (dotTemplate == null) return;

        bool showDots = stepTotal > 1 && currentStep >= 0;

        if (Application.isPlaying)
        {
            dotTemplate.gameObject.SetActive(false);

            while (showDots && dots.Count < stepTotal)
            {
                Image dot = Instantiate(dotTemplate, dotTemplate.transform.parent);
                dot.name = "Dot";
                dots.Add(dot);
            }
        }

        Color text = HeaderTextColor();
        for (int i = 0; i < dots.Count; i++)
        {
            bool visible = showDots && i < stepTotal;
            dots[i].gameObject.SetActive(visible);
            if (!visible) continue;

            Color color = text;
            color.a = i <= currentStep ? 1f : 0.35f;
            dots[i].color = color;
        }
    }
}
