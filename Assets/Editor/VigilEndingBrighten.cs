using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Brighten Ending Road.
/// Lifts the ending scene out of near-black while keeping the night mood: stronger moonlight, brighter ambient light,
/// thinner and slightly lighter fog (the background matches the fog so the far road still dissolves into it).
/// Runs by itself the first time Unity compiles it. Safe to run again. EndingScene1 is saved for you.
/// </summary>
[InitializeOnLoad]
public static class VigilEndingBrighten
{
    private const string EndingPath = "Assets/Scenes/EndingScene1.unity";

    public static readonly Color FogColor = new Color(0.045f, 0.05f, 0.068f);
    public const float FogDensity = 0.02f;
    public static readonly Color Ambient = new Color(0.11f, 0.12f, 0.15f);
    public const float MoonIntensity = 0.42f;

    static VigilEndingBrighten()
    {
        string flag = "Vigil.EndingBrighten.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !System.IO.File.Exists(EndingPath))
                return;
            Scene active = SceneManager.GetActiveScene();
            if (active.path == EndingPath && active.isDirty)
                return;
            EditorPrefs.SetBool(flag, true);
            Apply();
        };
    }

    [MenuItem("Vigil/Brighten Ending Road")]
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
        Scene ending = SceneManager.GetSceneByPath(EndingPath);
        bool openedHere = false;
        if (!ending.IsValid() || !ending.isLoaded)
        {
            ending = EditorSceneManager.OpenScene(EndingPath, OpenSceneMode.Additive);
            openedHere = true;
        }
        SceneManager.SetActiveScene(ending);   // RenderSettings belong to the active scene

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = FogDensity;
        RenderSettings.fogColor = FogColor;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Ambient;

        foreach (GameObject root in ending.GetRootGameObjects())
        {
            if (root.TryGetComponent(out Camera cam))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = FogColor;
                EditorUtility.SetDirty(cam);
            }
            if (root.TryGetComponent(out Light light) && light.type == LightType.Directional)
            {
                light.intensity = MoonIntensity;
                light.color = new Color(0.62f, 0.7f, 1f);
                EditorUtility.SetDirty(light);
            }
        }

        EditorSceneManager.MarkSceneDirty(ending);
        EditorSceneManager.SaveScene(ending);
        if (openedHere)
        {
            if (previous.IsValid())
                SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(ending, true);
        }
        Debug.Log("Vigil ending road brightened and saved.");
    }
}
