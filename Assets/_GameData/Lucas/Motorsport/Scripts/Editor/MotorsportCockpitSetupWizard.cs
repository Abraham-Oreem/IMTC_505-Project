#if UNITY_EDITOR
using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds an independent, fixed-to-the-car cockpit dashboard in the selected
/// six-group RaceCarRoot without touching the existing Club/Part interaction scripts.
/// </summary>
public static class MotorsportCockpitSetupWizard
{
    private static readonly Color Background = Html("#101D31");
    private static readonly Color Card = Html("#1B2D44");
    private static readonly Color Track = Html("#2C4156");
    private static readonly Color White = Html("#F4F8FF");
    private static readonly Color Muted = Html("#B0C4D6");
    private static readonly Color Green = Html("#37D5B2");
    private static readonly Color Amber = Html("#F5AE5B");
    private static readonly Color Gold = Html("#E9C76F");

    [MenuItem("Tools/Motorsport/Create Cockpit Experience (selected RaceCarRoot)")]
    private static void CreateCockpit()
    {
        Transform root = Selection.activeTransform;
        if (root == null || root.name != "RaceCarRoot" || root.parent == null)
        {
            EditorUtility.DisplayDialog("Motorsport Cockpit", "Select the RaceCarRoot in Hierarchy first.", "OK");
            return;
        }
        Transform booth = root.parent;

        Transform seat = root.Find("DriverSeatPoint");
        if (seat == null)
        {
            GameObject seatGo = MakeGameObject("DriverSeatPoint", root);
            seat = seatGo.transform;
            // The imported MK4 front wing is along local -Z, cockpit near Z=+0.2.
            // This is an approximate driver's eye location; adjust with scene view.
            // Reference layout supplied by the Motorsport scene screenshots.
            seat.localPosition = new Vector3(-1.6f, 0.8f, -0.3f);
            seat.localRotation = Quaternion.Euler(0f, -180f, 0f);
            seat.localScale = Vector3.one;
        }

        MotorsportCockpitDashboard dashboard = seat.GetComponentInChildren<MotorsportCockpitDashboard>(true);
        if (dashboard == null) dashboard = BuildDashboard(seat);

        Transform prompt = root.Find("EnterCarPrompt");
        if (prompt == null) prompt = BuildEnterPrompt(root).transform;
        // Reuse existing position, rotation and scale rather than resetting the
        // user's already adjusted EnterCarPrompt or PromptText transforms.
        UpdatePromptForSeatedMode(prompt);

        MotorsportCockpitController controller = booth.GetComponent<MotorsportCockpitController>();
        if (controller == null) controller = Undo.AddComponent<MotorsportCockpitController>(booth.gameObject);

        PlayerLocomotion locomotion = UnityEngine.Object.FindFirstObjectByType<PlayerLocomotion>();
        Camera camera = Camera.main;
        SerializedObject so = new SerializedObject(controller);
        Assign(so, "raceCarRoot", root);
        Assign(so, "driverSeatPoint", seat);
        Assign(so, "dashboard", dashboard);
        Assign(so, "enterPrompt", prompt.gameObject);
        Assign(so, "xrOrigin", locomotion != null ? locomotion.transform : null);
        Assign(so, "playerLocomotion", locomotion);
        Assign(so, "playerCamera", camera);
        Assign(so, "partInfoPanel", booth.GetComponentInChildren<MotorsportPartInfoPanel>(true));
        so.FindProperty("enterRangeMeters").floatValue = 4f;
        so.FindProperty("allowEnterFromAnywhere").boolValue = false;
        so.ApplyModifiedProperties();

        // The dashboard is an inactive static object until the visitor sits down.
        dashboard.gameObject.SetActive(false);
        prompt.gameObject.SetActive(false);
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Selection.activeGameObject = seat.gameObject;
        EditorUtility.DisplayDialog("Motorsport Cockpit created",
            "Created/reused DriverSeatPoint and both cockpit UIs.\n" +
            "Pedal instructions and dashboard are hidden until seated.\n\n" +
            "Check DriverSeatPoint position/rotation and the dashboard's placement in Scene view.\n" +
            "A enters within 4 m and exits while seated; right Grip closes part introductions. Right Trigger=Throttle; Left Trigger=Brake.\n" +
            "Save Scene (Ctrl+S), then Build & Run on Quest 2.", "OK");
    }

    [MenuItem("Tools/Motorsport/Create Cockpit Experience (selected RaceCarRoot)", true)]
    private static bool Validate() => Selection.activeTransform != null &&
                                      Selection.activeTransform.name == "RaceCarRoot";

