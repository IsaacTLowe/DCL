using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Set Up Garage Ending Exit.
/// Walking out of the garage through the open garage door loads EndingScene1.
///  - Creates Assets/Scenes/EndingScene1.unity (a dark placeholder: just a camera and a light) if it doesn't exist,
///    and adds it to the build list.
///  - Adds "Ending exit (driveway)" to the Garage: a GarageExitTrigger box over the driveway, just outside the door.
/// The first time Unity compiles this with the Garage scene open, it runs by itself. Safe to run again.
/// Save the Garage scene afterwards.
/// </summary>
[InitializeOnLoad]
public static class VigilGarageEndingSetup
{
    private const string GaragePath = "Assets/Scenes/Garage.unity";
    private const string EndingPath = "Assets/Scenes/EndingScene1.unity";
    private const string EndingName = "EndingScene1";
    private const string TriggerName = "Ending exit (driveway)";

    // The door opening is x -3..3 in the front wall at z 4.6; the yard's invisible walls run to x ±11, z 14.2.
    // The box starts about a meter past the door so stepping onto the driveway (not just reaching the door) ends it.
    private static readonly Vector3 TriggerCenter = new Vector3(0f, 1.5f, 10f);
    private static readonly Vector3 TriggerSize = new Vector3(22f, 5f, 8.6f);

    static VigilGarageEndingSetup()
    {
        string flag = "Vigil.GarageEnding.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (SceneManager.GetActiveScene().path != GaragePath)
                return;
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Set Up Garage Ending Exit")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        if (SceneManager.GetActiveScene().path != GaragePath)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Open the Garage scene first.", "OK");
            return;
        }
        Build();
    }

    private static void Build()
    {
        CreateEndingScene();
        AddToBuild();

        Scene garage = SceneManager.GetSceneByPath(GaragePath);
        GameObject trigger = GameObject.Find(TriggerName);
        if (trigger == null)
        {
            trigger = new GameObject(TriggerName);
            Undo.RegisterCreatedObjectUndo(trigger, "Create ending exit");
        }
        trigger.transform.position = TriggerCenter;
        GarageExitTrigger exit = trigger.GetComponent<GarageExitTrigger>();
        if (exit == null)
            exit = Undo.AddComponent<GarageExitTrigger>(trigger);
        SerializedObject so = new SerializedObject(exit);
        so.FindProperty("sceneToLoad").stringValue = EndingName;
        so.FindProperty("size").vector3Value = TriggerSize;
        so.FindProperty("garageDoor").objectReferenceValue = Object.FindAnyObjectByType<GarageDoor>();
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(garage);
        Debug.Log($"Garage ending exit set up: walking out the open garage door loads {EndingName}. Save the Garage scene (Ctrl+S).", trigger);
    }

    private static void CreateEndingScene()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EndingPath) != null)
            return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        GameObject camObject = new GameObject("Main Camera");
        camObject.tag = "MainCamera";
        Camera cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camObject.AddComponent<AudioListener>();
        camObject.transform.position = new Vector3(0f, 1.6f, -5f);
        SceneManager.MoveGameObjectToScene(camObject, scene);

        GameObject lightObject = new GameObject("Moonlight");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 0.3f;
        light.color = new Color(0.6f, 0.7f, 1f);
        lightObject.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
        SceneManager.MoveGameObjectToScene(lightObject, scene);

        GameObject note = new GameObject("README - placeholder ending");
        SceneManager.MoveGameObjectToScene(note, scene);

        EditorSceneManager.SaveScene(scene, EndingPath);
        EditorSceneManager.CloseScene(scene, true);
    }

    private static void AddToBuild()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == EndingPath))
            return;
        int garage = scenes.FindIndex(s => s.path == GaragePath);
        scenes.Insert(garage >= 0 ? garage + 1 : scenes.Count, new EditorBuildSettingsScene(EndingPath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
