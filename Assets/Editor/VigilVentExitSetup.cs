using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup for the Garage scene: Vigil > Set Up Garage Vent Exit.
/// Makes the open wall vent clickable: clicking the opening with the crosshair sends the player back to
/// the Boiler Room. Adds a box collider over the opening and a VentExit to "Wall vent".
/// One Undo step. Save the scene afterwards. Safe to run again.
/// The first time Unity compiles this with the Garage scene open, it runs by itself.
/// </summary>
[InitializeOnLoad]
public static class VigilVentExitSetup
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string VentName = "Wall vent";
    private const string OpeningName = "Dark vent opening";
    private const string TargetScene = "BoilerRoom";

    static VigilVentExitSetup()
    {
        string flag = "Vigil.VentExit.SetUp.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            Scene active = SceneManager.GetActiveScene();
            if (active.path != GarageScenePath)
                return;
            EditorPrefs.SetBool(flag, true);
            Build(active);
        };
    }

    [MenuItem("Vigil/Set Up Garage Vent Exit")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != GarageScenePath)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Open the Garage scene first.", "OK");
            return;
        }
        Build(scene);
    }

    private static void Build(Scene scene)
    {
        GameObject vent = GameObject.Find(VentName);
        if (vent == null)
        {
            Debug.LogWarning($"Vent exit: no \"{VentName}\" in the scene.");
            return;
        }

        if (vent.GetComponentInChildren<VentCover>(true) != null)
            return;   // already an inspectable hole (Vigil > Build Vent Crawl)

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Set Up Garage Vent Exit");
        int undoGroup = Undo.GetCurrentGroup();

        // Collider over the opening, a little bigger than the dark quad and sticking out into the room (-Z).
        Transform opening = vent.transform.Find(OpeningName);
        Vector2 size = opening != null ? new Vector2(opening.localScale.x, opening.localScale.y) : new Vector2(1.25f, 0.56f);
        BoxCollider box = vent.GetComponent<BoxCollider>();
        if (box == null)
            box = Undo.AddComponent<BoxCollider>(vent);
        Undo.RecordObject(box, "Size vent collider");
        box.size = new Vector3(size.x + 0.08f, size.y + 0.08f, 0.14f);
        box.center = new Vector3(0f, 0f, -0.06f);

        VentExit exit = vent.GetComponent<VentExit>();
        if (exit == null)
            exit = Undo.AddComponent<VentExit>(vent);
        SerializedObject so = new SerializedObject(exit);
        so.FindProperty("sceneToLoad").stringValue = TargetScene;
        so.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Garage vent exit set up: clicking the wall vent loads {TargetScene}. Save the scene (Ctrl+S).", vent);
    }
}
