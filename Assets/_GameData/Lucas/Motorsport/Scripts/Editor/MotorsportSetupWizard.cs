#if UNITY_EDITOR
using UnityEditor;
using System.IO;
using UnityEngine;

/// <summary>
/// Optional one-click wiring for an existing six-group RaceCarRoot.
/// Select the RaceCarRoot instance in the SCENE, not the OBJ asset.
/// </summary>
public static class MotorsportSetupWizard
{
    private static readonly string[] GroupNames =
    {
        "01_Body", "02_Front_Wing", "03_Rear_Wing", "04_Wheels_Suspension",
        "05_Cockpit", "06_Safety"
    };
    private static readonly string[] Titles =
    {
        "Body", "Front Wing", "Rear Wing", "Wheels and Suspension", "Cockpit", "Safety Features"
    };
    private static readonly string[] Descriptions =
    {
        "Explore the body of the UBCO Motorsport car. Its shape brings together the vehicle's major visible components and defines the overall appearance.",
        "The front wing helps manage airflow at the front of the race car. Aerodynamic design can affect grip, balance, and performance.",
        "The rear wing is designed to influence airflow and downforce. Its configuration is one of the factors affecting the car's aerodynamic balance.",
        "The wheels connect the car to the track, while the suspension supports wheel movement and vehicle handling. Inspect how these components work together.",
        "The cockpit is the driver's operating space. It brings together seating, steering, and other driver controls within the car's packaging constraints.",
        "Safety structures are intended to protect the driver. This model highlights the visible safety-related components; exact specifications should be verified with the team."
    };

    [MenuItem("Tools/Motorsport/Configure selected RaceCarRoot")]
    private static void Configure()
    {
        Transform carRoot = Selection.activeTransform;
        if (carRoot == null) return;

        Transform booth = carRoot.parent;
        if (booth == null)
        {
            EditorUtility.DisplayDialog("Motorsport", "RaceCarRoot must be a child of MotorsportBooth.", "OK");
            return;
        }

        MotorsportPart[] parts = new MotorsportPart[GroupNames.Length];
        int madeColliders = 0;
        for (int i = 0; i < GroupNames.Length; i++)
        {
            Transform group = carRoot.Find(GroupNames[i]);
            if (group == null)
            {
                EditorUtility.DisplayDialog("Motorsport",
                    "Missing child: " + GroupNames[i] + "\nExpand the six imported OBJ groups and check names.", "OK");
                return;
            }
            MotorsportPart part = group.GetComponent<MotorsportPart>();
            bool newPart = part == null;
            if (newPart) part = Undo.AddComponent<MotorsportPart>(group.gameObject);
            SerializedObject partSO = new SerializedObject(part);
            partSO.FindProperty("partId").stringValue = GroupNames[i];
            // Re-running setup should NEVER erase introductions customized by user.
            if (newPart || string.IsNullOrWhiteSpace(partSO.FindProperty("displayName").stringValue))
                partSO.FindProperty("displayName").stringValue = Titles[i];
            if (newPart || string.IsNullOrWhiteSpace(partSO.FindProperty("introduction").stringValue))
                partSO.FindProperty("introduction").stringValue = Descriptions[i];
            partSO.ApplyModifiedProperties();
            parts[i] = part;

            // Static concave MeshColliders match fine mechanical geometry better
            // than a single giant BoxCollider on the whole car.
            MeshFilter[] meshes = group.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter filter in meshes)
            {
                if (filter.sharedMesh == null) continue;
                if (filter.GetComponent<Collider>() != null) continue;
                MeshCollider meshCollider = Undo.AddComponent<MeshCollider>(filter.gameObject);
                meshCollider.sharedMesh = filter.sharedMesh;
                meshCollider.convex = false; // static only, no Rigidbody on the car
                madeColliders++;
            }
        }

        MotorsportPartInfoPanel panel = booth.GetComponentInChildren<MotorsportPartInfoPanel>(true);
        if (panel == null)
        {
            GameObject ui = new GameObject("MotorsportPartHUD");
            Undo.RegisterCreatedObjectUndo(ui, "Create Motorsport HUD");
            Undo.SetTransformParent(ui.transform, booth, "Parent Motorsport HUD");
            panel = Undo.AddComponent<MotorsportPartInfoPanel>(ui);
        }
        MotorsportPartSelector selector = booth.GetComponent<MotorsportPartSelector>();
        if (selector == null) selector = Undo.AddComponent<MotorsportPartSelector>(booth.gameObject);

