using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Set Up Vent Scene.
/// Creates Assets/Scenes/VentScene.unity (a camera plus a VentPassage placeholder) and adds it to the build after the Garage.
/// The vents in the Boiler Room (VentCover) and the Garage (VentExit) pass through it on their way to the other room:
/// their "Via Scene" is VentScene by default, so no scene changes are needed there.
/// Runs by itself the first time Unity compiles it. Safe to run again (won't overwrite an existing VentScene).
/// </summary>
[InitializeOnLoad]
public static class VigilVentSceneSetup
{
    private const string VentPath = "Assets/Scenes/VentScene.unity";
    private const string AfterPath = "Assets/Scenes/Garage.unity";

    static VigilVentSceneSetup()
    {
        string flag = "Vigil.VentScene.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Set Up Vent Scene")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        Build();
    }

    private static void Build()
    {
        if (!File.Exists(VentPath))
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

            GameObject camObject = new GameObject("Main Camera");
            camObject.tag = "MainCamera";
            Camera cam = camObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            camObject.AddComponent<AudioListener>();
            SceneManager.MoveGameObjectToScene(camObject, scene);

            GameObject passage = new GameObject("Vent passage");
            passage.AddComponent<VentPassage>();
            SceneManager.MoveGameObjectToScene(passage, scene);

            EditorSceneManager.SaveScene(scene, VentPath);
            EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.Refresh();
        }

        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == VentPath))
        {
            int at = list.FindIndex(s => s.path == AfterPath);
            var entry = new EditorBuildSettingsScene(VentPath, true);
            if (at < 0) list.Add(entry); else list.Insert(at + 1, entry);
            EditorBuildSettings.scenes = list.ToArray();
        }
        Debug.Log("Vigil VentScene created and added to the build; both vents now pass through it.");
    }
}
