using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Set Up Ending Cutscene.
///  - EndingScene1: adds "Ending - Cutscene", a car parked in the open garage (body, cabin, wheels, head and tail lights,
///    engine sound) and an EndingCutscene that drives it away while the camera cuts between three shots, shows the
///    closing text, and loads FinalScore.
///  - Creates Assets/Scenes/FinalScore.unity (a placeholder for now) and adds it to the build after EndingScene1.
/// Runs by itself the first time Unity compiles it. Safe to run again (rebuilds the cutscene). Both scenes are saved for you.
/// </summary>
[InitializeOnLoad]
public static class VigilEndingCutsceneSetup
{
    private const string EndingPath = "Assets/Scenes/EndingScene1.unity";
    private const string FinalPath = "Assets/Scenes/FinalScore.unity";
    private const string FinalName = "FinalScore";
    private const string RootName = "Ending - Cutscene";
    private const string MaterialFolder = "Assets/Materials/Ending";
    private const string EngineClipPath = "Assets/Audio/car-engine-loop.wav";

    static VigilEndingCutsceneSetup()
    {
        string flag = "Vigil.EndingCutscene.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!File.Exists(EndingPath))
                return;
            if (SceneManager.GetActiveScene().isDirty && SceneManager.GetActiveScene().path == EndingPath)
                return;   // don't save over unsaved work in the ending scene without being asked
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Set Up Ending Cutscene")]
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
        CreateFinalScoreScene();
        AddToBuild(FinalPath, EndingPath);

        Scene ending = SceneManager.GetSceneByPath(EndingPath);
        bool openedHere = false;
        if (!ending.IsValid() || !ending.isLoaded)
        {
            ending = EditorSceneManager.OpenScene(EndingPath, OpenSceneMode.Additive);
            openedHere = true;
        }

        foreach (GameObject go in ending.GetRootGameObjects())
            if (go.name == RootName)
                Object.DestroyImmediate(go);

        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, ending);

        Transform[] wheels;
        AudioSource engine;
        Transform car = BuildCar(root.transform, out wheels, out engine);

        EndingCutscene cutscene = root.AddComponent<EndingCutscene>();
        cutscene.car = car;
        cutscene.wheels = wheels;
        cutscene.engine = engine;
        cutscene.nextScene = FinalName;

        // The rain emitter now sits at a fixed height so drops reach the ground in every shot.
        foreach (GameObject go in ending.GetRootGameObjects())
            if (go.TryGetComponent(out RainFollow rain))
            {
                rain.fixedHeight = true;
                rain.worldHeight = 12.3f;
                EditorUtility.SetDirty(rain);
            }

        // Wider lens for the shots.
        foreach (GameObject go in ending.GetRootGameObjects())
            if (go.TryGetComponent(out Camera cam))
            {
                cam.fieldOfView = 55f;
                cam.farClipPlane = 250f;
            }

        EditorSceneManager.MarkSceneDirty(ending);
        EditorSceneManager.SaveScene(ending);
        if (openedHere)
            EditorSceneManager.CloseScene(ending, true);

