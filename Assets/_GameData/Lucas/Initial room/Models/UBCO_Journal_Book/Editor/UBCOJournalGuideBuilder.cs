#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// One-time EDITOR ONLY builder. It creates ordinary scene objects using Unity,
/// not hand-written prefab/YAML files. It deliberately does not change the
/// existing journal, page deformation, photo dive, or Abraham controller scripts.
/// Requires the existing UBCOJournalRoomGuide runtime script.
/// </summary>
public static class UBCOJournalGuideBuilder
{
    private const string MaterialsFolder =
        "Assets/_GameData/Lucas/Initial room/Models/UBCO_Journal_Book/Materials";
    private const string GeneratedFolder = MaterialsFolder + "/RoomGuideBuiltInUnity";
    private const string RootName = "UBCO_RoomGuide_REBUILT";
    private const string OldName = "JournalRoomGuide_Editable";
    private const string HudName = "HeadsetHint_EDIT_ME";

    [MenuItem("Tools/UBCO Journal/Rebuild Room Guide in Current Scene")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("UBCO Room Guide", "Exit Play Mode before rebuilding.", "OK");
            return;
        }

        UBCOJournalVRController journal = Object.FindFirstObjectByType<UBCOJournalVRController>(
            FindObjectsInactive.Include);
        Camera camera = FindXRCamera();
        TMP_FontAsset font = FindFont();

        if (journal == null || camera == null)
        {
            EditorUtility.DisplayDialog("UBCO Room Guide",
                "Could not find the UBCO Journal controller or XR Camera in this scene.\n" +
                "Open your 'initial room' scene and try again.", "OK");
            return;
        }
        if (font == null)
        {
            EditorUtility.DisplayDialog("TextMeshPro font required",
                "No TMP font asset found. In Unity open Window > TextMeshPro > Import TMP Essential Resources, then retry.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Rebuild room guide",
            "Replace ONLY the old JournalRoomGuide_Editable instance and the previously rebuilt guide/HUD in this scene?\n\n" +
            "The UBCO Journal Book, Abraham scripts, and existing scene furniture will NOT be changed.\n\n" +
            "Save or back up your scene first if you want to preserve the old guide.",
            "Rebuild Guide", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Rebuild UBCO Room Guide");

        RemoveOldGuideObject(OldName);
        RemoveOldGuideObject(RootName);
        RemoveOldHud(camera.transform);

        EnsureFolder(GeneratedFolder);
        Material wood = MakeMaterial("Guide_Wood_Matte", new Color(.25f, .145f, .092f));
        Material dark = MakeMaterial("Guide_Frame_Dark", new Color(.105f, .075f, .06f));
        Material gold = MakeMaterial("Guide_Gold_Warm", new Color(.93f, .67f, .34f));
        Material post = MakeMaterial("Guide_Stand_Wood", new Color(.37f, .22f, .12f));
        Mesh arrowTip = GetTriangleMesh();

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Create UBCO room guide");
        UBCOJournalRoomGuide runtimeGuide = root.AddComponent<UBCOJournalRoomGuide>();

        Transform sign = BuildSign(root.transform, journal.transform, camera.transform,
            wood, dark, gold, post, font);
        Transform arrow = BuildArrow(root.transform, journal.transform,
            camera.transform, gold, arrowTip);
        RectTransform hud = BuildHud(camera.transform, font,
            out TMP_Text title, out TMP_Text body);

        runtimeGuide.welcomeSign = sign;
        runtimeGuide.bookArrow = arrow;
        runtimeGuide.headsetHint = hud;
        runtimeGuide.hintTitle = title;
        runtimeGuide.hintBody = body;
        runtimeGuide.bobAmplitude = .035f;
        runtimeGuide.bobFrequency = 2.5f;

        EditorUtility.SetDirty(runtimeGuide);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = root;
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.FrameSelected();
        Undo.CollapseUndoOperations(group);
        Debug.Log("[UBCO Room Guide] Created editable welcome sign, floating arrow and XR HUD. " +
                  "Save the scene (Ctrl+S). Journal Book and controller scripts were not modified.", root);
    }

    [MenuItem("Tools/UBCO Journal/Set Welcome Sign to Press B (Keep Layout)")]
    public static void SetWelcomeSignStartPrompt()
    {
        // Changes only the existing TextMeshPro labels, not the sign's
        // position, rotation, size, materials or any journal object.
        UBCOJournalRoomGuide guide = Object.FindFirstObjectByType<UBCOJournalRoomGuide>(
            FindObjectsInactive.Include);
        if (guide == null || guide.welcomeSign == null)
        {
            EditorUtility.DisplayDialog("UBCO Room Guide",
                "No built room guide found in this scene. Open the initial room first.", "OK");
            return;
        }

        int updated = 0;
        foreach (TMP_Text label in guide.welcomeSign.GetComponentsInChildren<TMP_Text>(true))
        {
            if (!label.name.EndsWith("Action_EDIT_TEXT")) continue;
            Undo.RecordObject(label, "Set Welcome Sign B Start Prompt");
            label.text = "PRESS B TO START";
            EditorUtility.SetDirty(label);
            updated++;
        }
        if (updated == 0)
        {
            EditorUtility.DisplayDialog("UBCO Room Guide",
                "No sign action labels were found. Check WelcomeSign_EDIT_ME children.", "OK");
            return;
        }
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("[UBCO Room Guide] Updated " + updated +
                  " sign labels to PRESS B TO START. Positions were not changed.");
    }

    private static Camera FindXRCamera()
    {
        Camera[] all = Object.FindObjectsByType<Camera>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Camera camera in all)
        {
            Transform t = camera.transform;
            while (t != null)
            {
                if (t.name.Contains("XR Origin")) return camera;
                t = t.parent;
            }
        }
        foreach (Camera camera in all)
            if (camera.CompareTag("MainCamera")) return camera;
        return all.Length > 0 ? all[0] : null;
    }

