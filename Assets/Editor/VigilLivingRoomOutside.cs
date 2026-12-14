using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Build Outside Like The Ending (Living Room).
/// The ending road (EndingScene1) is the same house seen from outside: it stands alone at the end of a long road,
/// with dark forest on both sides, streetlights, wooden electrical poles and a bus stop off in the fog. This builds
/// that same outside around the Living Room, using the ending's own builder (VigilEndingRoadSetup) and materials, so
/// the windows look out on exactly what the player later walks out into:
///  - out the front windows: the porch step and porch light, front walk and lawn, the turnaround, and the road running straight away
///    from the house into the trees, with the first streetlight and poles;
///  - out the kitchen window: the forest that closes in behind the house.
/// The ending's own house is left out (the Living Room is that house), and only the first ~50 m of road and forest is
/// kept: the Garage's black night fog swallows everything well before that.
/// On top of the fog (which can't get any thicker without blacking out the room itself), the house is wrapped in
/// "night darkness": nested see-through black walls every 1.5 m out from the house walls, each blocking a bit more,
/// and a solid black one 7.5 m out. So the yard right outside the windows is dimly there, and 5-10 steps out it's
/// completely black.
/// The old lawn from the room build is hidden (this has its own); the rain is kept.
/// Everything goes under "07 - Outside (ending road)". Running it again rebuilds it. Runs by itself once after Unity
/// compiles it: if LivingRoom is open, it's built there and you save (Ctrl+S); otherwise it's opened, built and saved.
/// </summary>
[InitializeOnLoad]
public static class VigilLivingRoomOutside
{
    private const string ScenePath = "Assets/Scenes/LivingRoom.unity";
    private const string RootName = "07 - Outside (ending road)";
    private static readonly string[] OldRoots = { "07 - Fogged outside", RootName };

    // The Garage's fog: pure black, exponential squared 0.099. It's night: things sink into darkness from a few meters
    // out and are gone by ~15-20 m, so through the windows you can barely make out the porch, the road and the first trees.
    public static readonly Color FogColor = Color.black;
    public const float FogDensity = 0.099f;
    private const float KeepUpTo = 50f;   // ending-road z: forest chunks and lights further out than this are dropped

    // Where the ending's house sits in the Living Room: its front door (ending x -3.2, z -16, front facing +Z) is the
    // Living Room's front door (x 2.6 on the south wall z 0, facing -Z). So turn it around and slide it over.
    private static readonly Vector3 Offset = new Vector3(-0.6f, -0.03f, -16f);   // a hair low so the lawn can't fight the floor
    private static readonly Quaternion Turn = Quaternion.Euler(0f, 180f, 0f);

    // Night darkness around the house (footprint x 0..9, z 0..7, as VigilLivingRoomSetup builds it).
    private const float HouseW = 9f, HouseD = 7f;
    private static readonly float[] ShellDistances = { 1.5f, 3f, 4.5f, 6f };   // see-through layers, out from the walls
    private const float ShellAlpha = 0.4f;                                       // each lets 60% through: 60%, 36%, 22%, 13%
    private const float SolidDistance = 7.5f;                                    // then nothing
    private const string DarknessMatFolder = "Assets/Materials/LivingRoom";

    // Pieces of the ending's "House" group that are the yard, not the building.
    private static readonly HashSet<string> YardPieces = new HashSet<string>
        { "Driveway", "Front walk", "Lawn", "Turnaround", "Mailbox post", "Mailbox", "Porch step", "Porch lamp", "Porch light" };