        Debug.Log("Vigil ending cutscene built in EndingScene1 (FinalScore scene created and added to the build).");
    }

    // ------------------------------------------------------------------ car

    private static Transform BuildCar(Transform parent, out Transform[] wheels, out AudioSource engine)
    {
        Material paint = Lit("Car Paint", new Color(0.16f, 0.025f, 0.03f), 0.45f, 0.85f);
        Material glass = Lit("Car Glass", new Color(0.015f, 0.018f, 0.022f), 0.2f, 0.95f);
        Material trim = Lit("Car Trim", new Color(0.03f, 0.03f, 0.03f), 0.1f, 0.35f);
        Material tire = Lit("Car Tire", new Color(0.02f, 0.02f, 0.02f), 0f, 0.3f);
        Material rim = Lit("Car Rim", new Color(0.35f, 0.36f, 0.37f), 0.8f, 0.6f);
        Material headGlow = Glow("Car Headlight", new Color(1f, 0.93f, 0.8f), 4f);
        Material tailGlow = Glow("Car Taillight", new Color(1f, 0.05f, 0.03f), 3f);

        GameObject carObject = new GameObject("Car");
        Transform car = carObject.transform;
        car.SetParent(parent, false);
        car.localPosition = new Vector3(3.75f, 0f, -21.6f);   // parked in the garage, nose to the open door

        Block(car, "Body", new Vector3(0f, 0.64f, 0f), new Vector3(1.84f, 0.62f, 4.5f), paint);
        Block(car, "Hood crease", new Vector3(0f, 0.96f, 1.45f), new Vector3(1.7f, 0.04f, 1.5f), paint);
        Block(car, "Cabin glass", new Vector3(0f, 1.2f, -0.3f), new Vector3(1.62f, 0.52f, 2.3f), glass);
        Block(car, "Roof", new Vector3(0f, 1.48f, -0.4f), new Vector3(1.64f, 0.06f, 1.9f), paint);
        Block(car, "Pillar L", new Vector3(-0.8f, 1.2f, 0.75f), new Vector3(0.05f, 0.52f, 0.12f), paint);
        Block(car, "Pillar R", new Vector3(0.8f, 1.2f, 0.75f), new Vector3(0.05f, 0.52f, 0.12f), paint);
        Block(car, "Front bumper", new Vector3(0f, 0.42f, 2.27f), new Vector3(1.88f, 0.2f, 0.14f), trim);
        Block(car, "Rear bumper", new Vector3(0f, 0.42f, -2.27f), new Vector3(1.88f, 0.2f, 0.14f), trim);
        Block(car, "Grille", new Vector3(0f, 0.72f, 2.252f), new Vector3(0.7f, 0.14f, 0.01f), trim);
        foreach (float x in new[] { -0.62f, 0.62f })
        {
            Block(car, "Headlight", new Vector3(x, 0.76f, 2.255f), new Vector3(0.38f, 0.13f, 0.02f), headGlow);
            Block(car, "Taillight", new Vector3(x, 0.8f, -2.255f), new Vector3(0.42f, 0.12f, 0.02f), tailGlow);
            Light head = MakeLight(car, "Headlight beam", new Vector3(x, 0.76f, 2.35f), Quaternion.Euler(7f, 0f, 0f), LightType.Spot,
                new Color(1f, 0.93f, 0.8f), 9f, 32f);
            head.spotAngle = 62f;
            head.innerSpotAngle = 30f;
        }
        MakeLight(car, "Tail glow", new Vector3(0f, 0.8f, -2.6f), Quaternion.identity, LightType.Point, new Color(1f, 0.08f, 0.05f), 1.2f, 5f);

        var wheelList = new List<Transform>();
        foreach (float x in new[] { -0.84f, 0.84f })
        foreach (float z in new[] { -1.42f, 1.42f })
        {
            GameObject pivot = new GameObject("Wheel");
            pivot.transform.SetParent(car, false);
            pivot.transform.localPosition = new Vector3(x, 0.34f, z);
            GameObject t = Cylinder(pivot.transform, "Tire", Vector3.zero, new Vector3(0.68f, 0.11f, 0.68f), tire);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            GameObject r = Cylinder(pivot.transform, "Rim", new Vector3(Mathf.Sign(x) * 0.02f, 0f, 0f), new Vector3(0.4f, 0.1f, 0.4f), rim);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            // A spoke so the spin is visible.
            Block(pivot.transform, "Spoke", new Vector3(Mathf.Sign(x) * 0.125f, 0f, 0f), new Vector3(0.01f, 0.36f, 0.06f), trim);
            wheelList.Add(pivot.transform);
        }
        wheels = wheelList.ToArray();

        engine = carObject.AddComponent<AudioSource>();
        engine.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(EngineClipPath);
        engine.loop = true;
        engine.playOnAwake = true;
        engine.volume = 1f;
        engine.spatialBlend = 1f;
        engine.rolloffMode = AudioRolloffMode.Linear;
        engine.minDistance = 4f;
        engine.maxDistance = 90f;
        engine.dopplerLevel = 1.2f;   // a little pitch drop as it passes the bus stop
        if (engine.clip == null)
            Debug.LogWarning("Vigil ending cutscene: " + EngineClipPath + " not found, so the car will be silent.");

        return car;
    }

    // ------------------------------------------------------------------ FinalScore scene

    private static void CreateFinalScoreScene()
    {
        if (File.Exists(FinalPath))
            return;
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);

        GameObject camObject = new GameObject("Main Camera");
        camObject.tag = "MainCamera";
        Camera cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camObject.AddComponent<AudioListener>();
        SceneManager.MoveGameObjectToScene(camObject, scene);

        GameObject placeholder = new GameObject("Placeholder - final score");
        PlaceholderScene ph = placeholder.AddComponent<PlaceholderScene>();
        SceneManager.MoveGameObjectToScene(placeholder, scene);
        var so = new SerializedObject(ph);
        SetString(so, "title", "Final Score");
        SetString(so, "message", "<size=70%>(Placeholder: the final score screen goes here.)</size>");
        SetString(so, "returnScene", "MainMenu");
        so.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, FinalPath);
        EditorSceneManager.CloseScene(scene, true);
        AssetDatabase.Refresh();
    }

    private static void SetString(SerializedObject so, string name, string value)
    {
        SerializedProperty p = so.FindProperty(name);
        if (p != null)
            p.stringValue = value;
    }

    private static void AddToBuild(string path, string after)
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (list.Any(s => s.path == path))
            return;
        int at = list.FindIndex(s => s.path == after);
        var entry = new EditorBuildSettingsScene(path, true);
        if (at < 0)
            list.Add(entry);
        else
            list.Insert(at + 1, entry);
        EditorBuildSettings.scenes = list.ToArray();
    }

    // ------------------------------------------------------------------ helpers

    private static GameObject Block(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static GameObject Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static Light MakeLight(Transform parent, string name, Vector3 position, Quaternion rotation, LightType type, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = rotation;
        Light light = go.AddComponent<Light>();
        light.type = type;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        return light;
    }

    private static Material Lit(string name, Color color, float metallic, float smoothness)
    {
        Material m = LoadOrCreate(name);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Glow(string name, Color color, float strength)
    {
        Material m = LoadOrCreate(name);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.8f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", color * strength);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material LoadOrCreate(string name)
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            AssetDatabase.CreateFolder("Assets/Materials", "Ending");
        }
        string path = MaterialFolder + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }
}