    private static MotorsportCockpitDashboard BuildDashboard(Transform seat)
    {
        GameObject go = new GameObject("CockpitDashboard", typeof(RectTransform), typeof(Canvas),
                                       typeof(CanvasScaler), typeof(Image));
        Undo.RegisterCreatedObjectUndo(go, "Create Cockpit Dashboard");
        Undo.SetTransformParent(go.transform, seat, "Parent Dashboard to Car Seat");
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.localPosition = new Vector3(0f, -0.14f, 0.84f);
        // Canvas must face backward toward the driver, whose head looks along seat +Z.
        rt.localRotation = Quaternion.Euler(0f, 180f, 0f);
        rt.localScale = Vector3.one * 0.001f;
        rt.sizeDelta = new Vector2(950f, 400f);

        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 30;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 12f;
        go.GetComponent<Image>().color = Background;
        MakeRect("HeaderStripe", rt, new Vector2(0f, 195f), new Vector2(950f, 9f), Gold);
        MakeText("Header", rt, "UBCO MOTORSPORT  |  COCKPIT SIMULATION", 23f,
                 new Vector2(0f, 169f), new Vector2(900f, 42f), White);

        RectTransform gaugeCard = MakeRect("Gauge", rt, new Vector2(-213f, -29f), new Vector2(494f, 306f), Card);
        MakeText("GaugeTitle", gaugeCard, "ENGINE RPM", 26f,
                 new Vector2(0f, 119f), new Vector2(420f, 43f), Muted);
        // Needle/ticks pivot is at (0,-60) of the gauge card.
        RectTransform needle = MakeRect("RPM_Needle", gaugeCard, new Vector2(0f, -60f),
                                       new Vector2(8f, 124f), Amber);
        needle.pivot = new Vector2(0.5f, 0f);
        needle.anchoredPosition = new Vector2(0f, -60f);
        needle.localRotation = Quaternion.Euler(0f, 0f, 75f);
        for (int i = 0; i <= 8; i++)
        {
            float t = i / 8f;
            float theta = Mathf.Lerp(165f, 15f, t) * Mathf.Deg2Rad;
            Vector2 tickPos = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * 156f + new Vector2(0f, -60f);
            MakeRect("Tick_" + i, gaugeCard, tickPos, new Vector2(5f, 15f),
                     i >= 7 ? Amber : Muted);
            if (i % 2 == 0)
            {
                Vector2 labelPos = new Vector2(Mathf.Cos(theta), Mathf.Sin(theta)) * 188f + new Vector2(0f, -60f);
                MakeText("RpmLabel_" + i, gaugeCard, i.ToString(), 21f,
                         labelPos, new Vector2(40f, 27f), Muted);
            }
        }
        MakeRect("NeedlePin", gaugeCard, new Vector2(0f, -60f), new Vector2(19f, 19f), White);
        TMP_Text rpmValue = MakeText("RPM_Value", gaugeCard, "900", 53f,
                        new Vector2(0f, -103f), new Vector2(300f, 60f), White);
        MakeText("RPM_Units", gaugeCard, "REV / MIN   (DEMO)", 17f,
                        new Vector2(0f, -139f), new Vector2(360f, 31f), Muted);

        RectTransform pedalsCard = MakeRect("Pedals", rt, new Vector2(260f, -29f),
                                            new Vector2(411f, 306f), Card);
        MakeText("PedalsTitle", pedalsCard, "PEDAL INPUT", 26f,
                 new Vector2(0f, 117f), new Vector2(370f, 44f), Muted);
        MakeText("ThrottleLabel", pedalsCard, "THROTTLE  |  RIGHT TRIGGER", 22f,
                 new Vector2(0f, 68f), new Vector2(370f, 38f), Green);
        RectTransform throttleBG = MakeRect("ThrottleTrack", pedalsCard, new Vector2(0f, 27f),
                                             new Vector2(274f, 20f), Track);
        RectTransform throttleFill = MakeFill("ThrottleFill", throttleBG, Green);
        TMP_Text throttleValue = MakeText("ThrottleValue", pedalsCard, "0%", 31f,
                                        new Vector2(0f, -8f), new Vector2(240f, 40f), White);
        MakeText("BrakeLabel", pedalsCard, "BRAKE  |  LEFT TRIGGER", 22f,
                 new Vector2(0f, -57f), new Vector2(370f, 36f), Amber);
        RectTransform brakeBG = MakeRect("BrakeTrack", pedalsCard, new Vector2(0f, -97f),
                                        new Vector2(274f, 20f), Track);
        RectTransform brakeFill = MakeFill("BrakeFill", brakeBG, Amber);
        TMP_Text brakeValue = MakeText("BrakeValue", pedalsCard, "0%", 31f,
                                     new Vector2(0f, -128f), new Vector2(240f, 40f), White);

        MotorsportCockpitDashboard script = Undo.AddComponent<MotorsportCockpitDashboard>(go);
        SerializedObject so = new SerializedObject(script);
        Assign(so, "rpmNeedle", needle);
        Assign(so, "rpmValue", rpmValue);
        Assign(so, "throttlePercent", throttleValue);
        Assign(so, "brakePercent", brakeValue);
        Assign(so, "throttleFill", throttleFill);
        Assign(so, "brakeFill", brakeFill);
        so.ApplyModifiedProperties();
        script.SetReadings(0f, 0f, 900f, 900f, 8000f);
        return script;
    }