        Camera camera = Camera.main;
        Transform rightRayOrigin = null;
        HandInteractor[] handInteractors = Object.FindObjectsByType<HandInteractor>(FindObjectsSortMode.None);
        foreach (HandInteractor hand in handInteractors)
        {
            if (hand.Hand != Hand.Right) continue;
            // Read the existing HandInteractor's private serialized Ray Origin
            // through the editor. No edits to teammates' scripts are needed.
            SerializedObject handSO = new SerializedObject(hand);
            SerializedProperty rayProp = handSO.FindProperty("rayOrigin");
            if (rayProp != null) rightRayOrigin = rayProp.objectReferenceValue as Transform;
            if (rightRayOrigin == null) rightRayOrigin = hand.transform;
            break;
        }

        Material fadeTemplate = EnsureFadeMaterial();
        Material highlightTemplate = EnsureHighlightMaterial();
        SerializedObject selectorSO = new SerializedObject(selector);
        SerializedProperty partArray = selectorSO.FindProperty("parts");
        partArray.arraySize = parts.Length;
        for (int i = 0; i < parts.Length; i++)
            partArray.GetArrayElementAtIndex(i).objectReferenceValue = parts[i];
        selectorSO.FindProperty("infoPanel").objectReferenceValue = panel;
        selectorSO.FindProperty("fadeMaterialTemplate").objectReferenceValue = fadeTemplate;
        selectorSO.FindProperty("highlightMaterialTemplate").objectReferenceValue = highlightTemplate;
        SerializedProperty glowProp = selectorSO.FindProperty("glowStrength");
        if (glowProp.floatValue < 0.6f) glowProp.floatValue = 0.85f;
        selectorSO.FindProperty("club").objectReferenceValue = booth.GetComponent<MotorsportClub>();
        selectorSO.FindProperty("playerCamera").objectReferenceValue = camera;
        selectorSO.FindProperty("controllerRayOrigin").objectReferenceValue = rightRayOrigin;
        selectorSO.FindProperty("requireTriggerToHover").boolValue = true;
        selectorSO.ApplyModifiedProperties();

        SerializedObject panelSO = new SerializedObject(panel);
        panelSO.FindProperty("playerCamera").objectReferenceValue = camera;
        // Migrate the existing left-upper HUD created by v2. Changing C# field
        // initializers alone does not change previously serialized scene data.
        SerializedProperty viewportProp = panelSO.FindProperty("viewportPosition");
        // Explicit v3 reset requested for this Booth: position near upper-right center.
        // Users can fine-tune these numbers in MotorsportPartHUD Inspector afterward.
        viewportProp.vector2Value = new Vector2(0.64f, 0.66f);
        SerializedProperty distanceProp = panelSO.FindProperty("distanceFromHead");
        if (Mathf.Abs(distanceProp.floatValue - 1.55f) < 0.02f)
            distanceProp.floatValue = 1.50f;
        panelSO.ApplyModifiedProperties();

        Selection.activeGameObject = booth.gameObject;
        EditorUtility.DisplayDialog("Motorsport setup complete",
            "Six parts configured. Added " + madeColliders + " MeshColliders.\n" +
            "Created/updated MotorsportPartSelector, MotorsportPartHUD, fade and highlight materials.\n" +
            "Now check Fade Material Template, Highlight Material Template and HUD Viewport Position.\n" +
            "Save the scene (Ctrl+S), then press Play.", "OK");
    }

    private static Material EnsureFadeMaterial()
    {
        const string materialFolder = "Assets/_GameData/Lucas/Motorsport/Materials";
        const string materialPath = materialFolder + "/Motorsport_PartFade.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material != null) return material;
        Shader shader = Shader.Find("Motorsport/Part Fade URP");
        if (shader == null)
        {
            Debug.LogError("Motorsport: missing Assets/_GameData/Lucas/Motorsport/Shaders/MotorsportPartFade.shader. Import the patch shader first.");
            return null;
        }
        Directory.CreateDirectory(materialFolder);
        AssetDatabase.Refresh();
        material = new Material(shader) { name = "Motorsport_PartFade" };
        AssetDatabase.CreateAsset(material, materialPath);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static Material EnsureHighlightMaterial()
    {
        const string materialFolder = "Assets/_GameData/Lucas/Motorsport/Materials";
        const string materialPath = materialFolder + "/Motorsport_PartHighlight.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material != null) return material;
        Shader shader = Shader.Find("Motorsport/Part Highlight URP");
        if (shader == null)
        {
            Debug.LogError("Motorsport: missing Assets/_GameData/Lucas/Motorsport/Shaders/MotorsportPartHighlight.shader.");
            return null;
        }
        Directory.CreateDirectory(materialFolder);
        AssetDatabase.Refresh();
        material = new Material(shader) { name = "Motorsport_PartHighlight" };
        AssetDatabase.CreateAsset(material, materialPath);
        AssetDatabase.SaveAssets();
        return material;
    }

    [MenuItem("Tools/Motorsport/Configure selected RaceCarRoot", true)]
    private static bool ValidateConfigure() => Selection.activeTransform != null;
}
#endif
