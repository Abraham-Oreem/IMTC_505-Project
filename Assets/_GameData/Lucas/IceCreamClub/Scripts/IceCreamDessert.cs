using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A recipe and its meshes live under a single container, so everything follows the held cup/cone.</summary>
[DisallowMultipleComponent]
public class IceCreamDessert : MonoBehaviour
{
    [Range(1, 3)] public int maxScoops = 3;
    public int scoops { get; private set; }
    public bool hasSprinkles { get; private set; }
    public bool hasFruit { get; private set; }
    public bool hasDecoration { get; private set; }
    private Transform visuals;
    private Vector3 rimLocal;
    private readonly List<Color> scoopColors = new List<Color>();
    // Everything done to this dessert, in order, so the display stand can rebuild it.
    private readonly List<DessertStep> steps = new List<DessertStep>();
    public IReadOnlyList<DessertStep> Steps => steps;

    [Header("Scoop sizes in meters, largest first")]
    [Range(0.09f, 0.20f)] public float firstScoopDiameter = 0.142f;
    [Range(0.08f, 0.19f)] public float secondScoopDiameter = 0.127f;
    [Range(0.07f, 0.18f)] public float thirdScoopDiameter = 0.112f;

    public float DiameterForIndex(int i)
    {
        return i <= 0 ? firstScoopDiameter : (i == 1 ? secondScoopDiameter : thirdScoopDiameter);
    }
    public float NextScoopDiameter => DiameterForIndex(scoops);

    [Header("Scoop stacking")]
    [Tooltip("Smaller values increase overlap between successive scoops. v3 used 0.415.")]
    [Range(0.28f, 0.42f)] public float centerSpacingFactor = 0.32f;

    // Cloned containers are restocked EMPTY even if the original had a full dessert.
    public void ResetForRestock(Transform rim)
    {
        scoops = 0;
        hasSprinkles = false;
        hasFruit = false;
        hasDecoration = false;
        scoopColors.Clear();
        steps.Clear();
        if (visuals != null)
        {
            visuals.gameObject.SetActive(false);
            visuals.name = "IceCream_RecipeVisuals_Disposed";
            Destroy(visuals.gameObject);
            visuals = null;
        }
        // New clones may have a recipe root but no runtime reference to it. A clone of a cup
        // restocked this same frame also copies its still-pending "_Disposed" root.
        foreach (Transform old in transform)
        {
            if (!old.name.StartsWith("IceCream_RecipeVisuals")) continue;
            old.gameObject.SetActive(false);
            old.name = "IceCream_RecipeVisuals_Disposed";
            Destroy(old.gameObject);
        }
        Initialize(rim);
    }

    public void Initialize(Transform rim)
    {
        if (rim == null) return;
        rimLocal = transform.InverseTransformPoint(rim.position);
        if (visuals == null)
        {
            Transform existing = transform.Find("IceCream_RecipeVisuals");
            if (existing != null) visuals = existing;
            else
            {
                GameObject root = new GameObject("IceCream_RecipeVisuals");
                root.transform.SetParent(transform, false);
                visuals = root.transform;
            }
        }
    }

    public Vector3 TopWorld => transform.TransformPoint(TopLocal());
    public bool CanAcceptScoop => scoops < maxScoops;
    public bool HasScoop => scoops > 0;

    private Vector3 BallCenterLocal(int index)
    {
        // The first ball sits partly inside the cup/cone. Later balls overlap
        // appreciably rather than being stacked like a tall snowman.
        float y = DiameterForIndex(0) * 0.34f;
        for (int i = 1; i <= index; i++)
            y += (DiameterForIndex(i - 1) + DiameterForIndex(i)) * centerSpacingFactor;
        float x = index == 1 ? 0.012f : (index == 2 ? -0.010f : 0);
        return rimLocal + new Vector3(x, y, index == 1 ? 0.008f : 0);
    }

    private Vector3 TopLocal()
    {
        if (scoops == 0) return rimLocal;
        return BallCenterLocal(scoops - 1) + Vector3.up * (DiameterForIndex(scoops - 1) * 0.5f);
    }

    public void AddScoop(Color color, string flavorKey = null)
    {
        if (!CanAcceptScoop) return;
        if (visuals == null) Initialize(GetComponent<IceCreamInteractionItem>().interactionPoint);
        float diameter = DiameterForIndex(scoops);
        GameObject ball = IceCreamVisualFactory.Sphere("Scoop_" + (scoops + 1), visuals,
            BallCenterLocal(scoops), diameter, color);
        ball.transform.localRotation = Quaternion.identity;
        scoopColors.Add(color);
        steps.Add(new DessertStep { type = DessertStepType.Scoop, key = flavorKey, color = color });
        scoops++;
    }

    public bool TrySprinkle(string key, int? savedSeed = null)
    {
        if (!HasScoop || hasSprinkles) return false;
        if (visuals == null) return false;
        int seed = savedSeed ?? GetEntityId().GetHashCode();
        IceCreamVisualFactory.AddSprinkles(visuals, BallCenterLocal(scoops - 1), key, seed, DiameterForIndex(scoops - 1) * 0.5f);
        hasSprinkles = true;
        steps.Add(new DessertStep { type = DessertStepType.Sprinkles, key = key, seed = seed });
        return true;
    }

