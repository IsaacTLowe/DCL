using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Set Up Rain.
///  - Garage: "Rain (yard)" falls over the driveway and yard only (never inside the garage), plus a looping rain sound by the door.
///  - EndingScene1: "Rain (follows camera)" stays centered on the camera along the whole road, plus a looping rain sound.
///  - Makes the outdoor asphalt, sidewalks and curbs wetter (smoother) so the lights glint off them.
/// Runs by itself the first time Unity compiles it with the Garage open. Safe to run again (replaces the rain objects).
/// Save the Garage scene afterwards (EndingScene1 is saved for you).
/// </summary>
[InitializeOnLoad]
public static class VigilRainSetup
{
    private const string GaragePath = "Assets/Scenes/Garage.unity";
    private const string EndingPath = "Assets/Scenes/EndingScene1.unity";
    private const string ArtDir = "Assets/Art/Rain";
    private const string TexPath = ArtDir + "/RainStreak.png";
    private const string MatPath = "Assets/Materials/Rain Drops.mat";
    private const string ClipPath = "Assets/Audio/rain-loop.wav";
    private const string GarageRainName = "Rain (yard)";
    private const string GarageSoundName = "Rain sound (yard)";
    private const string EndingRainName = "Rain (follows camera)";
    private const string EndingSoundName = "Rain sound";

    static VigilRainSetup()
    {
        string flag = "Vigil.Rain.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            string active = SceneManager.GetActiveScene().path;
            if (active != GaragePath && active != EndingPath)
                return;
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Set Up Rain")]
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
        Material mat = RainMaterial();
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
        if (clip == null)
            Debug.LogWarning("Vigil rain: " + ClipPath + " not found, so the rain will be silent.");

        // Garage yard.
        Scene garage = OpenScene(GaragePath, out bool openedGarage);
        if (garage.IsValid())
        {
            RemoveRoot(garage, GarageRainName);
            RemoveRoot(garage, GarageSoundName);
            // Box over the yard: x ±14, z 4.9..32 (the garage front wall is at z 4.7), 10 m up.
            GameObject rain = MakeRain(garage, GarageRainName, mat, new Vector3(0f, 10f, 18.45f), new Vector3(28f, 27.1f, 0.1f), 2600f, 10f);
            Undo.RegisterCreatedObjectUndo(rain, "Rain");
            if (clip != null)
            {
                GameObject snd = MakeSound(garage, GarageSoundName, clip, new Vector3(0f, 2f, 8f), 0.6f, 1f, 6f, 30f);
                Undo.RegisterCreatedObjectUndo(snd, "Rain sound");
            }
            EditorSceneManager.MarkSceneDirty(garage);
            if (openedGarage)
            {
                EditorSceneManager.SaveScene(garage);
                EditorSceneManager.CloseScene(garage, true);
            }
        }

        // Ending road.
        Scene ending = OpenScene(EndingPath, out bool openedEnding);
        if (ending.IsValid())
        {
            RemoveRoot(ending, EndingRainName);
            RemoveRoot(ending, EndingSoundName);
            GameObject rain = MakeRain(ending, EndingRainName, mat, new Vector3(2.5f, 13.7f, -8f), new Vector3(60f, 60f, 0.1f), 9000f, 12f);
            rain.AddComponent<RainFollow>().heightAboveCamera = 12f;
            if (clip != null)
                MakeSound(ending, EndingSoundName, clip, Vector3.zero, 0.55f, 0f, 1f, 500f);
            EditorSceneManager.MarkSceneDirty(ending);
            EditorSceneManager.SaveScene(ending);
            if (openedEnding)
                EditorSceneManager.CloseScene(ending, true);
        }

        // Wet surfaces.
        SetSmoothness("Assets/Materials/Ending/Road Asphalt.mat", 0.72f);
        SetSmoothness("Assets/Materials/Ending/Sidewalk.mat", 0.45f);
        SetSmoothness("Assets/Materials/Ending/Curb.mat", 0.4f);
        SetSmoothness("Assets/Materials/Ending/Driveway Concrete.mat", 0.45f);
        SetSmoothness("Assets/Materials/Exterior/Asphalt.mat", 0.72f);
        SetSmoothness("Assets/Materials/Exterior/Driveway Concrete.mat", 0.45f);
        SetSmoothness("Assets/Materials/Exterior/Sidewalk Concrete.mat", 0.45f);
        SetSmoothness("Assets/Materials/Exterior/Curb.mat", 0.4f);
        AssetDatabase.SaveAssets();

        Debug.Log("Vigil rain set up in the Garage yard and EndingScene1. Save the Garage scene.");
    }

