using UnityEditor;
using UnityEngine;

public static class MotorsportEditableButtonsSetup
{
    private const string PrefabPath = "Assets/_GameData/Lucas/Motorsport/frefab/MotorsportBooth.prefab";
    private const string MaterialPath = "Assets/_GameData/Lucas/Motorsport/Materials/Motorsport_ExhibitButton.mat";

    [MenuItem("Tools/Motorsport/Create Editable Buttons")]
    private static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Motorsport: exit Play Mode before converting the prefab.");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Debug.LogError("Motorsport: prefab not found at " + PrefabPath);
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            MotorsportExhibitControls controls = root.GetComponent<MotorsportExhibitControls>();
            if (controls == null)
            {
                Debug.LogError("Motorsport: Exhibit Controls component missing. Install the previous upgrade first.");
                return;
            }
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = controls.CreateEditableButtonMaterial();
                if (material == null)
                {
                    Debug.LogError("Motorsport: no suitable button material or shader found.");
                    return;
                }
                material.name = "Motorsport_ExhibitButton";
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            if (!controls.SetupEditableButtons(material))
            {
                Debug.LogError("Motorsport: existing button hierarchy is incomplete. No prefab changes saved.");
                return;
            }
            EditorUtility.SetDirty(controls);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool success);
            if (!success)
            {
                Debug.LogError("Motorsport: could not save editable buttons.");
                return;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Motorsport: editable buttons saved to MotorsportBooth.prefab. Expand Motorsport Exhibit Buttons to edit transforms and labels.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }
}
