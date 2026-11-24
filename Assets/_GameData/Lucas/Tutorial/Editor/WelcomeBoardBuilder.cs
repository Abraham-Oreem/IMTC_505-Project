using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEditor;

public static class WelcomeBoardBuilder
{
    [MenuItem("Tools/Tutorial/Create Welcome Board Prefab")]
    public static void Build()
    {
        const string path = "Assets/_GameData/Lucas/Tutorial/Models/CampusWelcomeSections/CampusWelcomeSections.obj";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!model) { Debug.LogError("Missing model: " + path); return; }
        var root = new GameObject("WelcomeBoard");
        try {
            var mesh = (GameObject)PrefabUtility.InstantiatePrefab(model);
            mesh.transform.SetParent(root.transform, false);
            // Determine which side contains the raised title panel after OBJ import.
            float side = 1f;
            foreach (var r in mesh.GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("TitleSection")) { side = r.bounds.center.z >= 0 ? 1f : -1f; break; }
            var canvasGO = new GameObject("EditableTextCanvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(root.transform, false);
            var canvas = canvasGO.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rect = canvasGO.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1920, 1710);
            rect.localScale = Vector3.one * .001f;
            rect.localPosition = new Vector3(0, 1.4855f, side * .108f);
            rect.localRotation = Quaternion.Euler(0, side > 0 ? 180 : 0, 0);
            AddText(rect, "TitleText", "Welcome to UBCO!", 2075, 1600, 300, 108, FontStyles.Bold, new Color(1f,.96f,.86f));
            AddText(rect, "ContentText", "Explore the campus and discover student clubs.\n\nVisit every club and complete its activity.\n\nNew to VR? Start the tutorial below.", 1465, 1560, 650, 53, FontStyles.Normal, Color.white);
            // Transparent UI button overlays the existing physical button and baked label.
            var buttonGO = new GameObject("StartTutorialButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGO.transform.SetParent(rect, false);
            var br = buttonGO.GetComponent<RectTransform>(); br.sizeDelta = new Vector2(760,150); br.anchoredPosition = new Vector2(0, (0.951f-1.4855f)*1000);
            var img = buttonGO.GetComponent<Image>(); img.color = Color.clear; img.raycastTarget = true;
            var button = buttonGO.GetComponent<Button>(); button.targetGraphic = img; button.transition = Selectable.Transition.None;
            const string folder = "Assets/_GameData/Lucas/Tutorial/Prefabs";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/_GameData/Lucas/Tutorial", "Prefabs");
            const string prefab = folder + "/WelcomeBoard.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, prefab);
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(prefab);
            Debug.Log("Created " + prefab + ". Configure your VR UI input and Button OnClick in the scene.");
        } finally { Object.DestroyImmediate(root); }
    }
    static void AddText(RectTransform parent, string name, string content, float yMM, float width, float height, float size, FontStyles style, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent,false);
        var r = go.GetComponent<RectTransform>(); r.sizeDelta = new Vector2(width,height); r.anchoredPosition = new Vector2(0,yMM-1485.5f);
        var t = go.GetComponent<TextMeshProUGUI>(); t.text=content; t.fontSize=size; t.fontStyle=style; t.color=color; t.alignment=TextAlignmentOptions.Center; t.enableAutoSizing=true; t.fontSizeMin=24; t.fontSizeMax=size; t.raycastTarget=false;
    }
}
