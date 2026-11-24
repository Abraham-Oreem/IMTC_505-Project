using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public static class CampusTutorialBuilder
{
    const string Base = "Assets/_GameData/Lucas/Tutorial";
    [MenuItem("Tools/Tutorial/Create Tutorial System Prefab")]
    public static void Build() {
        var board = AssetDatabase.LoadAssetAtPath<GameObject>(Base+"/Prefabs/WelcomeBoard.prefab");
        if (!board) { Debug.LogError("Create WelcomeBoard.prefab first using Tools > Tutorial > Create Welcome Board Prefab."); return; }
        var root = new GameObject("TutorialSystem");
        try {
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(board);
            instance.transform.SetParent(root.transform,false);
            var tutorial=root.AddComponent<CampusTutorial>(); tutorial.welcomeBoard=instance;
            foreach (var b in instance.GetComponentsInChildren<Button>(true)) if(b.name=="StartTutorialButton") tutorial.startButton=b;
            if (!tutorial.startButton) { Debug.LogError("Cannot find the StartTutorialButton UI Button in WelcomeBoard."); return; }
            // Unity may combine all OBJ groups into one mesh. Use the editable UI button instead.
            var rect = tutorial.startButton.GetComponent<RectTransform>();
            if (!rect) { Debug.LogError("StartTutorialButton has no RectTransform."); return; }
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var hit = new GameObject("StartButtonHitbox");
            hit.transform.SetParent(root.transform, false);
            hit.transform.SetPositionAndRotation((corners[0]+corners[2])*0.5f, rect.rotation);
            var collider = hit.AddComponent<BoxCollider>();
            collider.size = new Vector3(Vector3.Distance(corners[0],corners[3])+.02f,
                Vector3.Distance(corners[0],corners[1])+.02f, .12f);
            tutorial.startHitbox=collider;
            string folder=Base+"/Prefabs";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Base,"Prefabs");
            string path=folder+"/TutorialSystem.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) && !EditorUtility.DisplayDialog("Replace Tutorial System?","Regenerating replaces the prefab asset. Continue?","Replace","Cancel")) return;
            PrefabUtility.SaveAsPrefabAsset(root,path); AssetDatabase.SaveAssets(); Selection.activeObject=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Debug.Log("Created "+path+". Drag into the scene and optionally assign Target Anchor on a teleportable floor.");
        } finally { Object.DestroyImmediate(root); }
    }
}
