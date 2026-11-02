#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Upgrade the existing *scene instance*; do not rebuild the model or overwrite user positions.
/// Sets up scoop HEAD and HANDLE markers and saves three-second restock behavior.
/// </summary>
public static class UpgradeIceCreamInteractionsV3
{
    [MenuItem("Tools/Ice Cream Club/UPGRADE Current Booth - Scoop Tip + Restock v3")]
    public static void Upgrade()
    {
        Scene scene = SceneManager.GetActiveScene();
        IceCreamGameplay gameplay = null;
        int highest = 0;
        foreach (var candidate in Object.FindObjectsByType<IceCreamGameplay>(
            FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (candidate.gameObject.scene != scene) continue;
            int total = candidate.GetComponentsInChildren<IceCreamInteractionItem>(true).Length;
            if (total > highest) { highest = total; gameplay = candidate; }
        }
        if (gameplay == null || highest < 10)
        {
            EditorUtility.DisplayDialog("Ice Cream v3", "Open the IceCream.unity scene with the installed IceCreamGameplay booth, then retry.", "OK");
            return;
        }
        Undo.SetCurrentGroupName("Upgrade Ice Cream Interactions v3 (Preserve Positions)");
        int group = Undo.GetCurrentGroup();

        var bridge = gameplay.GetComponent<IceCreamGripBridge>();
        if (bridge == null) bridge = Undo.AddComponent<IceCreamGripBridge>(gameplay.gameObject);
        Undo.RecordObject(bridge, "Smaller direct touch range");
        bridge.enabled = true;
        bridge.grabReachMeters = 0.035f;
        EditorUtility.SetDirty(bridge);

        Undo.RecordObject(gameplay, "Tune scoop tip contact");
        gameplay.touchDistance = 0.075f;
        gameplay.flavorContactRadius = 0.145f;
        EditorUtility.SetDirty(gameplay);

        int updated = 0;
        int anchors = 0;
        foreach (var item in gameplay.GetComponentsInChildren<IceCreamInteractionItem>(true))
        {
            if (item.role == IceCreamInteractionItem.Role.FlavorTub) continue;
            IceCreamRestockable restock = item.GetComponent<IceCreamRestockable>();
            if (restock == null) restock = Undo.AddComponent<IceCreamRestockable>(item.gameObject);
            Undo.RecordObject(restock, "Set restock time");
            restock.despawnDelay = 3f;
            restock.ignoreBoothCountersWhenDropped = true;
            EditorUtility.SetDirty(restock);

            var xrGrab = item.GetComponent<XRGrabInteractable>();
            if (xrGrab != null && xrGrab.enabled)
            {
                Undo.RecordObject(xrGrab, "Disable conflicting XRI grab");
                xrGrab.enabled = false;
            }
            if (item.role == IceCreamInteractionItem.Role.Scoop)
            {
                // ScoopTool.obj: bowl is at -X ≈ -0.17, handle tip at +X ≈ +0.22.
                // This changes locator CHILDREN ONLY. The model's Transform is untouched.
                Transform bowl = Marker(item.transform, "IceCream_ScoopTip", new Vector3(-0.17f, 0.085f, 0));
                Marker(item.transform, "IceCream_GripAnchor", new Vector3(+0.22f, 0.05f, 0));
                Undo.RecordObject(item, "Use scoop head locator");
                item.interactionPoint = bowl;
                EditorUtility.SetDirty(item);
                anchors++;
            }
            updated++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = gameplay.gameObject;
        string message = "Updated active scene booth: " + gameplay.gameObject.name + "\n" +
            "Direct touch range: 0.035 m\n" +
            "Restock delay: 3.0 s\n" +
            "Configured scoop tip and handle anchors: " + anchors + "\n" +
            "Updated interactive props: " + updated + "\n\n" +
            "Existing model positions, rotations and scales were NOT changed.\n" +
            "Save the scene with Ctrl+S and rebuild the Quest APK.";
        Debug.Log("[IceCream v3 Upgrade] " + message, gameplay);
        EditorUtility.DisplayDialog("Ice Cream interactions v3", message, "OK");
    }

    private static Transform Marker(Transform parent, string name, Vector3 localPosition)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing; // respect manual edits when the script is rerun
        GameObject marker = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(marker, "Add Ice Cream interaction marker");
        marker.transform.SetParent(parent, false);
        marker.transform.localPosition = localPosition;
        marker.transform.localRotation = Quaternion.identity;
        return marker.transform;
    }
}
#endif
