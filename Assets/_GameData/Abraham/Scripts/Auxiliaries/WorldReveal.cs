using UnityEngine;

public class WorldReveal : MonoBehaviour
{
    [Header("Who is the centre of the bubble?")]
    public Transform player;              

    [Header("Bubble size")]
    public float startRadius = 1.5f;      
    public float maxRadius = 1000f;       

    [Header("Timing")]
    public float duration = 8f;           
    public AnimationCurve speedCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);

    [Header("Debug")]
    [Tooltip("Skip the reveal: the whole world is visible straight away")]
    public bool skipReveal = false;

    [Header("Objects without the reveal shader")]
    public bool hideNonShaderObjects = true;
    public Transform[] ignoreRoots;

    float timer = 0f;

    readonly System.Collections.Generic.List<Canvas> canvases = new System.Collections.Generic.List<Canvas>();
    readonly System.Collections.Generic.List<Renderer> renderers = new System.Collections.Generic.List<Renderer>();
    readonly System.Collections.Generic.HashSet<Object> hiddenByReveal = new System.Collections.Generic.HashSet<Object>();
    bool revealFinished;

    void Start()
    {
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayMusic(SoundID.CourtyardAmbience);
            AudioManager.Instance.PlayOneShot(SoundID.WorldReveal);
        }

        if (!hideNonShaderObjects || skipReveal) return;

        foreach (Canvas canvas in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
        {
            if (!canvas.isRootCanvas || canvas.renderMode != RenderMode.WorldSpace || IsIgnored(canvas.transform)) continue;
            canvases.Add(canvas);
        }

        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
        {
            if (IsIgnored(r.transform)) continue;
            if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
            if (r.GetComponentInParent<Canvas>(true) != null) continue;
            if (UsesRevealShader(r) || IsInvisible(r)) continue;
            renderers.Add(r);
        }
    }

    bool IsIgnored(Transform t)
    {
        if (player != null && t.IsChildOf(player.root)) return true;
        if (ignoreRoots != null)
            foreach (Transform root in ignoreRoots)
                if (root != null && t.IsChildOf(root)) return true;
        return false;
    }

    static bool UsesRevealShader(Renderer r)
    {
        foreach (Material m in r.sharedMaterials)
            if (m != null && m.shader != null && m.shader.name.Contains("RevealShader")) return true;
        return false;
    }

    static bool IsInvisible(Renderer r)
    {
        foreach (Material m in r.sharedMaterials)
            if (m != null && m.name.Contains("Invisible")) return true;
        return false;
    }

    void UpdateNonShaderObjects(float radius, Vector3 center, bool showAll)
    {
        if (revealFinished) return;

        float sqr = radius * radius;

        foreach (Canvas canvas in canvases)
        {
            if (canvas == null) continue;
            bool inside = showAll || (canvas.transform.position - center).sqrMagnitude <= sqr;
            Apply(canvas, inside, canvas.enabled, v => canvas.enabled = v);
        }

        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            bool inside = showAll || (r.bounds.center - center).sqrMagnitude <= sqr;
            Apply(r, inside, r.enabled, v => r.enabled = v);
        }

        if (showAll)
        {
            revealFinished = true;
            hiddenByReveal.Clear();
        }
    }

    void Apply(Object target, bool inside, bool enabled, System.Action<bool> set)
    {
        if (!inside && enabled)
        {
            set(false);
            hiddenByReveal.Add(target);
        }
        else if (inside && hiddenByReveal.Remove(target))
        {
            set(true);
        }
    }

    void Update()
    {
        if (skipReveal)
        {
            if (player != null) UpdateNonShaderObjects(maxRadius, player.position, true);
            // Bubble fully open so nothing is hidden.
            Shader.SetGlobalFloat("_RevealRadius", maxRadius);
            if (player != null) Shader.SetGlobalVector("_RevealCenter", player.position);
            return;
        }

        timer += Time.deltaTime;

        float t = Mathf.Clamp01(timer / duration);

        float curved = speedCurve.Evaluate(t);

        float radius = Mathf.Lerp(startRadius, maxRadius, curved);

        Shader.SetGlobalFloat("_RevealRadius", radius);
        Shader.SetGlobalVector("_RevealCenter", player.position);

        if (hideNonShaderObjects)
            UpdateNonShaderObjects(radius, player.position, t >= 1f);
    }
}