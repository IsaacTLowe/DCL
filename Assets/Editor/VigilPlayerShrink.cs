using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Shrink Player.
/// Makes the player about 15% smaller (shorter eye height and a slimmer body) in every scene that has one:
/// Garage, BoilerRoom and LivingRoom. The feet stay where they were, so nobody drops in from the air.
/// Runs by itself the first time Unity compiles it. Safe to run again: a scene whose player is already shrunk is skipped.
/// Each changed scene is saved for you.
/// </summary>
[InitializeOnLoad]
public static class VigilPlayerShrink
{
    public const float Factor = 0.85f;

    private static readonly string[] ScenePaths =
    {
        "Assets/Scenes/Garage.unity",
        "Assets/Scenes/BoilerRoom.unity",
        "Assets/Scenes/LivingRoom.unity",
    };

    private const string Marker = "Vigil.PlayerShrunk";   // stored on the player as an EditorOnly child

    static VigilPlayerShrink()
    {
        string flag = "Vigil.PlayerShrink.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            foreach (string path in ScenePaths)
            {
                Scene s = SceneManager.GetSceneByPath(path);
                if (s.IsValid() && s.isLoaded && s.isDirty)
                    return;   // don't touch unsaved work; use the menu item instead
            }
            EditorPrefs.SetBool(flag, true);
            Apply();
        };
    }

    [MenuItem("Vigil/Shrink Player")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        Apply();
    }

    private static void Apply()
    {
        Scene previous = SceneManager.GetActiveScene();
        int changed = 0;
        foreach (string path in ScenePaths)
        {
            if (!System.IO.File.Exists(path))
                continue;
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                openedHere = true;
            }

            if (Shrink(scene))
            {
                changed++;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            if (openedHere)
                EditorSceneManager.CloseScene(scene, true);
        }
        if (previous.IsValid() && previous.isLoaded)
            SceneManager.SetActiveScene(previous);
        Debug.Log("Vigil player shrunk to " + Mathf.RoundToInt(Factor * 100f) + "% in " + changed + " scene(s).");
    }

    private static bool Shrink(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (PlayerController player in root.GetComponentsInChildren<PlayerController>(true))
            {
                Transform t = player.transform;
                if (t.Find(Marker) != null)
                    continue;   // already done

                float oldY = t.localScale.y;
                t.localScale *= Factor;

                // Keep the feet on the floor: the capsule's bottom sits (height/2 - center.y) * scale.y below the pivot.
                if (player.TryGetComponent(out CharacterController cc))
                {
                    float below = cc.height * 0.5f - cc.center.y;
                    t.position -= new Vector3(0f, (oldY - t.localScale.y) * below, 0f);
                }

                GameObject marker = new GameObject(Marker) { tag = "EditorOnly" };
                marker.transform.SetParent(t, false);
                marker.hideFlags = HideFlags.HideInHierarchy;

                EditorUtility.SetDirty(t);
                return true;
            }
        }
        return false;
    }
}
