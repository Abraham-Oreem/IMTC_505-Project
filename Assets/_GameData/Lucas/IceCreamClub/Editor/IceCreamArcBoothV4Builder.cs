using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ice Cream Club 270-degree arcade booth v4. Builds hierarchy and materials without
/// modifying the existing ClubData, GameManager, Enums or teammates' scenes.
/// Place this file in a folder named Editor.
/// </summary>
public static class IceCreamArcBoothV4Builder
{
    // Change this if your UnityOBJ folder is somewhere else.
    private const string ModelFolder = "Assets/_GameData/Lucas/IceCreamClub/Models";
    private const string ObjRoot = ModelFolder + "/UnityOBJ";
    private const string PrefabPath = ModelFolder + "/IceCreamClub_ArcBooth_v4.prefab";
    private static readonly Dictionary<string, string> Palette = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        { "ivory", "#FFFCF5" },
        { "softwhite", "#F3F6F7" },
        { "midnight", "#27334F" },
        { "teal", "#04CBD5" },
        { "teal_deep", "#018FA4" },
        { "orange", "#FF9D25" },
        { "orangedeep", "#E95E25" },
        { "pink", "#FF4DA2" },
        { "pinkdeep", "#C72A73" },
        { "gold", "#FFD63C" },
        { "yellow", "#FFDE52" },
        { "blue", "#5579D7" },
        { "purple", "#8F59E5" },
        { "steel", "#A9BCC9" },
        { "chrome", "#E6EFF4" },
        { "darksteel", "#6C899D" },
        { "vanilla", "#FFF0B5" },
        { "chocolate", "#704033" },
        { "strawberry", "#FF73BA" },
        { "matcha", "#79D77C" },
        { "blueberry", "#726BE5" },
        { "mango", "#FFB931" },
        { "cone", "#D99A54" },
        { "waffle", "#BA7535" },
        { "cup", "#FEFAF0" },
        { "red", "#F33248" },
        { "green", "#37B85D" },
        { "leaf", "#27AE69" },
        { "brown", "#926340" },
        { "peanut", "#DDAA64" },
        { "sprinkle", "#FF4BB1" },
        { "sprinkle_blue", "#24A7ED" },
        { "sprinkle_green", "#4FC878" },
        { "dark", "#25334E" },
        { "slate", "#4D6073" },
        { "berryblue", "#2B4FB7" },
        { "berrydark", "#1B3291" },
        { "lightpink", "#FFC2E0" },
        { "clear", "#C0EDFC" },
        { "mint", "#3CF0D5" },
        { "cabinet", "#126B84" },
        { "ice_dark", "#21495D" },
    };

    private static readonly Dictionary<string, Material> LoadedMaterials = new Dictionary<string, Material>();

    [MenuItem("Tools/Ice Cream Club/Build Arc Booth v4 (Recessed Freezer)")]
    public static void Build()
    {
        if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(ObjRoot + "/Fixed/01_ServingCounter.obj") == null)
        {
            Debug.LogError("Missing models at " + ObjRoot + ". Copy UnityOBJ first.");
            return;
        }
        GameObject root = new GameObject("IceCreamClub_ArcBooth_v4");
        try
        {
            AddItem(Group(root.transform, "01_Serving", "Fixed"), "01_ServingCounter", "01_ServingCounter", new Vector3(0.000000f, 0.000000f, 0.000000f), null, false);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "Fixed"), "02_FreezerCounter", "02_FreezerCounter", new Vector3(0.000000f, 0.000000f, 0.000000f), null, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Fixed"), "03_DecorCounter", "03_DecorCounter", new Vector3(0.000000f, 0.000000f, 0.000000f), null, false);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "Fixed"), "FreezerCavityLiner", "FreezerCavityLiner", new Vector3(0.000000f, 0.000000f, 0.000000f), null, false);
            AddItem(Group(root.transform, "01_Serving", "Pads"), "PadDisplay", "Pad_DisplayExample_01", new Vector3(-1.262322f, 0.970000f, 0.385931f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "01_Serving", "Pads"), "PadDisplay", "Pad_DisplayExample_02", new Vector3(-1.275022f, 0.970000f, -0.341641f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "01_Serving", "Pads"), "PadSmall", "Pad_Container_01", new Vector3(-1.622291f, 0.970000f, 0.756487f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "01_Serving", "Pads"), "PadSmall", "Pad_Container_02", new Vector3(-1.772580f, 0.970000f, 0.249120f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "01_Serving", "Pads"), "PadSmall", "Pad_Container_03", new Vector3(-1.772580f, 0.970000f, -0.249120f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "01_Serving", "Pads"), "PadSmall", "Pad_Container_04", new Vector3(-1.635246f, 0.970000f, -0.728059f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "01_Serving", "Pads"), "PadSmall", "Pad_Container_05", new Vector3(-1.429558f, 0.970000f, -1.077249f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "01_Serving", "Pads"), "PadSmall", "Pad_Container_06", new Vector3(-1.789727f, 0.970000f, -0.031240f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Pads"), "PadSmall", "Pad_ChocolateFlakes", new Vector3(1.441682f, 0.970000f, 0.900863f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Pads"), "PadSmall", "Pad_PeanutCrumbs", new Vector3(1.687328f, 0.970000f, 0.207178f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Pads"), "PadSmall", "Pad_RainbowCandy", new Vector3(1.616796f, 0.970000f, -0.525329f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Pads"), "PadFruit", "Pad_Cherry", new Vector3(1.077749f, 0.970000f, 0.726951f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Pads"), "PadFruit", "Pad_Blueberry", new Vector3(1.261384f, 0.970000f, 0.314498f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Pads"), "PadSmall", "Pad_CandyCane", new Vector3(1.270459f, 0.970000f, -0.155993f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Pads"), "PadSmall", "Pad_MiniUmbrella", new Vector3(1.169338f, 0.970000f, -0.520623f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Pads"), "PadSmall", "Pad_MagicWand", new Vector3(0.994747f, 0.970000f, -0.805530f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "01_Serving", "DisplayExamples"), "Display_ExampleCone", "Display_ExampleCone", new Vector3(-1.262322f, 0.999000f, 0.385931f), IceCreamV4Item.Kind.DisplayExample, false);
            AddItem(Group(root.transform, "01_Serving", "DisplayExamples"), "Display_ExampleCup", "Display_ExampleCup", new Vector3(-1.275022f, 0.999000f, -0.341641f), IceCreamV4Item.Kind.DisplayExample, false);
            AddItem(Group(root.transform, "01_Serving", "Containers"), "WaffleCone", "WaffleCone_155", new Vector3(-1.622291f, 0.988000f, 0.756487f), IceCreamV4Item.Kind.ServingContainer, true);
            AddItem(Group(root.transform, "01_Serving", "Containers"), "WaffleCone", "WaffleCone_188", new Vector3(-1.772580f, 0.988000f, -0.249120f), IceCreamV4Item.Kind.ServingContainer, true);
            AddItem(Group(root.transform, "01_Serving", "Containers"), "WaffleCone", "WaffleCone_217", new Vector3(-1.429558f, 0.988000f, -1.077249f), IceCreamV4Item.Kind.ServingContainer, true);
            AddItem(Group(root.transform, "01_Serving", "Containers"), "PaperCup", "PaperCup_172", new Vector3(-1.772580f, 0.988000f, 0.249120f), IceCreamV4Item.Kind.ServingContainer, true);
            AddItem(Group(root.transform, "01_Serving", "Containers"), "PaperCup", "PaperCup_204", new Vector3(-1.635246f, 0.988000f, -0.728059f), IceCreamV4Item.Kind.ServingContainer, true);
            AddItem(Group(root.transform, "01_Serving", "Containers"), "PaperCup", "PaperCup_181", new Vector3(-1.789727f, 0.988000f, -0.031240f), IceCreamV4Item.Kind.ServingContainer, true);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "FlavorTubs"), "FlavorTub_Vanilla", "FlavorTub_Vanilla", new Vector3(-0.515000f, 0.527000f, 1.325000f), IceCreamV4Item.Kind.FlavorTub, false);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "FlavorTubs"), "FlavorTub_Chocolate", "FlavorTub_Chocolate", new Vector3(0.000000f, 0.527000f, 1.325000f), IceCreamV4Item.Kind.FlavorTub, false);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "FlavorTubs"), "FlavorTub_Strawberry", "FlavorTub_Strawberry", new Vector3(0.515000f, 0.527000f, 1.325000f), IceCreamV4Item.Kind.FlavorTub, false);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "FlavorTubs"), "FlavorTub_Matcha", "FlavorTub_Matcha", new Vector3(-0.515000f, 0.527000f, 1.690000f), IceCreamV4Item.Kind.FlavorTub, false);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "FlavorTubs"), "FlavorTub_Blueberry", "FlavorTub_Blueberry", new Vector3(0.000000f, 0.527000f, 1.690000f), IceCreamV4Item.Kind.FlavorTub, false);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "FlavorTubs"), "FlavorTub_Mango", "FlavorTub_Mango", new Vector3(0.515000f, 0.527000f, 1.690000f), IceCreamV4Item.Kind.FlavorTub, false);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "Tools"), "ScoopTool", "ScoopTool", new Vector3(-1.160000f, 1.003000f, 1.400000f), IceCreamV4Item.Kind.ScoopTool, true);
            AddItem(Group(root.transform, "02_IceCreamFreezer", "Pads"), "PadTool", "Pad_IceCreamScoop", new Vector3(-1.140000f, 0.970000f, 1.420000f), IceCreamV4Item.Kind.Pad, false);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Shakers"), "Shaker_ChocolateFlakes", "Shaker_ChocolateFlakes", new Vector3(1.441682f, 0.992000f, 0.900863f), IceCreamV4Item.Kind.Shaker, true);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Shakers"), "Shaker_PeanutCrumbs", "Shaker_PeanutCrumbs", new Vector3(1.687328f, 0.992000f, 0.207178f), IceCreamV4Item.Kind.Shaker, true);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Shakers"), "Shaker_RainbowCandy", "Shaker_RainbowCandy", new Vector3(1.616796f, 0.992000f, -0.525329f), IceCreamV4Item.Kind.Shaker, true);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Fruits"), "CherryPair", "CherryPair", new Vector3(1.077749f, 0.992000f, 0.726951f), IceCreamV4Item.Kind.Fruit, true);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Fruits"), "BlueberryCluster", "BlueberryCluster", new Vector3(1.261384f, 0.992000f, 0.314498f), IceCreamV4Item.Kind.Fruit, true);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Decorations"), "CandyCane", "CandyCane", new Vector3(1.270459f, 0.992000f, -0.155993f), IceCreamV4Item.Kind.Decoration, true);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Decorations"), "MiniUmbrella", "MiniUmbrella", new Vector3(1.169338f, 0.992000f, -0.520623f), IceCreamV4Item.Kind.Decoration, true);
            AddItem(Group(root.transform, "03_ToppingsAndDecorations", "Decorations"), "MagicWand", "MagicWand", new Vector3(0.994747f, 0.992000f, -0.805530f), IceCreamV4Item.Kind.Decoration, true);
            Directory.CreateDirectory(ModelFolder);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log("Created independent Ice Cream v4 Prefab: " + PrefabPath);
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
        }
        catch (Exception e)
        {
            Debug.LogException(e);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static Transform Group(Transform parent, string section, string group)
    {
        Transform first = parent.Find(section);
        if (first == null)
        {
            var obj = new GameObject(section);
            first = obj.transform;
            first.SetParent(parent, false);
        }
        Transform second = first.Find(group);
        if (second == null)
        {
            var obj = new GameObject(group);
            second = obj.transform;
            second.SetParent(first, false);
        }
        return second;
    }

    private static void AddItem(Transform parent, string assetName, string instanceName, Vector3 localPos,
        IceCreamV4Item.Kind? kind, bool intendedForGrab)
    {
        string subdir = kind.HasValue ? "Props" : "Fixed";
        string path = ObjRoot + "/" + subdir + "/" + assetName + ".obj";
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null) throw new FileNotFoundException("Missing model: " + path);

        GameObject instance = PrefabUtility.InstantiatePrefab(model) as GameObject;
        if (instance == null) throw new Exception("Could not instantiate " + path);
        instance.name = instanceName;
        instance.transform.SetParent(parent, false);
        instance.transform.localPosition = localPos;
        instance.transform.localRotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;
        ApplyPalette(instance);

        if (kind.HasValue)
        {
            // One descriptor and one logical BoxCollider for each whole item.
            var item = instance.AddComponent<IceCreamV4Item>();
            item.kind = kind.Value;
            item.itemId = instanceName;
            item.intendedForGrab = intendedForGrab;
            AddBoundBox(instance);
        }
        else
        {
            // Separate nonconvex MeshColliders for static furniture, preserving the central gap.
            foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null) continue;
                if (filter.gameObject.GetComponent<Collider>() != null) continue;
                MeshCollider meshCollider = filter.gameObject.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = filter.sharedMesh;
                meshCollider.convex = false;
            }
        }
    }

    private static void AddBoundBox(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        Bounds all = renderers[0].bounds;
        foreach (Renderer renderer in renderers) all.Encapsulate(renderer.bounds);
        Vector3 min = go.transform.InverseTransformPoint(all.min);
        Vector3 max = go.transform.InverseTransformPoint(all.max);
        BoxCollider collider = go.GetComponent<BoxCollider>();
        if (collider == null) collider = go.AddComponent<BoxCollider>();
        collider.center = (max + min) * 0.5f;
        collider.size = max - min;
    }

    private static void ApplyPalette(GameObject go)
    {
        foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>())
        {
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int k = 0; k < materials.Length; k++)
            {
                if (materials[k] == null) continue;
                string key = materials[k].name;
                // Unity can append suffixes to imported material names.
                int space = key.IndexOf(' ');
                if (space >= 0) key = key.Substring(0, space);
                if (!Palette.ContainsKey(key)) continue;
                materials[k] = MaterialFor(key);
                changed = true;
            }
            if (changed) renderer.sharedMaterials = materials;
        }
    }

    private static Material MaterialFor(string name)
    {
        Material cached;
        if (LoadedMaterials.TryGetValue(name, out cached) && cached != null) return cached;
        string matFolder = ModelFolder + "/Materials_v4";
        Directory.CreateDirectory(matFolder);
        string path = matFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            Color color;
            ColorUtility.TryParseHtmlString(Palette[name], out color);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(mat, path);
        }
        LoadedMaterials[name] = mat;
        return mat;
    }
}