    static VigilLivingRoomOutside()
    {
        string flag = "Vigil.LivingRoomOutside.v6." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !System.IO.File.Exists(ScenePath))
                return;
            EditorPrefs.SetBool(flag, true);
            Apply();
        };
    }

    [MenuItem("Vigil/Build Outside Like The Ending (Living Room)")]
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
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (!wasOpen)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        SceneManager.SetActiveScene(scene);   // new objects and fog go to this scene

        bool ok = Build(scene);

        if (ok)
            EditorSceneManager.MarkSceneDirty(scene);
        if (ok && !wasOpen)
            EditorSceneManager.SaveScene(scene);
        if (previous.IsValid() && previous != scene && previous.isLoaded)
            SceneManager.SetActiveScene(previous);
        if (!wasOpen)
            EditorSceneManager.CloseScene(scene, true);
        if (ok)
            Debug.Log(wasOpen ? "Vigil: ending-road outside built in LivingRoom. Save the scene (Ctrl+S) to keep it."
                              : "Vigil: ending-road outside built in LivingRoom (saved).");
    }

    public static bool Build(Scene scene)
    {
        System.Type ending = typeof(VigilEndingRoadSetup);
        const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Static;
        MethodInfo loadMeshes = ending.GetMethod("LoadMeshes", F);
        MethodInfo makeMats = ending.GetMethod("MakeMaterials", F);
        string[] parts = { "BuildGround", "BuildForest", "BuildStreetLights", "BuildPoles", "BuildBusStop", "BuildHouse" };
        if (loadMeshes == null || makeMats == null || parts.Any(p => ending.GetMethod(p, F) == null))
        {
            Debug.LogWarning("Vigil outside: VigilEndingRoadSetup has changed (a Build... method is missing); nothing was built.");
            return false;
        }

        // Clear what's there.
        foreach (GameObject root in scene.GetRootGameObjects())
            if (OldRoots.Contains(root.name))
                Object.DestroyImmediate(root);

        // Fog and a matching background, like the ending.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogDensity = FogDensity;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Camera cam in root.GetComponentsInChildren<Camera>(true))
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = FogColor;
                EditorUtility.SetDirty(cam);
            }
            // The room build's own lawn would show through and fight with the ending's ground.
            if (root.name.StartsWith("06 - Outside"))
            {
                Transform oldLawn = root.transform.Find("Lawn");
                if (oldLawn != null)
                    oldLawn.gameObject.SetActive(false);
            }
        }

        // Build the ending's outside with its own code, same seed as the ending so the trees are the same trees.
        loadMeshes.Invoke(null, null);
        object mats = makeMats.Invoke(null, null);
        var rng = new System.Random(20261204);

        GameObject rootGo = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(rootGo, scene);
        Transform rootT = rootGo.transform;
        Transform ground = Group(rootT, "Road and ground");
        Transform forest = Group(rootT, "Forest");
        Transform lights = Group(rootT, "Streetlights");
        Transform poles = Group(rootT, "Electrical poles");
        Transform busStop = Group(rootT, "Bus stop");
        Transform yard = Group(rootT, "Yard");
        ending.GetMethod("BuildGround", F).Invoke(null, new object[] { ground, mats });
        ending.GetMethod("BuildForest", F).Invoke(null, new object[] { forest, mats, rng });
        ending.GetMethod("BuildStreetLights", F).Invoke(null, new object[] { lights, mats });
        ending.GetMethod("BuildPoles", F).Invoke(null, new object[] { poles, mats, rng });
        ending.GetMethod("BuildBusStop", F).Invoke(null, new object[] { busStop, mats });
        ending.GetMethod("BuildHouse", F).Invoke(null, new object[] { yard, mats });

        // The ending's house itself is this house: keep only the yard.
        foreach (Transform t in yard.Cast<Transform>().ToList())
            if (!YardPieces.Contains(t.name))
                Object.DestroyImmediate(t.gameObject);

        // Only the near end: past ~50 m the fog has it all anyway, and the forest meshes are big.
        int dropped = 0;
        foreach (Transform group in new[] { forest, lights })
            foreach (Transform t in group.Cast<Transform>().ToList())
            {
                float nearZ = t.localPosition.z;
                Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0)
                    nearZ = rs.Min(r => r.bounds.min.z);
                if (nearZ > KeepUpTo)
                {
                    Object.DestroyImmediate(t.gameObject);
                    dropped++;
                }
            }

        // Move the whole thing so the ending's house lines up with this one.
        rootT.SetPositionAndRotation(Offset, Turn);

        BuildDarkness(rootT);

        Debug.Log($"Vigil outside: ending road, forest, streetlights, poles and bus stop placed around the house " +
                  $"({dropped} far-off pieces left out); black fog {FogDensity}, like the Garage.");
        return true;
    }

    // ------------------------------------------------------------------ night darkness

    private static void BuildDarkness(Transform root)
    {
        GameObject g = new GameObject("Night darkness");
        g.transform.SetParent(root, false);
        g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Material veil = DarknessMaterial("Night darkness (see-through)", ShellAlpha);
        Material solid = DarknessMaterial("Night darkness (solid)", 1f);
        foreach (float d in ShellDistances)
            Shell(g.transform, $"Darkness {d:0.0} m", d, veil);
        Shell(g.transform, $"Darkness {SolidDistance:0.0} m (solid)", SolidDistance, solid);
    }

    /// <summary>Four tall black walls `d` out from the house, facing in (seen only from inside).</summary>
    private static void Shell(Transform parent, string name, float d, Material mat)
    {
        Transform g = Group(parent, name);
        const float bottom = -3f, top = 40f;
        float h = top - bottom, y = (top + bottom) * 0.5f;
        float cx = HouseW * 0.5f, cz = HouseD * 0.5f;
        float wx = HouseW + 2f * d, wz = HouseD + 2f * d;
        Quad(g, "South", new Vector3(cx, y, -d), Vector3.back, new Vector2(wx, h), mat);
        Quad(g, "North", new Vector3(cx, y, HouseD + d), Vector3.forward, new Vector2(wx, h), mat);
        Quad(g, "West", new Vector3(-d, y, cz), Vector3.left, new Vector2(wz, h), mat);
        Quad(g, "East", new Vector3(HouseW + d, y, cz), Vector3.right, new Vector2(wz, h), mat);
        Quad(g, "Roof", new Vector3(cx, top, cz), Vector3.up, new Vector2(wx, wz), mat);
    }

    private static void Quad(Transform parent, string name, Vector3 position, Vector3 outward, Vector2 size, Material mat)
    {
        GameObject q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        q.name = name;
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(parent, false);
        q.transform.position = position;
        // A quad shows its face to a camera looking along its forward, i.e. from the house looking out.
        q.transform.rotation = Quaternion.LookRotation(outward, Mathf.Abs(outward.y) > 0.5f ? Vector3.forward : Vector3.up);
        q.transform.localScale = new Vector3(size.x, size.y, 1f);
        MeshRenderer r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
    }

    private static Material DarknessMaterial(string name, float alpha)
    {
        if (!AssetDatabase.IsValidFolder(DarknessMatFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "LivingRoom");
        string path = $"{DarknessMatFolder}/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", new Color(0f, 0f, 0f, alpha));
        if (alpha < 1f)
        {
            // URP Unlit, Surface Type: Transparent, Blending: Alpha.
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Transform Group(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }
}
