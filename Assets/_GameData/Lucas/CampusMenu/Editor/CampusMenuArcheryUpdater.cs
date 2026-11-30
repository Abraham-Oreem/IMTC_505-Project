using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// Updates only the fifth club entry and its existing UI row.
public static class CampusMenuArcheryUpdater
{
    private const string DataPath = "Assets/_GameData/Abraham/Scripts/Scriptables/ArcheryClub.asset";
    private const string Command = "Tools/Campus Menu/Configure Archery Club";

    [MenuItem(Command, true)]
    private static bool CanConfigure()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode &&
               Selection.activeGameObject != null &&
               Selection.activeGameObject.GetComponent<CampusMenu>() != null &&
               !EditorUtility.IsPersistent(Selection.activeGameObject);
    }

    [MenuItem(Command)]
    private static void Configure()
    {
        if (!CanConfigure()) return;
        var menu = Selection.activeGameObject.GetComponent<CampusMenu>();
        var data = AssetDatabase.LoadAssetAtPath<ClubData>(DataPath);
        if (!data || data.id != ClubID.Archery || !data.logo)
        {
            Debug.LogError("[Campus Menu] Archery ClubData or logo is missing: " + DataPath, menu);
            return;
        }
        if (menu.clubs == null || menu.clubs.Length != 5 || menu.clubs[4] == null)
        {
            Debug.LogError("[Campus Menu] Expected five existing club entries. No changes made.", menu);
            return;
        }
        for (int i = 0; i < 4; i++)
        {
            var other = menu.clubs[i];
            if (other != null && other.configured && other.id == ClubID.Archery)
            {
                Debug.LogError("[Campus Menu] Archery is already configured in another slot. No changes made.", menu);
                return;
            }
        }
        var entry = menu.clubs[4];
        if (entry.configured && entry.id != ClubID.Archery)
        {
            Debug.LogError("[Campus Menu] Fifth slot already contains a different configured club. No changes made.", menu);
            return;
        }
        if (!entry.arrivalAnchor)
        {
            Debug.LogError("[Campus Menu] Fifth arrival anchor is missing. Assign your existing anchor first. No changes made.", menu);
            return;
        }
        var row = menu.EditablePanel ? menu.EditablePanel.transform.Find("Overview/Club 5") : null;
        var labelTransform = row ? row.Find("Label") : null;
        var logoTransform = row ? row.Find("Logo") : null;
        var placeholder = row ? row.Find("Logo placeholder") : null;
        var label = labelTransform ? labelTransform.GetComponent<TMP_Text>() : null;
        var logo = logoTransform ? logoTransform.GetComponent<Image>() : null;
        if (!label || !logo || !placeholder)
        {
            Debug.LogError("[Campus Menu] Existing fifth UI row is incomplete. No changes made.", menu);
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Configure Archery Club");
        Undo.RecordObjects(new Object[] { menu, label, logo, placeholder.gameObject }, "Configure Archery Club");
        entry.configured = true;
        entry.id = data.id;
        entry.displayName = data.title;
        entry.logo = data.logo;
        // Preserve the arrivalAnchor reference and its entire Transform.
        label.text = entry.displayName;
        logo.sprite = entry.logo;
        logo.enabled = true;
        placeholder.gameObject.SetActive(false);

        foreach (var changed in new Object[] { menu, label, logo, placeholder.gameObject })
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
            EditorUtility.SetDirty(changed);
        }
        EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        Undo.CollapseUndoOperations(group);
        Debug.Log("[Campus Menu] Fifth slot configured: " + entry.displayName + ". Existing arrival anchor preserved: " + entry.arrivalAnchor.name, menu);
    }
}
