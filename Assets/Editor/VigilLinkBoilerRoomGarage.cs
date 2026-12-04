using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Link Boiler Room and Garage.
/// Lets the player go back and forth through the vents:
///  - Boiler Room's crawl vent now loads the Garage (not the old Vent cutscene) and the player comes out
///    by the Garage wall vent. Once its cover is off, it stays off when they come back.
///  - The Garage wall vent loads the Boiler Room and the player comes out under the crawl vent.
///  - Adds a SpawnPoint in each room for that, puts the Garage in the build, and takes the Vent cutscene
///    scene out of the build and moves it to the Recycle Bin.
/// The Boiler Room is opened in the background, changed and saved; the Garage (open) is left for you to save.
/// The first time Unity compiles this with the Garage scene open, it runs by itself. Safe to run again.
/// </summary>
[InitializeOnLoad]
public static class VigilLinkBoilerRoomGarage
{
    private const string GaragePath = "Assets/Scenes/Garage.unity";
    private const string BoilerPath = "Assets/Scenes/BoilerRoom.unity";
    private const string VentScenePath = "Assets/Scenes/Vent.unity";

    private const string GarageArrival = "GarageVent";
    private const string BoilerArrival = "BoilerRoomVent";
    private const string BoilerVentRemember = "BoilerRoom.VentCoverOff";

    private const string GarageSpawnName = "Arrive from Boiler Room (vent)";
    private const string BoilerSpawnName = "Arrive from Garage (vent)";
    private const float BoilerSpawnOutFromWall = 1.6f;

