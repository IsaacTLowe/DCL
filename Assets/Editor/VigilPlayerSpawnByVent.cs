using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time tweak for the Garage scene: Vigil > Move Player Start Next To Vent (Garage).
/// Moves the Player (which is where the game starts) beside the open wall vent on the east wall, clear of
/// the grille on the floor, turned to face the vent so the first thing the player sees is where they came from.
/// One Undo step. Save the scene afterwards. Running it again puts the player in the same spot.
/// The first time Unity compiles this with the Garage scene open, it does this by itself.
/// </summary>
[InitializeOnLoad]
public static class VigilPlayerSpawnByVent
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string PlayerName = "Player";
    private const string VentName = "Wall vent";

    // Floor spot, about 1.5 m into the room from the vent and a little toward the back wall.
    private static readonly Vector2 StartXZ = new Vector2(3.0f, 0.0f);

    static VigilPlayerSpawnByVent()
    {
        string flag = "Vigil.PlayerSpawn.ByVent.v1." + Application.dataPath.GetHashCode();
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

    [MenuItem("Vigil/Move Player Start Next To Vent (Garage)")]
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
        GameObject player = GameObject.Find(PlayerName);
        GameObject vent = GameObject.Find(VentName);
        if (player == null || vent == null)
        {
            Debug.LogWarning("Player start: couldn't find the Player or the Wall vent.");
            return;
        }

        Transform p = player.transform;
        Vector3 position = new Vector3(StartXZ.x, p.position.y, StartXZ.y);   // keep the current standing height

        // Face the vent, level (the camera's pitch is handled by PlayerController).
        Vector3 toVent = vent.transform.position - position;
        toVent.y = 0f;

        Undo.RecordObject(p, "Move Player Start");
        p.SetPositionAndRotation(position, Quaternion.LookRotation(toVent.normalized, Vector3.up));

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Player start moved next to the wall vent at {p.position}. Save the scene (Ctrl+S).", player);
    }
}