    public bool TryAttach(IceCreamInteractionItem item)
    {
        if (!HasScoop) return false;
        bool fruit = item.role == IceCreamInteractionItem.Role.Fruit;
        bool decoration = item.role == IceCreamInteractionItem.Role.Decoration;
        if (!fruit && !decoration) return false;
        if ((fruit && hasFruit) || (decoration && hasDecoration)) return false;

        // A new supply appears at the station when an addon is successfully placed.
        var restock = item.GetComponent<IceCreamRestockable>();
        if (restock != null) restock.RestockImmediately();
        // End custom Grip hold before re-parenting; prevents the adapter from moving it again.
        item.MarkConsumed();
        // Keep XR Grab disabled as well, in case this booth is later used with an XRI-based rig.
        if (item.grab != null) item.grab.enabled = false;
        Rigidbody rb = item.GetComponent<Rigidbody>();
        if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }
        foreach (Collider col in item.GetComponentsInChildren<Collider>()) col.enabled = false;

        Transform obj = item.transform;
        if (visuals == null) Initialize(GetComponent<IceCreamInteractionItem>().interactionPoint);
        obj.SetParent(visuals, true);
        // v3 positioned each prop's *pivot* at the top of the ball. Since the
        // imported fruit/decor geometry begins ABOVE its pivot, it looked as
        // though the prop was floating. Embed the lower portion in the scoop.
        if (fruit)
        {
            obj.localScale *= 0.38f; // CherryPair / BlueberryCluster, smaller than v3's 0.55
            obj.localPosition = TopLocal() + new Vector3(-0.019f, -0.035f, 0.010f);
            obj.localRotation = Quaternion.Euler(0f, -15f, 8f);
        }
        else
        {
            obj.localScale *= 0.45f;
            obj.localPosition = TopLocal() + new Vector3(0.015f, -0.082f, -0.008f);
            // Intentionally tilt the skewer/umbrella/candy cane; do not leave
            // the decorative props perfectly upright.
            string name = item.itemKey ?? string.Empty;
            if (name.Contains("Umbrella")) obj.localRotation = Quaternion.Euler(14f, 20f, -25f);
            else if (name.Contains("CandyCane")) obj.localRotation = Quaternion.Euler(10f, -12f, 28f);
            else if (name.Contains("Wand")) obj.localRotation = Quaternion.Euler(12f, 8f, -27f);
            else obj.localRotation = Quaternion.Euler(12f, 0f, 24f);
        }
        if (fruit) hasFruit = true;
        else hasDecoration = true;
        steps.Add(new DessertStep { type = DessertStepType.Addon, key = item.itemKey });
        return true;
    }
}

/// <summary>Very small runtime visual factory. No extra prefab, textures or per-dot GameObjects required.</summary>
public static class IceCreamVisualFactory
{
    private static readonly Dictionary<int, Material> materials = new Dictionary<int, Material>();

    public static Material Material(Color color)
    {
        int key = Color32Key(color);
        if (materials.TryGetValue(key, out Material result) && result != null) return result;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        result = new Material(shader);
        result.color = color;
        if (result.HasProperty("_BaseColor")) result.SetColor("_BaseColor", color);
        materials[key] = result;
        return result;
    }

    private static int Color32Key(Color c)
    {
        Color32 b = c;
        return (b.r << 24) | (b.g << 16) | (b.b << 8) | b.a;
    }

    public static GameObject Sphere(string name, Transform parent, Vector3 localPos, float diameter, Color color)
    {
        GameObject result = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        result.name = name;
        UnityEngine.Object.Destroy(result.GetComponent<Collider>());
        result.transform.SetParent(parent, false);
        result.transform.localPosition = localPos;
        result.transform.localScale = Vector3.one * diameter;
        result.GetComponent<Renderer>().sharedMaterial = Material(color);
        return result;
    }

    public static void AddSprinkles(Transform parent, Vector3 ballCenter, string key, int seed, float radius)
    {
        // All dots of one color become one submesh. No 25 separate hierarchy items.
        Color[] palette;
        if (key.Contains("Chocolate")) palette = new[] { Hex("#513026"), Hex("#70442F"), Hex("#A86F45") };
        else if (key.Contains("Peanut")) palette = new[] { Hex("#C18F4E"), Hex("#F0CA81"), Hex("#A87B3C") };
        else palette = new[] { Hex("#FF418E"), Hex("#37B9E9"), Hex("#FFE047") };

        var allVerts = new List<Vector3>();
        var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
        System.Random random = new System.Random(seed ^ key.GetHashCode());
        for (int i = 0; i < 27; i++)
        {
            // Scatter small raised tetrahedrons over the top hemisphere of the latest scoop.
            float angle = (float)(random.NextDouble() * Math.PI * 2);
            float theta = (float)(random.NextDouble() * 1.27f);
            Vector3 normal = new Vector3(Mathf.Sin(theta) * Mathf.Cos(angle),
                Mathf.Cos(theta), Mathf.Sin(theta) * Mathf.Sin(angle));
            Vector3 center = ballCenter + normal * (radius + 0.0015f);
            int start = allVerts.Count;
            float s = 0.0035f + (float)random.NextDouble() * 0.0025f;
            allVerts.Add(center + new Vector3(-s, 0, -s));
            allVerts.Add(center + new Vector3(s, 0, -s));
            allVerts.Add(center + new Vector3(0, s * 1.4f, 0));
            allVerts.Add(center + new Vector3(0, 0, s));
            int[] idx = { 0, 1, 2, 0, 2, 3, 1, 3, 2, 0, 3, 1 };
            var tri = triangles[i % 3];
            for (int k = 0; k < idx.Length; k++) tri.Add(start + idx[k]);
        }

        Mesh mesh = new Mesh { name = "SprinkleDots_CombinedMesh" };
        mesh.SetVertices(allVerts);
        mesh.subMeshCount = 3;
        for (int m = 0; m < 3; m++) mesh.SetTriangles(triangles[m], m);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        GameObject root = new GameObject("Sprinkles_" + key);
        root.transform.SetParent(parent, false);
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        root.AddComponent<MeshRenderer>().sharedMaterials =
            new[] { Material(palette[0]), Material(palette[1]), Material(palette[2]) };
    }

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }
}