    static VigilLinkBoilerRoomGarage()
    {
        string flag = "Vigil.LinkBoilerGarage.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (SceneManager.GetActiveScene().path != GaragePath)
                return;
            EditorPrefs.SetBool(flag, true);
            Link();
        };
    }

    [MenuItem("Vigil/Link Boiler Room and Garage")]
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
        Link();
    }

    private static void Link()
    {
        var log = new System.Text.StringBuilder("Linked Boiler Room and Garage:\n");
        FixBuildList(log);
        if (!SetUpBoilerRoom(log))
            return;
        SetUpGarage(log);
        RemoveVentScene(log);
        Debug.Log(log + "Save the Garage scene (Ctrl+S).");
    }

    // ------------------------------------------------------------------ build list

    private static void FixBuildList(System.Text.StringBuilder log)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => s.path != VentScenePath).ToList();
        if (!scenes.Any(s => s.path == GaragePath))
        {
            int boiler = scenes.FindIndex(s => s.path == BoilerPath);
            scenes.Insert(boiler >= 0 ? boiler + 1 : scenes.Count, new EditorBuildSettingsScene(GaragePath, true));
        }
        EditorBuildSettings.scenes = scenes.ToArray();
        log.AppendLine("- Build list: Garage added after the Boiler Room, Vent removed.");
    }

    // ------------------------------------------------------------------ boiler room

    private static bool SetUpBoilerRoom(System.Text.StringBuilder log)
    {
        Scene boiler = SceneManager.GetSceneByPath(BoilerPath);
        bool openedHere = !boiler.isLoaded;
        if (openedHere)
            boiler = EditorSceneManager.OpenScene(BoilerPath, OpenSceneMode.Additive);

        VentCover vent = FindInScene<VentCover>(boiler);
        if (vent == null)
        {
            Debug.LogWarning("Link rooms: no VentCover (CrawlVent) in the Boiler Room.");
            if (openedHere)
                EditorSceneManager.CloseScene(boiler, true);
            return false;
        }

        SerializedObject so = new SerializedObject(vent);
        so.FindProperty("sceneToLoad").stringValue = "Garage";
        so.FindProperty("arriveAt").stringValue = GarageArrival;
        so.FindProperty("rememberKey").stringValue = BoilerVentRemember;
        so.ApplyModifiedPropertiesWithoutUndo();

        // Spawn on the floor under the vent, a step out into the room, facing into the room.
        Transform v = vent.transform;
        Vector3 intoRoom = -v.forward;   // the vent's local -Z faces the room
        intoRoom.y = 0f;
        intoRoom.Normalize();
        Vector3 above = v.position + intoRoom * BoilerSpawnOutFromWall;
        PlayerController player = FindInScene<PlayerController>(boiler);
        float floorUnderVent = FloorY(boiler, above, v.position.y);
        float standHeight = 1f;
        if (player != null)
            standHeight = player.transform.position.y - FloorY(boiler, player.transform.position + Vector3.up * 0.5f, player.transform.position.y);

        Transform spawn = FindOrCreate(boiler, BoilerSpawnName);
        spawn.SetPositionAndRotation(new Vector3(above.x, floorUnderVent + standHeight, above.z), Quaternion.LookRotation(intoRoom, Vector3.up));
        SetSpawnId(spawn.gameObject, BoilerArrival);

        EditorSceneManager.MarkSceneDirty(boiler);
        EditorSceneManager.SaveScene(boiler);
        if (openedHere)
            EditorSceneManager.CloseScene(boiler, true);
        log.AppendLine($"- Boiler Room (saved): crawl vent loads the Garage; arrival spot at {spawn.position}.");
        return true;
    }

    /// <summary>Height of the floor below `from`, counting only colliders in `scene` (other open scenes overlap in space).</summary>
    private static float FloorY(Scene scene, Vector3 from, float fallback)
    {
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
            if (hit.collider.gameObject.scene == scene && hit.point.y > best && hit.point.y < from.y)
                best = hit.point.y;
        return float.IsNegativeInfinity(best) ? fallback - 1f : best;
    }

    // ------------------------------------------------------------------ garage

    private static void SetUpGarage(System.Text.StringBuilder log)
    {
        Scene garage = SceneManager.GetSceneByPath(GaragePath);

        VentExit exit = FindInScene<VentExit>(garage);
        if (exit != null)
        {
            SerializedObject so = new SerializedObject(exit);
            so.FindProperty("sceneToLoad").stringValue = "BoilerRoom";
            so.FindProperty("arriveAt").stringValue = BoilerArrival;
            so.ApplyModifiedProperties();
        }
        else
        {
            Debug.LogWarning("Link rooms: no VentExit on the Garage wall vent yet. Run Vigil > Set Up Garage Vent Exit, then this again.");
        }

        // Arrive where the Garage's own start is: beside the wall vent.
        PlayerController player = FindInScene<PlayerController>(garage);
        Transform spawn = FindOrCreate(garage, GarageSpawnName);
        Undo.RecordObject(spawn, "Place Garage arrival");
        if (player != null)
            spawn.SetPositionAndRotation(player.transform.position, Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f));
        SetSpawnId(spawn.gameObject, GarageArrival);
        EditorSceneManager.MarkSceneDirty(garage);
        log.AppendLine($"- Garage: wall vent loads the Boiler Room; arrival spot at {spawn.position}.");
    }

    // ------------------------------------------------------------------ vent cutscene

    private static void RemoveVentScene(System.Text.StringBuilder log)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(VentScenePath) == null)
            return;
        if (AssetDatabase.MoveAssetToTrash(VentScenePath))
            log.AppendLine($"- {VentScenePath} moved to the Recycle Bin.");
    }

    // ------------------------------------------------------------------ helpers

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
                return found;
        }
        return null;
    }

    private static Transform FindOrCreate(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name)
                return root.transform;
        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        Undo.RegisterCreatedObjectUndo(go, "Create spawn point");
        return go.transform;
    }

    private static void SetSpawnId(GameObject go, string id)
    {
        SpawnPoint point = go.GetComponent<SpawnPoint>();
        if (point == null)
            point = go.AddComponent<SpawnPoint>();
        SerializedObject so = new SerializedObject(point);
        so.FindProperty("id").stringValue = id;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
