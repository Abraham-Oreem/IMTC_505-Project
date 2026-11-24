using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

public static class CampusMenuBuilder
{
    const string Folder="Assets/_GameData/Lucas/CampusMenu/Prefabs";
    const string Path=Folder+"/CampusMenu.prefab";
    [MenuItem("Tools/Campus Menu/Create Menu Prefab")]
    public static void CreatePrefab() {
        if(AssetDatabase.LoadAssetAtPath<GameObject>(Path)) {
            Selection.activeObject=AssetDatabase.LoadAssetAtPath<GameObject>(Path);
            Debug.Log("[Campus Menu] Prefab already exists. Kept existing settings: "+Path); return;
        }
        if(!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_GameData/Lucas/CampusMenu","Prefabs");
        var go=new GameObject("CampusMenu");
        try {
            go.AddComponent<CampusClubNavigation>(); var menu=go.AddComponent<CampusMenu>(); Prepare(menu);
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,Path);
            Selection.activeObject=prefab; AssetDatabase.SaveAssets();
            Debug.Log("[Campus Menu] Created "+Path);
        } finally { UnityEngine.Object.DestroyImmediate(go); }
    }
    [MenuItem("Tools/Campus Menu/Add Menu To Current Scene")]
    public static void AddToScene() {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var existing=UnityEngine.Object.FindFirstObjectByType<CampusMenu>(FindObjectsInactive.Include);
        if(existing) { UpgradeEditable(); Selection.activeGameObject=existing.gameObject; Debug.Log("[Campus Menu] Existing scene menu selected.",existing); return; }
        CreatePrefab(); UpgradePrefab(); var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Path); if(!prefab) return;
        var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
        Undo.RegisterCreatedObjectUndo(go,"Add Campus Menu");
        // Scene references are instance overrides, not stored on the asset.
        var menu=go.GetComponent<CampusMenu>();
        var detected=new List<ClubBase>(); var ids=new HashSet<ClubID>();
        foreach(var club in UnityEngine.Object.FindObjectsByType<ClubBase>(FindObjectsInactive.Exclude,FindObjectsSortMode.None)) {
            if(club.Data!=null && ids.Add(club.Data.id)) detected.Add(club);
        }
        detected.Sort((a,b)=>((int)a.Data.id).CompareTo((int)b.Data.id));
        // Only auto-select the roster when the actual scene has exactly five distinct ClubData IDs.
        if(detected.Count==5) {
            Undo.RecordObject(menu,"Configure club roster");
            menu.clubs=new CampusMenu.ClubEntry[5];
            for(int i=0;i<5;i++) menu.clubs[i]=new CampusMenu.ClubEntry { configured=true,id=detected[i].Data.id,displayName=detected[i].Data.title };
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
        }
        FillLogos(menu); menu.ApplyPreviewLogos(); RecordPreview(menu); PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
        Selection.activeGameObject=go; EditorSceneManager.MarkSceneDirty(go.scene);
        Debug.Log("[Campus Menu] Added. Detected "+detected.Count+" distinct active ClubData IDs. Configure the five Club entries and arrival anchors in Inspector.",go);
    }
    static void FillLogos(CampusMenu menu) {
        if(menu.clubs==null) return;
        var data=new Dictionary<ClubID,ClubData>();
        foreach(var guid in AssetDatabase.FindAssets("t:ClubData")) {
            var asset=AssetDatabase.LoadAssetAtPath<ClubData>(AssetDatabase.GUIDToAssetPath(guid));
            if(asset&&asset.logo&&!data.ContainsKey(asset.id)) data.Add(asset.id,asset);
        }
        foreach(var club in UnityEngine.Object.FindObjectsByType<ClubBase>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            if(club.Data&&club.Data.logo) data[club.Data.id]=club.Data;
        foreach(var entry in menu.clubs) {
            if(entry==null||!entry.configured) continue;
            if(entry.id==ClubID.IceCream) {
                const string icePath="Assets/_GameData/Lucas/IceCreamClub/Images/Icecream Club Sundae Sticker.png";
                Sprite ice=AssetDatabase.LoadAssetAtPath<Sprite>(icePath);
                if(!ice) foreach(var assetObject in AssetDatabase.LoadAllAssetsAtPath(icePath)) if(assetObject is Sprite sprite) { ice=sprite; break; }
                if(ice) entry.logo=ice;
                else { if(data.TryGetValue(ClubID.Motorsport,out var motorsport)&&entry.logo==motorsport.logo) entry.logo=null; Debug.LogWarning("[Campus Menu] Ice Cream sprite not found at "+icePath+". Assign its correct sprite in Clubs.",menu); }
                continue;
            }
            if(entry.logo) continue;
            if(data.TryGetValue(entry.id,out var asset)) entry.logo=asset.logo;
            else if(entry.id.ToString()=="Fraternity") entry.logo=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_GameData/Abraham/Sprites/FraternityLogo.png");
        }
    }
    static void RecordPreview(CampusMenu menu) {
        if(!menu.EditablePanel) return;
        foreach(var tr in menu.EditablePanel.GetComponentsInChildren<Transform>(true)) {
            if(tr.name=="Logo" || tr.name=="Logo placeholder" || tr.name=="Label") {
                PrefabUtility.RecordPrefabInstancePropertyModifications(tr.gameObject);
                foreach(var c in tr.GetComponents<Component>()) if(c) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            }
        }
    }
    static void Prepare(CampusMenu menu) {
        if(Mathf.Approximately(menu.canvasScale,.00105f)) menu.canvasScale=.0015f;
        if(Mathf.Approximately(menu.menuDistance,1.35f)) menu.menuDistance=1.45f;
        if(Mathf.Approximately(menu.fadeInSeconds,.55f)) menu.fadeInSeconds=.9f;
        if(!menu.font) menu.font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_GameData/Abraham/Fonts/NunitoSans-Bold SDF.asset");
        var sprite=AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_GameData/Abraham/Sprites/ClubUI/UI_Rounded.png");
        FillLogos(menu); menu.CreateEditableUI(sprite); menu.ApplyPreviewLogos();
        EditorUtility.SetDirty(menu);
    }
    static void UpgradePrefab() {
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Path); if(!asset) return;
        var go=PrefabUtility.LoadPrefabContents(Path);
        try { var menu=go.GetComponent<CampusMenu>(); Prepare(menu); PrefabUtility.SaveAsPrefabAsset(go,Path); }
        finally { PrefabUtility.UnloadPrefabContents(go); }
        AssetDatabase.SaveAssets();
    }
    [MenuItem("Tools/Campus Menu/Upgrade Editable Menu")]
    public static void UpgradeEditable() {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        if(!AssetDatabase.LoadAssetAtPath<GameObject>(Path)) CreatePrefab();
        UpgradePrefab();
        foreach(var menu in UnityEngine.Object.FindObjectsByType<CampusMenu>(FindObjectsInactive.Include,FindObjectsSortMode.None)) {
            Undo.RecordObject(menu,"Upgrade Campus Menu");
            bool hadPanel=menu.EditablePanel!=null;
            Prepare(menu); RecordPreview(menu);
            if(!hadPanel&&menu.EditablePanel) Undo.RegisterCreatedObjectUndo(menu.EditablePanel,"Create editable menu UI");
            PrefabUtility.RecordPrefabInstancePropertyModifications(menu);
            EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
            Selection.activeGameObject=menu.gameObject;
        }
        Debug.Log("[Campus Menu] Editable UI ready. Existing club entries and arrival anchors preserved. Save the scene.");
    }
    [MenuItem("Tools/Campus Menu/Refresh Club Logos")]
    public static void RefreshLogos() {
        var menu=Selection.activeGameObject?Selection.activeGameObject.GetComponent<CampusMenu>():null;
        if(!menu) {Debug.LogWarning("Select CampusMenu first.");return;}
        Undo.RecordObject(menu,"Refresh club logos"); FillLogos(menu); menu.ApplyPreviewLogos(); RecordPreview(menu);
        PrefabUtility.RecordPrefabInstancePropertyModifications(menu); EditorUtility.SetDirty(menu);
        if(menu.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
    }
    [MenuItem("Tools/Campus Menu/Create Five Arrival Anchors")]
    public static void CreateAnchors() {
        if(EditorApplication.isPlayingOrWillChangePlaymode) return;
        var menu=Selection.activeGameObject?Selection.activeGameObject.GetComponent<CampusMenu>():null;
        if(!menu || !menu.gameObject.scene.IsValid()) { Debug.LogWarning("Select the CampusMenu scene instance first."); return; }
        Undo.RecordObject(menu,"Assign arrival anchors");
        var root=new GameObject("CampusMenu_ArrivalAnchors"); Undo.RegisterCreatedObjectUndo(root,"Create arrival anchors");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,menu.gameObject.scene);
        for(int i=0;i<menu.clubs.Length;i++) {
            var entry=menu.clubs[i]; if(entry==null||entry.arrivalAnchor) continue;
            var anchor=new GameObject("Arrival_"+(i+1)+"_"+(entry.configured?entry.id.ToString():"Unconfigured"));
            Undo.RegisterCreatedObjectUndo(anchor,"Create club arrival anchor"); anchor.transform.SetParent(root.transform,false);
            // Deliberately do not infer safe teleport destinations from club collider positions.
            anchor.transform.position=menu.transform.position+Vector3.right*(i+1);
            entry.arrivalAnchor=anchor.transform;
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(menu); EditorSceneManager.MarkSceneDirty(menu.gameObject.scene);
        Selection.activeGameObject=root;
        Debug.LogWarning("[Campus Menu] Anchors are placeholders. Move each onto safe teleportable ground near its club before playing.",root);
    }
}