    private static Scene OpenScene(string path, out bool openedHere)
    {
        openedHere = false;
        Scene s = SceneManager.GetSceneByPath(path);
        if (s.IsValid() && s.isLoaded)
            return s;
        if (!File.Exists(path))
        {
            Debug.LogWarning("Vigil rain: " + path + " not found.");
            return default;
        }
        openedHere = true;
        return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
    }

    private static void RemoveRoot(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == name)
                Undo.DestroyObjectImmediate(go);
    }

    /// <param name="size">Box emitter size in the emitter's local space (x, y = horizontal footprint after the 90° tilt).</param>
    private static GameObject MakeRain(Scene scene, string name, Material mat, Vector3 position, Vector3 size, float rate, float fallHeight)
    {
        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(90f, 0f, 0f)); // local +Z points down

        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        const float speed = 12f;
        var main = ps.main;
        main.duration = 5f;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.9f, speed * 1.1f);
        main.startLifetime = (fallHeight + 0.3f) / speed; // dies right about at the ground
        main.startSize3D = false;
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.03f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.7f, 0.75f, 0.85f, 0.22f), new Color(0.8f, 0.85f, 0.95f, 0.4f));
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 20000;

        var emission = ps.emission;
        emission.rateOverTime = rate;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = size;
        shape.randomDirectionAmount = 0f;

        // A slight sideways drift so it doesn't look perfectly vertical.
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.05f;
        r.lengthScale = 1f;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.maxParticleSize = 0.5f;

        ps.Play();
        return go;
    }

    private static GameObject MakeSound(Scene scene, string name, AudioClip clip, Vector3 position, float volume, float spatialBlend, float minDist, float maxDist)
    {
        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.position = position;
        AudioSource a = go.AddComponent<AudioSource>();
        a.clip = clip;
        a.loop = true;
        a.playOnAwake = true;
        a.volume = volume;
        a.spatialBlend = spatialBlend;
        a.rolloffMode = AudioRolloffMode.Linear;
        a.minDistance = minDist;
        a.maxDistance = maxDist;
        a.dopplerLevel = 0f;
        return go;
    }

    private static Material RainMaterial()
    {
        Texture2D tex = StreakTexture();
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            shader = Shader.Find("Particles/Standard Unlit");
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MatPath);
        }
        else if (shader != null)
        {
            mat.shader = shader;
        }
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        if (mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", new Color(0.75f, 0.8f, 0.9f, 0.55f));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D StreakTexture()
    {
        if (!AssetDatabase.IsValidFolder(ArtDir))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Art"))
                AssetDatabase.CreateFolder("Assets", "Art");
            AssetDatabase.CreateFolder("Assets/Art", "Rain");
        }
        if (!File.Exists(TexPath))
        {
            const int w = 16, h = 64;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                float v = y / (h - 1f);
                float along = Mathf.Sin(v * Mathf.PI); // fades at both ends
                along = Mathf.Pow(along, 0.7f);
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w * 2f - 1f;
                    float across = Mathf.Clamp01(1f - u * u * 1.6f);
                    across *= across;
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, across * along));
                }
            }
            t.Apply();
            File.WriteAllBytes(TexPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(TexPath);
            var imp = (TextureImporter)AssetImporter.GetAtPath(TexPath);
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(TexPath);
    }

    private static void SetSmoothness(string path, float value)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
            return;
        if (m.HasProperty("_Smoothness"))
            m.SetFloat("_Smoothness", value);
        if (m.HasProperty("_Glossiness"))
            m.SetFloat("_Glossiness", value);
        EditorUtility.SetDirty(m);
    }
}