    private static GameObject BuildEnterPrompt(Transform root)
    {
        GameObject go = new GameObject("EnterCarPrompt", typeof(RectTransform), typeof(Canvas),
                                       typeof(CanvasScaler), typeof(Image));
        Undo.RegisterCreatedObjectUndo(go, "Create Enter Car Prompt");
        Undo.SetTransformParent(go.transform, root, "Parent Enter Prompt");
        RectTransform rt = go.GetComponent<RectTransform>();
        // Reference layout supplied by the Motorsport scene screenshots.
        rt.localPosition = new Vector3(-1.6f, 1f, -1f);
        // MK4 front is local -Z. The prompt faces visitors looking from the nose.
        rt.localRotation = Quaternion.Euler(0f, -180f, 0f);
        rt.localScale = Vector3.one * 0.0012f;
        rt.sizeDelta = new Vector2(390f, 98f);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.GetComponent<Image>().color = Background;
        MakeText("PromptText", rt, "RIGHT TRIGGER  =  THROTTLE\nLEFT TRIGGER  =  BRAKE", 24f,
                 new Vector2(0f, 0f), new Vector2(368f, 88f), White);
        return go;
    }

    /// <summary>
    /// Updates content without changing the existing UI positions in the Scene.
    /// The prompt keeps its historical name for compatibility with saved references.
    /// </summary>
    private static void UpdatePromptForSeatedMode(Transform prompt)
    {
        TMP_Text text = prompt.GetComponentInChildren<TMP_Text>(true);
        if (text == null) return;
        Undo.RecordObject(text, "Update Motorsport seated controls labels");
        text.text = "RIGHT TRIGGER  =  THROTTLE\nLEFT TRIGGER  =  BRAKE";
        text.fontSize = 24f;
        text.enableAutoSizing = true;
        text.fontSizeMin = 17f;
        text.fontSizeMax = 24f;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        EditorUtility.SetDirty(text);
    }

    private static RectTransform MakeFill(string name, RectTransform bg, Color color)
    {
        RectTransform fill = MakeRect(name, bg, Vector2.zero, new Vector2(0f, 20f), color);
        fill.anchorMin = new Vector2(0f, 0.5f);
        fill.anchorMax = new Vector2(0f, 0.5f);
        fill.pivot = new Vector2(0f, 0.5f);
        fill.anchoredPosition = new Vector2(-137f, 0f);
        return fill;
    }

    private static RectTransform MakeRect(string name, Transform parent, Vector2 position,
                                           Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        Undo.RegisterCreatedObjectUndo(go, "Create Cockpit UI " + name);
        Undo.SetTransformParent(go.transform, parent, "Parent Cockpit UI " + name);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        rt.localRotation = Quaternion.identity;
        rt.localScale = Vector3.one;
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return rt;
    }

    private static TMP_Text MakeText(string name, Transform parent, string text, float fontSize,
                                     Vector2 position, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        Undo.RegisterCreatedObjectUndo(go, "Create Cockpit Text " + name);
        Undo.SetTransformParent(go.transform, parent, "Parent Cockpit Text " + name);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        TMP_Text tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.raycastTarget = false;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = fontSize * 0.72f;
        tmp.fontSizeMax = fontSize;
        return tmp;
    }

    private static GameObject MakeGameObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        Undo.SetTransformParent(go.transform, parent, "Parent " + name);
        return go;
    }

    private static void Assign(SerializedObject so, string field, UnityEngine.Object value)
    {
        SerializedProperty p = so.FindProperty(field);
        if (p != null) p.objectReferenceValue = value;
    }

    private static Color Html(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }
}
#endif
