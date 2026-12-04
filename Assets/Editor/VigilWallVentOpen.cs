using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time tweak for the Garage scene: Vigil > Open Wall Vent (Garage).
/// The big wall vent (on the east wall) starts open: its grille comes off the wall and lies flat on the floor
/// below it, a little way out and slightly turned, leaving the dark opening showing.
/// One Undo step. Save the scene afterwards. Running it again puts the grille in the same spot.
/// The first time Unity compiles this with the Garage scene open, it does this by itself.
/// </summary>
[InitializeOnLoad]
public static class VigilWallVentOpen
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string VentName = "Wall vent";
    private const string GrilleName = "Vent";

    // Where the grille sat on the wall (its local pose under "Wall vent" before this ran).
    private static readonly Quaternion GrilleOnWallRotation = new Quaternion(0f, -0.7071068f, -0.7071068f, 0f);

    private const float OutFromWall = 0.75f;   // how far into the room it landed
    private const float Sideways = 0.2f;       // along the wall
    private const float Yaw = 17f;             // turned a bit, so it looks dropped rather than placed
    private const float FloorY = 0f;

    static VigilWallVentOpen()
    {
        string flag = "Vigil.WallVent.Opened.v1." + Application.dataPath.GetHashCode();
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
            Apply(active);
        };
    }

    [MenuItem("Vigil/Open Wall Vent (Garage)")]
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
        Apply(scene);
    }

    private static void Apply(Scene scene)
    {
        GameObject vent = GameObject.Find(VentName);
        Transform grille = vent != null ? vent.transform.Find(GrilleName) : null;
        if (grille == null)
        {
            Debug.LogWarning($"Wall vent: couldn't find \"{VentName}/{GrilleName}\" in the scene.");
            return;
        }

        Transform wall = vent.transform;
        Vector3 outOfWall = -wall.forward;   // the vent's local -Z faces into the room
        Vector3 alongWall = wall.right;

        // Start from how it hung on the wall, tip its face from "into the room" to "up", then turn it a little.
        Quaternion onWall = wall.rotation * GrilleOnWallRotation;
        Quaternion flat = Quaternion.AngleAxis(Yaw, Vector3.up) * Quaternion.FromToRotation(outOfWall, Vector3.up) * onWall;

        Undo.RecordObject(grille, "Open Wall Vent");
        grille.rotation = flat;

        // Drop it to the floor below the opening, a step out into the room.
        Vector3 target = wall.position + outOfWall * OutFromWall + alongWall * Sideways;
        grille.position = new Vector3(target.x, wall.position.y, target.z);
        Bounds bounds = WorldBounds(grille);
        grille.position += new Vector3(target.x - bounds.center.x, FloorY + 0.002f - bounds.min.y, target.z - bounds.center.z);

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Wall vent opened: grille is on the floor at {grille.position}. Save the scene (Ctrl+S).", grille);
    }

    private static Bounds WorldBounds(Transform t)
    {
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(t.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
