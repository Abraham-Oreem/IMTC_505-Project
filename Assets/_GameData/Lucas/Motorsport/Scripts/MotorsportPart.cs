using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One of six independently selectable MK4 parts. All visual changes use temporary
/// material instances, leaving teammates' source materials and textures unchanged.
/// </summary>
public sealed class MotorsportPart : MonoBehaviour
{
    public enum Appearance { Normal, Highlighted, Dimmed }

    [Header("Information shown when this part is selected")]
    [SerializeField] private string partId;
    [SerializeField] private string displayName;
    [SerializeField, TextArea(3, 8)] private string introduction;
    [SerializeField] private Sprite picture;

    public string PartId => string.IsNullOrEmpty(partId) ? gameObject.name : partId;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? gameObject.name : displayName;
    public string Introduction => introduction;
    public Sprite Picture => picture;

    private sealed class RenderData
    {
        public Renderer renderer;
        public Material[] original;
        public Material[] bright;
        public Material[] faded;
    }

    private RenderData[] renderData;
    private Material fadeTemplate;
    private Material highlightTemplate;
    private Appearance current = Appearance.Normal;

    private void Awake()
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        renderData = new RenderData[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            renderData[i] = new RenderData
            {
                renderer = renderers[i],
                original = renderers[i].sharedMaterials
            };
        }
    }

    public void SetFadeTemplate(Material template)
    {
        if (fadeTemplate == template) return;
        ResetVariants();
        fadeTemplate = template;
    }

    public void SetHighlightTemplate(Material template)
    {
        if (highlightTemplate == template) return;
        ResetVariants();
        highlightTemplate = template;
    }

    private void ResetVariants()
    {
        ResetToOriginal();
        if (renderData == null) return;
        foreach (RenderData entry in renderData)
        {
            DestroyVariants(entry.bright);
            DestroyVariants(entry.faded);
            entry.bright = null;
            entry.faded = null;
        }
    }

    public void SetAppearance(Appearance requested, float otherPartsAlpha,
                              Color highlightColor, float highlightStrength)
    {
        if (renderData == null || current == requested) return;
        current = requested;
        float alpha = Mathf.Clamp(otherPartsAlpha, 0.05f, 0.95f);
        float strength = Mathf.Max(0f, highlightStrength);
        foreach (RenderData entry in renderData)
        {
            if (entry.renderer == null) continue;
            if (requested == Appearance.Normal)
            {
                entry.renderer.sharedMaterials = entry.original;
            }
            else if (requested == Appearance.Highlighted)
            {
                if (entry.bright == null)
                    entry.bright = MakeVariants(entry.original, true, alpha, highlightColor, strength);
                entry.renderer.sharedMaterials = entry.bright;
            }
            else
            {
                if (entry.faded == null)
                    entry.faded = MakeVariants(entry.original, false, alpha, highlightColor, strength);
                entry.renderer.sharedMaterials = entry.faded;
            }
        }
    }

    private Material[] MakeVariants(Material[] originals, bool bright,
                                    float alpha, Color highlightColor, float strength)
    {
        Material[] variants = new Material[originals.Length];
        for (int i = 0; i < originals.Length; i++)
        {
            Material source = originals[i];
            if (source == null) continue;
            if (bright)
            {
                // Avoid relying on optional emission support in imported OBJ materials.
                // Instead use an independent URP shader that boosts brightness and adds a rim.
                if (highlightTemplate != null)
                {
                    Material copy = new Material(highlightTemplate);
                    copy.name = source.name + " (Motorsport highlighted runtime)";
                    CopyTextureAndTint(source, copy, 1f);
                    copy.SetColor("_GlowColor", highlightColor);
                    copy.SetFloat("_GlowStrength", Mathf.Max(0f, strength));
                    variants[i] = copy;
                }
                else
                {
                    // Diagnostic fallback only. Setup Wizard should provide the shader asset.
                    Material copy = new Material(source);
                    copy.name = source.name + " (Motorsport highlight fallback)";
                    string colorKey = ColorKey(copy);
                    if (colorKey != null)
                    {
                        Color baseColor = copy.GetColor(colorKey);
                        copy.SetColor(colorKey, Color.Lerp(baseColor, Color.white, 0.35f));
                    }
                    if (copy.HasProperty("_EmissionColor"))
                    {
                        copy.EnableKeyword("_EMISSION");
                        copy.SetColor("_EmissionColor", highlightColor * Mathf.Max(strength, 0.6f));
                    }
                    variants[i] = copy;
                    Debug.LogWarning("Motorsport: highlight material missing. Re-run Tools > Motorsport > Configure selected RaceCarRoot.");
                }
            }
            else
            {
                Material template = fadeTemplate;
                if (template == null)
                {
                    // Editor-only fallback. In Android builds the assigned template
                    // keeps the dedicated shader from being stripped at build time.
                    Shader shader = Shader.Find("Motorsport/Part Fade URP");
                    if (shader != null) template = new Material(shader);
                }
                if (template != null)
                {
                    Material copy = new Material(template);
                    copy.name = source.name + " (Motorsport dim runtime)";
                    CopyTextureAndTint(source, copy, alpha);
                    variants[i] = copy;
                    // Only destroy a locally constructed fallback, not an asset.
                    if (fadeTemplate == null) Destroy(template);
                }
                else
                {
                    // Safest fallback for projects missing the custom shader.
                    Material copy = new Material(source);
                    copy.name = source.name + " (Motorsport dim fallback)";
                    EnableSourceAlphaBlend(copy);
                    string key = ColorKey(copy);
                    if (key != null)
                    {
                        Color c = copy.GetColor(key);
                        c.a *= alpha;
                        copy.SetColor(key, c);
                    }
                    variants[i] = copy;
                    Debug.LogWarning("Motorsport: Fade material not assigned. Re-run Tools > Motorsport > Configure selected RaceCarRoot.");
                }
            }
        }
        return variants;
    }

    private static void CopyTextureAndTint(Material source, Material destination, float alpha)
    {
        string key = ColorKey(source);
        Color baseColor = key == null ? Color.white : source.GetColor(key);
        baseColor.a *= alpha;
        destination.SetColor("_BaseColor", baseColor);

        string textureKey = source.HasProperty("_BaseMap") ? "_BaseMap" :
            source.HasProperty("_MainTex") ? "_MainTex" : null;
        if (textureKey != null)
        {
            Texture sourceTexture = source.GetTexture(textureKey);
            if (sourceTexture != null) destination.SetTexture("_BaseMap", sourceTexture);
            destination.SetTextureScale("_BaseMap", source.GetTextureScale(textureKey));
            destination.SetTextureOffset("_BaseMap", source.GetTextureOffset(textureKey));
        }
    }

    private static string ColorKey(Material m)
    {
        if (m.HasProperty("_BaseColor")) return "_BaseColor";
        if (m.HasProperty("_Color")) return "_Color";
        return null;
    }

    private static void EnableSourceAlphaBlend(Material material)
    {
        if (material.HasProperty("_Surface"))
        {
            material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHATEST_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        }
        if (material.HasProperty("_Mode"))
        {
            material.SetFloat("_Mode", 3f);
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHATEST_ON");
        }
        material.SetOverrideTag("RenderType", "Transparent");
        if (material.HasProperty("_SrcBlend")) material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend")) material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_ZWrite")) material.SetInt("_ZWrite", 0);
        material.renderQueue = (int)RenderQueue.Transparent;
    }

    private void OnDisable() => ResetToOriginal();

    private void ResetToOriginal()
    {
        current = Appearance.Normal;
        if (renderData == null) return;
        foreach (RenderData entry in renderData)
            if (entry.renderer != null) entry.renderer.sharedMaterials = entry.original;
    }

    private void OnDestroy()
    {
        ResetToOriginal();
        if (renderData == null) return;
        foreach (RenderData entry in renderData)
        {
            DestroyVariants(entry.bright);
            DestroyVariants(entry.faded);
        }
    }

    private static void DestroyVariants(Material[] variants)
    {
        if (variants == null) return;
        foreach (Material material in variants)
            if (material != null) Destroy(material);
    }
}
