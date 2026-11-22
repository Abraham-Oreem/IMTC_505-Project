#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One consolidated setup tool for the new display stand and first-time tutorial.
/// Safe to re-run: reuses existing objects and DOES NOT move the booth or existing props.
/// </summary>
public static class IceCreamClubSetup
{
    [MenuItem("Tools/Ice Cream Club/Setup Display Stand and Tutorial")]
    private static void Setup()
    {
        Scene scene = SceneManager.GetActiveScene();
        IceCreamGameplay gameplay = FindBooth(scene);
        if (gameplay == null)
        {
            EditorUtility.DisplayDialog("Ice Cream Club", "Open the scene containing the active IceCreamGameplay booth, then run again.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Create Ice Cream Display Stand and Tutorial");
        int undoGroup = Undo.GetCurrentGroup();

        IceCreamPresentationStand stand = gameplay.GetComponentInChildren<IceCreamPresentationStand>(true);
        if (stand == null) stand = CreateStand(gameplay.transform);
        // Preserve the user's existing stand rotation AND manually corrected text orientation.
        // This menu must never rotate a cabinet, text label, slot, or existing prop.
        TMP_Text count = stand.countText;
        if (count == null) count = stand.transform.Find("DisplayCountLabel")?.GetComponent<TMP_Text>();
        if (count != null && stand.countText == null)
        {
            Undo.RecordObject(stand, "Assign count label");
            stand.countText = count;
            EditorUtility.SetDirty(stand);
        }
        // Add a single, editable trash bin on the existing stand, without
        // disturbing any previously adjusted furniture or item positions.
        if (stand.trashOpening == null)
        {
            Transform bin = stand.transform.Find("IceCreamTrashBin");
            if (bin == null) bin = CreateTrashBin(stand.transform);
            Transform opening = bin.Find("TrashOpening");
            if (opening != null)
            {
                Undo.RecordObject(stand, "Connect ice cream trash opening");
                stand.trashOpening = opening;
                EditorUtility.SetDirty(stand);
            }
        }

        // The player wants a lidless bin with a genuinely open top.
        // Remove all previous lid/flat-cover parts and rebuild its body in place.
        Transform existingBin = stand.transform.Find("IceCreamTrashBin");
        if (existingBin == null && stand.trashOpening != null)
            existingBin = stand.trashOpening.parent;
        if (existingBin != null) EnsureOpenTrashBin(existingBin);

        if (stand.gameplay != gameplay)
        {
            Undo.RecordObject(stand, "Assign gameplay");
            stand.gameplay = gameplay;
            EditorUtility.SetDirty(stand);
        }

        IceCreamTutorial tutorial = gameplay.GetComponent<IceCreamTutorial>();
        if (tutorial == null) tutorial = Undo.AddComponent<IceCreamTutorial>(gameplay.gameObject);
        Transform existing = gameplay.transform.Find("IceCream_TutorialHUD");
        Canvas canvas = existing != null ? existing.GetComponent<Canvas>() : null;
        TextMeshProUGUI label = canvas != null ? canvas.GetComponentInChildren<TextMeshProUGUI>(true) : null;
        if (canvas == null)
            CreateHUD(gameplay.transform, out canvas, out label);
        else if (label == null)
            label = CreateHUDText(canvas.transform);

        ApplyHUDStyle(canvas, label);
        Undo.RecordObject(tutorial, "Assign tutorial HUD");
        tutorial.hudCanvas = canvas;
        tutorial.instructionText = label;
        tutorial.showTargetArrow = true;
        if (tutorial.tutorialZone == null)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform candidate in root.GetComponentsInChildren<Transform>(true))
                {
                    if (candidate.name != "Cylinder" && candidate.name != "IceCreamTutorialZone") continue;
                    tutorial.tutorialZone = candidate;
                    break;
                }
                if (tutorial.tutorialZone != null) break;
            }
        }
        // Old serialized completion data is no longer used by the runtime script.
        tutorial.showTutorial = true;
        EditorUtility.SetDirty(tutorial);

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = stand.gameObject;
        Debug.Log("[IceCreamClub] Tutorial zone=" + (tutorial.tutorialZone != null ? tutorial.tutorialZone.name : "MISSING") + ", trash=" + (stand.trashOpening != null ? stand.trashOpening.name : "MISSING") + ". Existing orientations preserved.", stand);
        EditorUtility.DisplayDialog("Ice Cream Club - UPDATED", "Tutorial zone: " +
            (tutorial.tutorialZone != null ? tutorial.tutorialZone.name : "NOT FOUND") +
            "\nTrash: OPEN top (NO LID)" +
            "\nDisplay: pickup re-docking guard installed" +
            "\nTutorial: restarts on every game launch, A replays" +
            "\n\nSave Ctrl+S. No booth or item positions moved.", "OK");
    }

    private static IceCreamGameplay FindBooth(Scene scene)
    {
        IceCreamGameplay best = null;
        int bestCount = 0;
        foreach (var candidate in Object.FindObjectsByType<IceCreamGameplay>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (candidate.gameObject.scene != scene) continue;
            int count = candidate.GetComponentsInChildren<IceCreamInteractionItem>(true).Length;
            if (count > bestCount) { best = candidate; bestCount = count; }
        }
        return best;
    }

    private static IceCreamPresentationStand CreateStand(Transform boothRoot)
    {
        GameObject root = new GameObject("IceCreamPresentationStand");
        Undo.RegisterCreatedObjectUndo(root, "Create finished ice cream display stand");
        root.transform.SetParent(boothRoot, false);
        // Default in front of the entry opening. Adjust in the editor without changing any scripts.
        root.transform.localPosition = new Vector3(0f, 0f, -2.10f);
        // Keep the original counter orientation. Never rotate the whole stand for text.
        root.transform.localRotation = Quaternion.identity;

        var teal = Mat("Stand_Teal", new Color(0.04f, 0.75f, 0.80f));
        var light = Mat("Stand_Cream", new Color(0.99f, 0.95f, 0.82f));
        var pink = Mat("Stand_Pink", new Color(0.98f, 0.28f, 0.54f));
        var gold = Mat("Stand_Gold", new Color(1f, 0.76f, 0.14f));
        var dark = Mat("Stand_Dark", new Color(0.11f, 0.20f, 0.29f));

        Cube("Body", root.transform, new Vector3(0f, 0.43f, 0f), new Vector3(1.55f, 0.76f, 0.52f), teal);
        Cube("CounterTop", root.transform, new Vector3(0f, 0.845f, 0f), new Vector3(1.65f, 0.09f, 0.61f), light);
        Cube("FrontAccent", root.transform, new Vector3(0f, 0.57f, -0.268f), new Vector3(1.46f, 0.11f, 0.025f), pink);
        Cube("BottomAccent", root.transform, new Vector3(0f, 0.10f, -0.267f), new Vector3(1.46f, 0.065f, 0.025f), gold);
        Cube("SignBack", root.transform, new Vector3(0f, 1.18f, 0.253f), new Vector3(1.30f, 0.40f, 0.065f), dark);

        IceCreamPresentationStand stand = Undo.AddComponent<IceCreamPresentationStand>(root);
        stand.slots = new Transform[3];
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1) * 0.49f;
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pad.name = "DisplayPad_" + (i + 1);
            pad.transform.SetParent(root.transform, false);
            pad.transform.localPosition = new Vector3(x, 0.912f, 0f);
            pad.transform.localScale = new Vector3(0.315f, 0.023f, 0.315f);
            pad.GetComponent<Renderer>().sharedMaterial = i == 1 ? pink : gold;
            GameObject slot = new GameObject("DessertSlot_" + (i + 1));
            slot.transform.SetParent(root.transform, false);
            slot.transform.localPosition = new Vector3(x, 0.935f, 0f);
            slot.transform.localRotation = Quaternion.identity;
            stand.slots[i] = slot.transform;
        }

        GameObject labelObj = new GameObject("DisplayCountLabel");
        labelObj.transform.SetParent(root.transform, false);
        labelObj.transform.localPosition = new Vector3(0f, 1.18f, 0.302f);
        labelObj.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        labelObj.transform.localScale = Vector3.one * 0.13f;
        var count = labelObj.AddComponent<TextMeshPro>();
        count.text = "FINISHED ICE CREAM  0 / 3";
        count.color = Color.white;
        count.alignment = TextAlignmentOptions.Center;
        count.fontSize = 1.48f;
        count.rectTransform.sizeDelta = new Vector2(9.8f, 2.0f);
        stand.countText = count;
        return stand;
    }

    private static Transform CreateTrashBin(Transform standRoot)
    {
        // Created once. The player can drag IceCreamTrashBin anywhere in the scene afterwards.
        GameObject root = new GameObject("IceCreamTrashBin");
        Undo.RegisterCreatedObjectUndo(root, "Create Ice Cream trash bin");
        root.transform.SetParent(standRoot, false);
        root.transform.localPosition = new Vector3(1.20f, 0f, -0.10f);
        root.transform.localRotation = Quaternion.identity;

        GameObject target = new GameObject("TrashOpening");
        target.transform.SetParent(root.transform, false);
        target.transform.localPosition = new Vector3(0f, 0.78f, 0f);
        EnsureOpenTrashBin(root.transform);
        return root.transform;
    }

    // Convert the OLD solid cylinder and one/two old lids into a real open bin.
    // Idempotent: existing root position, orientation and TrashOpening stay intact.
    private static void EnsureOpenTrashBin(Transform bin)
    {
        string[] obsoleteParts =
        {
            "TrashLidHinge", "TrashLid", "TrashLidHandle",
            "PinkBody", "TopRim", "DarkOpening"
        };
        foreach (string part in obsoleteParts)
        {
            Transform t = bin.Find(part);
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        }
        // Remove any stray duplicate lid objects created under deeper parents.
        foreach (Transform t in bin.GetComponentsInChildren<Transform>(true))
        {
            if (t == bin || t == null) continue;
            if ((t.name == "TrashLid" || t.name == "TrashLidHandle" ||
                 t.name == "TrashLidHinge") && t.gameObject != null)
                Undo.DestroyObjectImmediate(t.gameObject);
        }

        Transform body = bin.Find("TrashOpenBody");
        if (body == null)
        {
            GameObject go = new GameObject("TrashOpenBody", typeof(MeshFilter), typeof(MeshRenderer));
            Undo.RegisterCreatedObjectUndo(go, "Make lidless open trash bin");
            go.transform.SetParent(bin, false);
            body = go.transform;
        }
        body.localPosition = Vector3.zero;
        body.localRotation = Quaternion.identity;
        body.localScale = Vector3.one;
        MeshFilter meshFilter = body.GetComponent<MeshFilter>();
        MeshRenderer meshRenderer = body.GetComponent<MeshRenderer>();
        meshFilter.sharedMesh = GetOpenTrashMeshAsset();
        meshRenderer.sharedMaterials = new Material[]
        {
            Mat("Trash_Pink", new Color(0.96f, 0.25f, 0.57f)),
            Mat("Trash_DarkInterior", new Color(0.10f, 0.14f, 0.20f)),
            Mat("Trash_Gold", new Color(1f, 0.77f, 0.15f))
        };
        EditorUtility.SetDirty(meshFilter);
        EditorUtility.SetDirty(meshRenderer);
        Debug.Log("[IceCreamClub] Removed old lid(s), built open-top trash bin without moving it.", bin);
    }

    private static Mesh GetOpenTrashMeshAsset()
    {
        const string folder = "Assets/_GameData/Lucas/IceCreamClub/Materials/DisplayStand";
        const string path = folder + "/TrashOpenBodyMesh.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null) return existing;
        if (!System.IO.Directory.Exists(folder))
            System.IO.Directory.CreateDirectory(folder);
        const int segments = 40;
        var vertices = new System.Collections.Generic.List<Vector3>();
        var pink = new System.Collections.Generic.List<int>();
        var dark = new System.Collections.Generic.List<int>();
        var gold = new System.Collections.Generic.List<int>();
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * Mathf.PI * 2f / segments;
            float a1 = (i + 1) * Mathf.PI * 2f / segments;
            Vector3 o0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
            Vector3 o1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
            // Outer pink wall. Its top is 0.72 m above the bin root.
            AddTrashQuad(vertices, pink,
                new Vector3(o0.x * 0.225f, 0.72f, o0.z * 0.225f),
                new Vector3(o1.x * 0.225f, 0.72f, o1.z * 0.225f),
                new Vector3(o1.x * 0.20f, 0.08f, o1.z * 0.20f),
                new Vector3(o0.x * 0.20f, 0.08f, o0.z * 0.20f));
            // Inner dark recessed wall, not a flat disc sealing the opening.
            AddTrashQuad(vertices, dark,
                new Vector3(o1.x * 0.185f, 0.72f, o1.z * 0.185f),
                new Vector3(o0.x * 0.185f, 0.72f, o0.z * 0.185f),
                new Vector3(o0.x * 0.158f, 0.14f, o0.z * 0.158f),
                new Vector3(o1.x * 0.158f, 0.14f, o1.z * 0.158f));
            // Narrow gold rim is an annulus with an actual hole.
            AddTrashQuad(vertices, gold,
                new Vector3(o0.x * 0.185f, 0.728f, o0.z * 0.185f),
                new Vector3(o1.x * 0.185f, 0.728f, o1.z * 0.185f),
                new Vector3(o1.x * 0.246f, 0.728f, o1.z * 0.246f),
                new Vector3(o0.x * 0.246f, 0.728f, o0.z * 0.246f));
            // A bottom far BELOW the rim gives visible depth to the opening.
            AddTrashTriangle(vertices, dark,
                new Vector3(0f, 0.14f, 0f),
                new Vector3(o1.x * 0.158f, 0.14f, o1.z * 0.158f),
                new Vector3(o0.x * 0.158f, 0.14f, o0.z * 0.158f));
        }
        Mesh mesh = new Mesh { name = "TrashOpenBodyMesh" };
        mesh.SetVertices(vertices);
        mesh.subMeshCount = 3;
        mesh.SetTriangles(pink, 0);
        mesh.SetTriangles(dark, 1);
        mesh.SetTriangles(gold, 2);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();
        return mesh;
    }

    private static void AddTrashQuad(System.Collections.Generic.List<Vector3> vertices,
        System.Collections.Generic.List<int> indices, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        int n = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
        indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
    }

    private static void AddTrashTriangle(System.Collections.Generic.List<Vector3> vertices,
        System.Collections.Generic.List<int> indices, Vector3 a, Vector3 b, Vector3 c)
    {
        int n = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
    }

    private static void CreateHUD(Transform boothRoot, out Canvas canvas, out TextMeshProUGUI label)
    {
        GameObject root = new GameObject("IceCream_TutorialHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(Image));
        Undo.RegisterCreatedObjectUndo(root, "Create first-time tutorial HUD");
        root.transform.SetParent(boothRoot, false);
        root.transform.localPosition = new Vector3(0f, 1.5f, -0.55f);
        root.transform.localScale = Vector3.one * 0.002f;
        root.transform.localRotation = Quaternion.identity;
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 500;
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(700f, 185f);
        var panel = root.GetComponent<Image>();
        panel.color = new Color(0.96f, 0.28f, 0.60f, 0.78f);
        panel.raycastTarget = false;

        label = CreateHUDText(root.transform);
    }

    private static TextMeshProUGUI CreateHUDText(Transform canvasRoot)
    {
        GameObject textObj = new GameObject("TutorialInstructions", typeof(RectTransform), typeof(TextMeshProUGUI));
        Undo.RegisterCreatedObjectUndo(textObj, "Create tutorial instruction label");
        textObj.transform.SetParent(canvasRoot, false);
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(27f, 15f);
        textRect.offsetMax = new Vector2(-27f, -15f);
        TextMeshProUGUI label = textObj.GetComponent<TextMeshProUGUI>();
        label.text = "Pick up a CONE or CUP with Grip.";
        label.fontSize = 31f;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    // Re-running the SAME setup menu updates the existing panel's appearance.
    // This does not create additional Fix objects or alter the booth layout.
    private static void ApplyHUDStyle(Canvas canvas, TextMeshProUGUI label)
    {
        if (canvas == null || label == null) return;
        Undo.RecordObject(canvas.gameObject, "Enable tutorial canvas");
        canvas.gameObject.SetActive(true);
        Undo.RecordObject(canvas, "Configure world-space tutorial canvas");
        canvas.enabled = true;
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 500;
        RectTransform rect = canvas.GetComponent<RectTransform>();
        if (rect != null)
        {
            Undo.RecordObject(rect, "Reset HUD dimensions and positive scale");
            rect.sizeDelta = new Vector2(700f, 185f);
            rect.localScale = Vector3.one * 0.002f;
        }
        Image panel = canvas.GetComponent<Image>();
        if (panel == null) panel = Undo.AddComponent<Image>(canvas.gameObject);
        Undo.RecordObject(panel, "Set translucent pink tutorial panel");
        panel.color = new Color(0.96f, 0.28f, 0.60f, 0.78f);
        panel.enabled = true;
        panel.raycastTarget = false;
        EditorUtility.SetDirty(panel);
        Undo.RecordObject(label, "Set tutorial text style");
        label.enabled = true;
        label.gameObject.SetActive(true);
        label.color = Color.white;
        label.fontSize = 31f;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.alignment = TextAlignmentOptions.Center;
        EditorUtility.SetDirty(label);
    }

    private static Material Mat(string name, Color color)
    {
        const string folder = "Assets/_GameData/Lucas/IceCreamClub/Materials/DisplayStand";
        if (!System.IO.Directory.Exists(folder))
        {
            System.IO.Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
        }
        string path = folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material; // keep a previously customized color

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        material = new Material(shader);
        material.name = name;
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 scale, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }
}
#endif