    private static TMP_FontAsset FindFont()
    {
        if (TMP_Settings.defaultFontAsset != null) return TMP_Settings.defaultFontAsset;
        string[] ids = AssetDatabase.FindAssets("t:TMP_FontAsset");
        foreach (string id in ids)
        {
            TMP_FontAsset asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                AssetDatabase.GUIDToAssetPath(id));
            if (asset != null) return asset;
        }
        return null;
    }

    private static void RemoveOldGuideObject(string name)
    {
        // Scene instances only. Never deletes any prefab asset from Project.
        var roots = SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (GameObject go in roots)
            if (go.name == name) Undo.DestroyObjectImmediate(go);
    }

    private static void RemoveOldHud(Transform camera)
    {
        for (int i = camera.childCount - 1; i >= 0; --i)
        {
            Transform child = camera.GetChild(i);
            if (child.name == HudName) Undo.DestroyObjectImmediate(child.gameObject);
        }
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int cut = path.LastIndexOf('/');
        string parent = path.Substring(0, cut);
        string leaf = path.Substring(cut + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, leaf);
    }

    private static Material MakeMaterial(string name, Color color)
    {
        string path = GeneratedFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Standard");
        material = new Material(shader) { name = name };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static Mesh GetTriangleMesh()
    {
        string path = GeneratedFolder + "/Guide_Arrow_Triangle.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = new Mesh { name = "Guide_Arrow_Triangle" };
        mesh.vertices = new[] {
            new Vector3(-.17f, -.025f, 0f),
            new Vector3( .17f, -.025f, 0f),
            new Vector3(0f, -.245f, 0f),
            new Vector3(-.17f, -.025f, 0f),
            new Vector3( .17f, -.025f, 0f),
            new Vector3(0f, -.245f, 0f)
        };
        mesh.triangles = new[] { 0, 2, 1, 3, 4, 5 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static GameObject Child(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static GameObject Cube(string name, Transform parent, Vector3 pos,
        Vector3 size, Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = name;
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = pos;
        cube.transform.localScale = size;
        cube.GetComponent<MeshRenderer>().sharedMaterial = material;
        Collider collider = cube.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        return cube;
    }

    private static Transform BuildSign(Transform root, Transform journal,
        Transform head, Material wood, Material frame, Material gold,
        Material post, TMP_FontAsset font)
    {
        GameObject sign = Child("WelcomeSign_EDIT_ME", root);
        Vector3 p = journal.position + new Vector3(-1.4f, -journal.position.y, -.25f);
        sign.transform.position = p;
        Vector3 toPlayer = head.position - sign.transform.position;
        toPlayer.y = 0;
        if (toPlayer.sqrMagnitude > .01f)
            sign.transform.rotation = Quaternion.LookRotation(toPlayer.normalized, Vector3.up);

        Cube("Ground_Base", sign.transform, new Vector3(0,.04f,0),
            new Vector3(.62f,.08f,.39f), frame);
        Cube("Wooden_Post", sign.transform, new Vector3(0,.70f,-.025f),
            new Vector3(.12f,1.25f,.13f), post);
        Cube("Board_Frame", sign.transform, new Vector3(0,1.48f,0),
            new Vector3(1.57f,.93f,.11f), frame);
        Cube("Board_Front_IndependentMaterial", sign.transform,
            new Vector3(0,1.48f,.059f), new Vector3(1.49f,.85f,.012f),wood);
        Cube("Board_Back_IndependentMaterial", sign.transform,
            new Vector3(0,1.48f,-.059f), new Vector3(1.49f,.85f,.012f),wood);
        // Thin frame lines, on both sides, not journal leather textures.
        foreach (float side in new[] { -1f, 1f })
        {
            float z = side * .071f;
            Cube("Gold_Frame_Top",sign.transform,new Vector3(0,1.86f,z),
                new Vector3(1.39f,.012f,.01f),gold);
            Cube("Gold_Frame_Bottom",sign.transform,new Vector3(0,1.10f,z),
                new Vector3(1.39f,.012f,.01f),gold);
            Cube("Gold_Frame_Left",sign.transform,new Vector3(-.70f,1.48f,z),
                new Vector3(.012f,.76f,.01f),gold);
            Cube("Gold_Frame_Right",sign.transform,new Vector3(.70f,1.48f,z),
                new Vector3(.012f,.76f,.01f),gold);
        }

        BuildSignText(sign.transform,font,false);
        BuildSignText(sign.transform,font,true);
        return sign.transform;
    }

    private static void BuildSignText(Transform sign, TMP_FontAsset font, bool back)
    {
        string prefix = back ? "Back_" : "Front_";
        float z = back ? -.081f : .081f;
        Quaternion rotation = back ? Quaternion.Euler(0,180,0) : Quaternion.identity;
        WorldText(prefix+"Title_EDIT_TEXT",sign,font,"WELCOME TO UBCO",
            new Vector3(0,1.76f,z),rotation,3.9f,.025f,new Color(1f,.88f,.66f));
        WorldText(prefix+"Subtitle_EDIT_TEXT",sign,font,
            "ONE JOURNAL  /  THREE CLUBS",
            new Vector3(0,1.60f,z),rotation,3.3f,.022f,new Color(1f,.78f,.45f));
        WorldText(prefix+"Story_EDIT_TEXT",sign,font,
            "Every club has a story.\nYour adventure begins with a page.",
            new Vector3(0,1.39f,z),rotation,3.2f,.023f,new Color(.97f,.93f,.86f));
        WorldText(prefix+"Action_EDIT_TEXT",sign,font,
            "PRESS B TO START",
            new Vector3(0,1.17f,z),rotation,3.1f,.022f,new Color(1f,.78f,.45f));
    }

    private static TextMeshPro WorldText(string name, Transform parent,
        TMP_FontAsset font, string text, Vector3 pos, Quaternion rot,
        float fontSize, float scale, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshPro));
        obj.transform.SetParent(parent,false);
        obj.transform.localPosition = pos;
        obj.transform.localRotation = rot;
        obj.transform.localScale = Vector3.one * scale;
        TextMeshPro label = obj.GetComponent<TextMeshPro>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Overflow;
        RectTransform rect = label.rectTransform;
        rect.sizeDelta = new Vector2(55f, 9f);
        return label;
    }

    private static Transform BuildArrow(Transform root, Transform journal,
        Transform camera, Material gold, Mesh triangle)
    {
        GameObject arrow = Child("BookArrow_EDIT_ME",root);
        arrow.transform.position = journal.position + new Vector3(0,.52f,0);
        Vector3 dir = camera.position - arrow.transform.position;
        dir.y = 0;
        if (dir.sqrMagnitude > .001f)
            arrow.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
        Cube("Rectangle_Shaft",arrow.transform,new Vector3(0,.08f,0),
            new Vector3(.075f,.29f,.015f),gold);
        GameObject tip = Child("Triangle_Tip",arrow.transform);
        MeshFilter filter = tip.AddComponent<MeshFilter>();
        filter.sharedMesh = triangle;
        MeshRenderer renderer = tip.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = gold;
        return arrow.transform;
    }

    private static RectTransform BuildHud(Transform xrCamera, TMP_FontAsset font,
        out TMP_Text title, out TMP_Text body)
    {
        GameObject hudGo = new GameObject(HudName, typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler));
        hudGo.transform.SetParent(xrCamera,false);
        RectTransform rect = hudGo.GetComponent<RectTransform>();
        rect.localPosition = new Vector3(0,.24f,.85f);
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one * .001f;
        rect.sizeDelta = new Vector2(1080,272);
        Canvas canvas = hudGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = xrCamera.GetComponent<Camera>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 100;

        RectTransform background = UiRect("Translucent_Brown_Panel_EDIT_COLOR",
            hudGo.transform, new Vector2(1080,272),Vector2.zero);
        Image image = background.gameObject.AddComponent<Image>();
        image.color = new Color(.18f,.105f,.065f,.76f);
        image.raycastTarget = false;

        title = UiText("Title_EDIT_TEXT", background, font,
            "THE STORY STARTS HERE", new Vector2(0,54),
            new Vector2(1010,90),52,new Color(1f,.86f,.63f));
        body = UiText("Body_EDIT_TEXT", background, font,
            "Find the journal beneath the arrow\nHold GRIP to turn its pages",
            new Vector2(0,-47),new Vector2(1010,133),37,Color.white);
        return rect;
    }

    private static RectTransform UiRect(string name, Transform parent,
        Vector2 size, Vector2 anchoredPosition)
    {
        GameObject obj = new GameObject(name,typeof(RectTransform));
        obj.transform.SetParent(parent,false);
        RectTransform rect = obj.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
        rect.pivot = new Vector2(.5f,.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        return rect;
    }

    private static TMP_Text UiText(string name, Transform parent,
        TMP_FontAsset font, string text, Vector2 position,
        Vector2 size, float fontSize, Color color)
    {
        RectTransform rect = UiRect(name,parent,size,position);
        TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;
        return label;
    }
}
#endif
