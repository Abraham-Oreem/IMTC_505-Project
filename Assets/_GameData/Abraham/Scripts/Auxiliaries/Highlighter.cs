using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public class Highlighter : IDisposable
{
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private const string EmissionKeyword = "_EMISSION";

    private class MaterialState
    {
        public Material material;

        public bool hasColor;
        public int colorId;
        public Color originalColor;

        public bool hasEmission;
        public Color originalEmission;
        public bool hadEmissionEnabled;
    }

    private readonly List<MaterialState> states = new List<MaterialState>();
    private readonly Color hoverColor;
    private readonly float emissionIntensity;

    public bool IsHighlighted { get; private set; }

    public static readonly Color DefaultHoverColor = new Color(0.1f, 0.5f, 1f); 
    public const float DefaultEmissionIntensity = 2.5f;
    public Highlighter(IEnumerable<Renderer> renderers): this(renderers, DefaultHoverColor, DefaultEmissionIntensity)
    {}

    public Highlighter(IEnumerable<Renderer> renderers, Color hoverColor, float emissionIntensity)
    {
        this.hoverColor = hoverColor;
        this.emissionIntensity = emissionIntensity;

        foreach (Renderer rend in renderers)
        {
            if (rend == null) continue;

            foreach (Material material in rend.materials)
            {
                states.Add(CreateState(material));
            }
        }
    }

    private MaterialState CreateState(Material material)
    {
        MaterialState state = new MaterialState { material = material };

        if (material.HasProperty(BaseColorId))
        {
            state.hasColor = true;
            state.colorId = BaseColorId;
        }
        else if (material.HasProperty(ColorId))
        {
            state.hasColor = true;
            state.colorId = ColorId;
        }

        if (state.hasColor)
            state.originalColor = material.GetColor(state.colorId);

        state.hasEmission = material.HasProperty(EmissionColorId);
        if (state.hasEmission)
            state.originalEmission = material.GetColor(EmissionColorId);

        state.hadEmissionEnabled = material.IsKeywordEnabled(EmissionKeyword);

        return state;
    }

    public void HighlightOn()
    {
        if (IsHighlighted) return;
        IsHighlighted = true;

        foreach (MaterialState state in states)
        {
            if (state.hasColor)
                state.material.SetColor(state.colorId, hoverColor);

            if (state.hasEmission)
            {
                state.material.EnableKeyword(EmissionKeyword);
                state.material.SetColor(EmissionColorId, hoverColor * emissionIntensity);
            }
        }
    }

    public void HighlightOff()
    {
        if (!IsHighlighted) return;
        IsHighlighted = false;

        foreach (MaterialState state in states)
        {
            if (state.hasColor)
                state.material.SetColor(state.colorId, state.originalColor);

            if (state.hasEmission)
                state.material.SetColor(EmissionColorId, state.originalEmission);

            if (!state.hadEmissionEnabled)
                state.material.DisableKeyword(EmissionKeyword);
        }
    }

    public void Dispose()
    {
        foreach (MaterialState state in states)
        {
            if (state.material != null)
                Object.Destroy(state.material);
        }
        states.Clear();
    }
}