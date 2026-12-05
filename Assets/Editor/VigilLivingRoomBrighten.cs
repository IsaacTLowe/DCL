using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Brighten Living Room.
/// Lifts the living room a step out of the dark while keeping the mood: brighter ambient fill (still cold and blue-grey),
/// stronger moonlight through the front windows, a warmer and wider floor lamp, and a brighter light over the sink.
/// Runs by itself the first time Unity compiles it. Safe to run again (it sets values, it doesn't stack them).
/// LivingRoom is saved for you.
/// </summary>
[InitializeOnLoad]
public static class VigilLivingRoomBrighten
{
    private const string ScenePath = "Assets/Scenes/LivingRoom.unity";

    // Was 0.03 / 0.032 / 0.04: near-black corners. Now dim but readable.
    public static readonly Color Ambient = new Color(0.085f, 0.09f, 0.11f);
    public const float ReflectionIntensity = 0.25f;     // was 0.15

    public const float MoonIntensity = 0.7f;            // was 0.45
    public const float LampIntensity = 1.4f;            // was 0.7
    public const float LampRange = 5.5f;                // was 4.2
    public const float SinkIntensity = 0.6f;            // was 0.3
    public const float SinkRange = 3.8f;                // was 3.0
    public const float BoilerGlowIntensity = 0.5f;      // was 0.35

    static VigilLivingRoomBrighten()
    {
        string flag = "Vigil.LivingRoomBrighten.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !System.IO.File.Exists(ScenePath))
                return;
            Scene active = SceneManager.GetActiveScene();
            if (active.path == ScenePath && active.isDirty)
                return;   // don't touch unsaved work; use the menu item instead
            EditorPrefs.SetBool(flag, true);
            Apply();
        };
    }

    [MenuItem("Vigil/Brighten Living Room")]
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
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedHere = true;
        }
        SceneManager.SetActiveScene(scene);   // RenderSettings belong to the active scene

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Ambient;
        RenderSettings.reflectionIntensity = ReflectionIntensity;

        int changed = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Light light in root.GetComponentsInChildren<Light>(true))
            {
                string n = light.gameObject.name;
                if (n.StartsWith("Moonlight"))
                    light.intensity = MoonIntensity;
                else if (n == "Floor lamp bulb")
                {
                    light.intensity = LampIntensity;
                    light.range = LampRange;
                }
                else if (n == "Light over the sink")
                {
                    light.intensity = SinkIntensity;
                    light.range = SinkRange;
                }
                else if (n.StartsWith("Boiler room glow"))
                    light.intensity = BoilerGlowIntensity;
                else
                    continue;
                EditorUtility.SetDirty(light);
                changed++;
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (openedHere)
        {
            if (previous.IsValid())
                SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
        Debug.Log("Vigil living room brightened and saved (" + changed + " lights updated).");
    }
}
