using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Set Up Garage Timer.
/// Adds "Game Controller (7 min timer)" to the Garage: the shared run clock (GameController), carrying on from the
/// Boiler Room. It turns red under 1:00, and at 0:00 shows "Out of time" and restarts the run.
/// Walking out the garage door to the ending stops it.
/// Runs by itself the first time Unity compiles it. Safe to run again. The Garage is saved for you.
/// </summary>
[InitializeOnLoad]
public static class VigilGarageTimerSetup
{
    private const string GaragePath = "Assets/Scenes/Garage.unity";
    private const string ObjectName = "Game Controller (7 min timer)";
    private const float WarningSeconds = 60f;

    static VigilGarageTimerSetup()
    {
        string flag = "Vigil.GarageTimer.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            Scene active = SceneManager.GetActiveScene();
            if (active.path == GaragePath && active.isDirty)
                return;   // wait until the Garage is saved, so we don't save over unsaved work
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Set Up Garage Timer")]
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
        Scene garage = SceneManager.GetSceneByPath(GaragePath);
        bool openedHere = false;
        if (!garage.IsValid() || !garage.isLoaded)
        {
            garage = EditorSceneManager.OpenScene(GaragePath, OpenSceneMode.Additive);
            openedHere = true;
        }

        GameController game = null;
        foreach (GameObject root in garage.GetRootGameObjects())
        {
            game = root.GetComponentInChildren<GameController>(true);
            if (game != null)
                break;
        }
        if (game == null)
        {
            GameObject go = new GameObject(ObjectName);
            SceneManager.MoveGameObjectToScene(go, garage);
            game = go.AddComponent<GameController>();
        }

        var so = new SerializedObject(game);
        so.FindProperty("warningTime").floatValue = WarningSeconds;
        so.FindProperty("restartOnTimeUp").boolValue = true;
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(garage);
        EditorSceneManager.SaveScene(garage);
        if (openedHere)
            EditorSceneManager.CloseScene(garage, true);
        Debug.Log("Vigil garage timer added: the shared run clock, same as the Boiler Room.");
    }
}
