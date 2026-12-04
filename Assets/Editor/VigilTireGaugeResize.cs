using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time tweak for the Garage scene: Vigil > Enlarge Tire Gauge (Garage).
/// Doubles the size of the tire (PSI) gauge on the washing machine so players actually notice it,
/// keeping its bottom resting where it was. One Undo step. Save the scene afterwards.
/// The first time Unity compiles this with the Garage scene open, it does this by itself.
/// Running it from the menu again sets the size back to Scale (it doesn't keep growing).
/// </summary>
[InitializeOnLoad]
public static class VigilTireGaugeResize
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string GaugeName = "TireGauge";
    private const float Scale = 2f;

    static VigilTireGaugeResize()
    {
        string flag = "Vigil.TireGauge.Enlarged.v1." + Application.dataPath.GetHashCode();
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

    [MenuItem("Vigil/Enlarge Tire Gauge (Garage)")]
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
        GameObject gauge = GameObject.Find(GaugeName);
        if (gauge == null)
        {
            Debug.LogWarning($"Tire gauge: no object named {GaugeName} in the scene.");
            return;
        }

        Transform t = gauge.transform;
        float bottomBefore = BottomY(gauge);
        Undo.RecordObject(t, "Enlarge Tire Gauge");
        t.localScale = Vector3.one * Scale;
        // Lift it so it still rests on the washing machine instead of sinking into it.
        t.position += Vector3.up * (bottomBefore - BottomY(gauge));

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Tire gauge scaled to {Scale}x at {t.position}. Save the scene (Ctrl+S).", gauge);
    }

    private static float BottomY(GameObject root)
    {
        float y = float.MaxValue;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            y = Mathf.Min(y, r.bounds.min.y);
        return y == float.MaxValue ? root.transform.position.y : y;
    }
}
