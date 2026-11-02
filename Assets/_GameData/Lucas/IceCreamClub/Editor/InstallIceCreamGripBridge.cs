#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>Upgrade the already-installed v1 ice cream interaction objects. Does not rebuild the booth.</summary>
public static class InstallIceCreamGripBridge
{
    [MenuItem("Tools/Ice Cream Club/Enable Team Grip Controls on Selected Booth")]
    private static void Install()
    {
        GameObject root = Selection.activeGameObject;
        if (root == null || EditorUtility.IsPersistent(root))
        {
            EditorUtility.DisplayDialog("Ice Cream Club", "Select the IceCreamClub_ArcBooth_v4 instance in Hierarchy, not a Project asset.", "OK");
            return;
        }

        IceCreamGameplay gameplay = root.GetComponent<IceCreamGameplay>();
        IceCreamInteractionItem[] items = root.GetComponentsInChildren<IceCreamInteractionItem>(true);
        if (gameplay == null || items.Length < 10)
        {
            EditorUtility.DisplayDialog("Ice Cream Club", "v1 interactions are not installed on this Booth. First run: Tools > Ice Cream Club > Setup Interactions on Selected Booth (Preserve Positions), then run this command.", "OK");
            return;
        }

        IceCreamGripBridge bridge = root.GetComponent<IceCreamGripBridge>();
        if (bridge == null) bridge = Undo.AddComponent<IceCreamGripBridge>(root);
        int count = 0;
        foreach (var item in items)
        {
            if (item.role == IceCreamInteractionItem.Role.FlavorTub) continue;
            XRGrabInteractable grab = item.GetComponent<XRGrabInteractable>();
            if (grab != null && grab.enabled)
            {
                Undo.RecordObject(grab, "Use team Grip controls instead of XRI grab");
                grab.enabled = false;
                EditorUtility.SetDirty(grab);
            }
            count++;
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[IceCreamGrip] Team Grip bridge installed on " + root.name + ", " + count + " items. All positions preserved.", root);
        EditorUtility.DisplayDialog("Ice Cream Club", "Grip bridge installed on " + count + " objects. Nothing was moved. Save the scene with Ctrl+S. Test on Quest 2.", "OK");
    }
}
#endif
