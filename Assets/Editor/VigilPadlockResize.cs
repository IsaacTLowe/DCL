using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time tweak for the Garage scene: Vigil > Enlarge Switch Box Padlock (Garage).
/// Makes the combination padlock on the garage switch box bigger so its digits are readable, scaling it
/// around the staple so the shackle still runs through it. Matches VigilSwitchBoxSetup's PadlockScale.
/// One Undo step. Save the scene afterwards. Running it again doesn't keep growing it.
/// The first time Unity compiles this with the Garage scene open, it does this by itself.
/// </summary>
[InitializeOnLoad]
public static class VigilPadlockResize
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string BoxName = "Garage Switch Box";
    private const float Scale = 1.8f;

    static VigilPadlockResize()
    {
        string flag = "Vigil.Padlock.Enlarged.v1." + Application.dataPath.GetHashCode();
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

    [MenuItem("Vigil/Enlarge Switch Box Padlock (Garage)")]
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
        GameObject box = GameObject.Find(BoxName);
        Transform padlock = box != null ? box.transform.Find("Combination padlock") : null;
        Transform staple = box != null ? box.transform.Find("Staple") : null;
        if (padlock == null || staple == null)
        {
            Debug.LogWarning("Padlock resize: couldn't find the switch box's padlock and staple.");
            return;
        }

        float current = padlock.localScale.x;
        Vector3 offsetAtRealSize = (padlock.localPosition - staple.localPosition) / current;
        Undo.RecordObject(padlock, "Enlarge Switch Box Padlock");
        padlock.localPosition = staple.localPosition + offsetAtRealSize * Scale;
        padlock.localScale = Vector3.one * Scale;

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Switch box padlock scaled to {Scale}x. Save the scene (Ctrl+S).", padlock);
    }
}
