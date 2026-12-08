using UnityEditor;
using UnityEngine;

public static class MotorsportMusicSetup
{
    private const string ClipPath = "Assets/_GameData/Lucas/Motorsport/Audio/background_music.mp3";
    private const string PrefabPath = "Assets/_GameData/Lucas/Motorsport/frefab/MotorsportBooth.prefab";

    [MenuItem("Tools/Motorsport/Assign Background Music")]
    private static void Assign()
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (clip == null)
        {
            Debug.LogError("Motorsport: audio file not found at " + ClipPath);
            return;
        }
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            MotorsportClub club = root.GetComponent<MotorsportClub>();
            if (club == null) { Debug.LogError("MotorsportClub missing on prefab root."); return; }
            var obj = new SerializedObject(club);
            obj.FindProperty("backgroundMusic").objectReferenceValue = clip;
            obj.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log("Motorsport background music assigned: " + ClipPath);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}
