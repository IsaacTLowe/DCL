using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Set Up Ending Scene 2.
///  - Copies EndingScene1 to Assets/Scenes/EndingScene2.unity (only if EndingScene2 doesn't exist yet, so your edits
///    to it are kept), and adds it to the build right after EndingScene1.
///  - In EndingScene2: removes the car cutscene from scene 1, closes the garage door, swaps the front door for one on a
///    hinge (with a lit hallway behind it), and adds "Ending 2 - Cutscene": a dark running figure, a security camera
///    mounted on a tree in the forest with branches in front of its lens, its infrared lamp, and an EndingCutscene2
///    that plays the door, the first-person run, the security camera footage and the closing text, then loads FinalScore.
/// Runs by itself the first time Unity compiles it. Safe to run again (rebuilds the cutscene). The scene is saved for you.
/// </summary>
[InitializeOnLoad]
public static class VigilEndingScene2Setup
{
    private const string Scene1Path = "Assets/Scenes/EndingScene1.unity";
    private const string Scene2Path = "Assets/Scenes/EndingScene2.unity";
    private const string RootName = "Ending 2 - Cutscene";
    private const string Scene1CutsceneRoot = "Ending - Cutscene";
    private const string RoadRoot = "Ending - Long Road";
    private const string EndingMaterials = "Assets/Materials/Ending";
    private const string MaterialFolder = "Assets/Materials/Ending2";

    // Matches the house in VigilEndingRoadSetup.
    private const float HouseFrontZ = -16f;
    private const float FrontDoorX = -3.2f;
    private const float GarageMidX = 3.75f;

    private static readonly Vector3 SecurityCamPosition = new Vector3(-15.5f, 2.5f, 30f);
    private static readonly Vector3 SecurityCamLooksAt = new Vector3(-12.2f, 1f, 4f);

    static VigilEndingScene2Setup()
    {
        string flag = "Vigil.EndingScene2.v2." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (!File.Exists(Scene1Path))
                return;
            Scene active = SceneManager.GetActiveScene();
            if (active.isDirty && active.path == Scene2Path)
                return;   // don't save over unsaved work in the scene without being asked
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Set Up Ending Scene 2")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        if (!File.Exists(Scene1Path))
        {
            EditorUtility.DisplayDialog("Vigil setup", $"{Scene1Path} doesn't exist, so there is nothing to copy.", "OK");
            return;
        }
        Build();
    }

    private static void Build()
    {
        if (!File.Exists(Scene2Path))
        {
            if (!AssetDatabase.CopyAsset(Scene1Path, Scene2Path))
            {
                Debug.LogError($"Vigil: couldn't copy {Scene1Path} to {Scene2Path}.");
                return;
            }
            AssetDatabase.Refresh();
        }
        AddToBuild(Scene2Path, Scene1Path);

        Scene scene = SceneManager.GetSceneByPath(Scene2Path);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(Scene2Path, OpenSceneMode.Additive);
            openedHere = true;
        }

        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == RootName || go.name == Scene1CutsceneRoot)
                Object.DestroyImmediate(go);

        GameObject root = new GameObject(RootName);
        SceneManager.MoveGameObjectToScene(root, scene);

        // The player left by the front door this time: hide scene 1's static front door and open garage.
        Transform house = FindRoot(scene, RoadRoot)?.Find("House");
        if (house != null)
        {
            SetActive(house, "Front door", false);
            SetActive(house, "Rolled-up door", false);
            SetActive(house, "Garage bulb", false);
        }
        else
            Debug.LogWarning("Vigil ending 2: couldn't find \"Ending - Long Road/House\". Run Vigil > Build Ending Road first, then this again.");

        Transform door = BuildFrontDoor(root.transform, out Light spill);
        BuildClosedGarageDoor(root.transform);
        Transform runner = BuildRunner(root.transform, out Transform[] arms, out Transform[] legs, out Transform[] elbows,
            out Transform[] knees, out Transform torso);
        Transform rig = BuildSecurityCamera(root.transform, out Light infrared);

        EndingCutscene2 cutscene = root.AddComponent<EndingCutscene2>();
        cutscene.doorHinge = door;
        cutscene.doorSpill = spill;
        cutscene.runner = runner;
        cutscene.runnerArms = arms;
        cutscene.runnerLegs = legs;
        cutscene.runnerElbows = elbows;
        cutscene.runnerKnees = knees;
        cutscene.runnerTorso = torso;
        cutscene.securityCamera = rig;
        cutscene.infrared = infrared;
        cutscene.nextScene = "FinalScore";
        cutscene.firstLine = "You thought you finally escaped.";
        cutscene.middleLine = "But it only let you leave.";
        cutscene.lastLine = "You didn't make it far.";

        // Camera: starts against the wall beside the front door, post-processing on for the security camera look.
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.TryGetComponent(out Camera cam))
            {
                cam.fieldOfView = cutscene.doorShotFov;
                cam.farClipPlane = 250f;
                cam.transform.SetPositionAndRotation(cutscene.doorShotPosition,
                    Quaternion.LookRotation(cutscene.doorShotLookAt - cutscene.doorShotPosition));
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                EditorUtility.SetDirty(cam);
            }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (openedHere)
            EditorSceneManager.CloseScene(scene, true);

        Debug.Log("Vigil ending 2 built in EndingScene2 (copied from EndingScene1, added to the build).");
    }

    // ------------------------------------------------------------------ front door

    private static Transform BuildFrontDoor(Transform parent, out Light spill)
    {
        Material wood = Existing("Door Wood") ?? Lit("Front Door Wood", new Color(0.25f, 0.17f, 0.11f), 0f, 0.2f);
        Material brass = Lit("Door Knob", new Color(0.55f, 0.42f, 0.2f), 0.9f, 0.7f);
        Material hall = Glow("Hallway", new Color(0.09f, 0.06f, 0.035f), new Color(0.55f, 0.33f, 0.16f), 0.5f);

        // A dim, warm hallway behind the door so the doorway isn't just the house wall.
        Block(parent, "Doorway (hallway)", new Vector3(FrontDoorX, 1.05f, HouseFrontZ + 0.025f), new Vector3(0.98f, 2.08f, 0.01f), hall);

        // Hinge on the left edge (seen from outside), the panel just in front of the doorway.
        GameObject hinge = new GameObject("Front door hinge");
        hinge.transform.SetParent(parent, false);
        hinge.transform.localPosition = new Vector3(FrontDoorX - 0.5f, 0f, HouseFrontZ + 0.07f);
        Block(hinge.transform, "Front door", new Vector3(0.5f, 1.05f, 0f), new Vector3(1f, 2.1f, 0.07f), wood);
        Block(hinge.transform, "Panel top", new Vector3(0.5f, 1.55f, 0.04f), new Vector3(0.7f, 0.7f, 0.015f), wood);
        Block(hinge.transform, "Panel bottom", new Vector3(0.5f, 0.55f, 0.04f), new Vector3(0.7f, 0.7f, 0.015f), wood);
        Sphere(hinge.transform, "Knob", new Vector3(0.88f, 1f, 0.06f), 0.07f, brass);
        Sphere(hinge.transform, "Knob (inside)", new Vector3(0.88f, 1f, -0.06f), 0.07f, brass);

        GameObject l = new GameObject("Hallway light spill");
        l.transform.SetParent(parent, false);
        l.transform.localPosition = new Vector3(FrontDoorX, 1.7f, HouseFrontZ + 0.7f);
        spill = l.AddComponent<Light>();
        spill.type = LightType.Point;
        spill.color = new Color(1f, 0.72f, 0.42f);
        spill.range = 7f;
        spill.intensity = 0f;
        spill.shadows = LightShadows.None;
        return hinge.transform;
    }

    private static void BuildClosedGarageDoor(Transform parent)
    {
        Material panel = Lit("Garage Door Closed", new Color(0.3f, 0.29f, 0.27f), 0.1f, 0.25f);
        Material groove = Lit("Garage Door Groove", new Color(0.08f, 0.08f, 0.08f), 0f, 0.1f);
        GameObject g = new GameObject("Garage door (closed)");
        g.transform.SetParent(parent, false);
        Block(g.transform, "Door", new Vector3(GarageMidX, 1.35f, HouseFrontZ - 0.05f), new Vector3(6f, 2.7f, 0.1f), panel);
        foreach (float y in new[] { 0.68f, 1.35f, 2.02f })
            Block(g.transform, "Groove", new Vector3(GarageMidX, y, HouseFrontZ + 0.005f), new Vector3(5.9f, 0.03f, 0.01f), groove);
        Block(g.transform, "Handle", new Vector3(GarageMidX, 0.4f, HouseFrontZ + 0.02f), new Vector3(0.3f, 0.04f, 0.04f), groove);
    }

    // ------------------------------------------------------------------ runner (the player, seen from the camera)

    private static Transform BuildRunner(Transform parent, out Transform[] arms, out Transform[] legs, out Transform[] elbows,
        out Transform[] knees, out Transform torso)
    {
        // A jointed figure in a dark hoodie: hips, knees, shoulders and elbows, so it can run properly.
        Material dark = Lit("Runner", new Color(0.018f, 0.018f, 0.021f), 0f, 0.12f);
        Material darker = Lit("Runner Hood", new Color(0.006f, 0.006f, 0.008f), 0f, 0.05f);
        GameObject r = new GameObject("Runner (the player)");
        r.transform.SetParent(parent, false);
        r.transform.localPosition = new Vector3(-10.5f, 0f, -1f);

        // Upper body hangs off the hips, so it can lean and twist on its own.
        torso = new GameObject("Torso").transform;
        torso.SetParent(r.transform, false);
        torso.localPosition = new Vector3(0f, 0.95f, 0f);
        Block(torso, "Pelvis", new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.18f, 0.2f), dark);
        Primitive(PrimitiveType.Capsule, torso, "Belly", new Vector3(0f, 0.2f, 0f), new Vector3(0.32f, 0.2f, 0.21f), dark);
        Primitive(PrimitiveType.Capsule, torso, "Chest", new Vector3(0f, 0.42f, 0f), new Vector3(0.44f, 0.2f, 0.27f), dark);
        Primitive(PrimitiveType.Cylinder, torso, "Neck", new Vector3(0f, 0.62f, 0f), new Vector3(0.1f, 0.06f, 0.1f), dark);
        Sphere(torso, "Head", new Vector3(0f, 0.75f, 0.02f), 0.22f, dark);
        Sphere(torso, "Hood", new Vector3(0f, 0.77f, -0.03f), 0.26f, darker);
        Block(torso, "Hood back", new Vector3(0f, 0.62f, -0.11f), new Vector3(0.26f, 0.14f, 0.08f), darker);

        arms = new Transform[2];
        elbows = new Transform[2];
        legs = new Transform[2];
        knees = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            string s = i == 0 ? "L" : "R";

            Transform shoulder = new GameObject("Shoulder " + s).transform;
            shoulder.SetParent(torso, false);
            shoulder.localPosition = new Vector3(side * 0.25f, 0.55f, 0f);
            Primitive(PrimitiveType.Capsule, shoulder, "Upper arm", new Vector3(0f, -0.14f, 0f), new Vector3(0.11f, 0.15f, 0.11f), dark);
            Transform elbow = new GameObject("Elbow " + s).transform;
            elbow.SetParent(shoulder, false);
            elbow.localPosition = new Vector3(0f, -0.29f, 0f);
            Primitive(PrimitiveType.Capsule, elbow, "Forearm", new Vector3(0f, -0.13f, 0f), new Vector3(0.09f, 0.13f, 0.09f), dark);
            Sphere(elbow, "Hand", new Vector3(0f, -0.28f, 0f), 0.09f, dark);
            arms[i] = shoulder;
            elbows[i] = elbow;

            Transform hip = new GameObject("Hip " + s).transform;
            hip.SetParent(r.transform, false);
            hip.localPosition = new Vector3(side * 0.1f, 0.92f, 0f);
            Primitive(PrimitiveType.Capsule, hip, "Thigh", new Vector3(0f, -0.22f, 0f), new Vector3(0.16f, 0.23f, 0.16f), dark);
            Transform knee = new GameObject("Knee " + s).transform;
            knee.SetParent(hip, false);
            knee.localPosition = new Vector3(0f, -0.45f, 0f);
            Primitive(PrimitiveType.Capsule, knee, "Shin", new Vector3(0f, -0.21f, 0f), new Vector3(0.12f, 0.22f, 0.12f), dark);
            Block(knee, "Shoe", new Vector3(0f, -0.43f, 0.06f), new Vector3(0.11f, 0.08f, 0.26f), darker);
            legs[i] = hip;
            knees[i] = knee;
        }
        r.SetActive(false);   // only seen in the security camera shot
        return r.transform;
    }

    // ------------------------------------------------------------------ security camera in the trees

    private static Transform BuildSecurityCamera(Transform parent, out Light infrared)
    {
        Material needles = Existing("Pine Needles") ?? Lit("Branch Needles", new Color(0.03f, 0.06f, 0.035f), 0f, 0.05f);
        Material bark = Existing("Tree Bark") ?? Lit("Branch Bark", new Color(0.08f, 0.06f, 0.045f), 0f, 0.05f);
        Material housing = Lit("Security Camera Housing", new Color(0.12f, 0.12f, 0.12f), 0.3f, 0.4f);
        Material led = Glow("Security Camera LED", new Color(0.3f, 0f, 0f), new Color(1f, 0.05f, 0.03f), 2f);

        GameObject rig = new GameObject("Security camera (in the trees)");
        rig.transform.SetParent(parent, false);
        rig.transform.SetPositionAndRotation(SecurityCamPosition, Quaternion.LookRotation(SecurityCamLooksAt - SecurityCamPosition));
        Transform t = rig.transform;

        // The tree it's strapped to, and the camera itself (behind the lens, so it never shows in its own shot).
        GameObject trunk = Primitive(PrimitiveType.Cylinder, t, "Mount tree", new Vector3(0f, 0f, -0.55f), new Vector3(0.5f, 6f, 0.5f), bark);
        trunk.transform.rotation = Quaternion.identity;
        trunk.transform.position = t.TransformPoint(new Vector3(0f, 0f, -0.55f)) + Vector3.up * 3f;
        Block(t, "Camera housing", new Vector3(0f, 0.05f, -0.2f), new Vector3(0.16f, 0.14f, 0.34f), housing);
        Block(t, "Camera strap", new Vector3(0f, 0f, -0.42f), new Vector3(0.05f, 0.05f, 0.3f), housing);
        Block(t, "Camera LED", new Vector3(0.05f, 0.11f, -0.04f), new Vector3(0.02f, 0.02f, 0.02f), led);

        // Branches close to the lens, at the edges of the frame. Out of focus, they make it feel hidden in the trees.
        Branch(t, "Branch low left", new Vector3(-0.62f, -0.36f, 1f), new Vector3(0.8f, 0.32f, 0.5f), needles);
        Branch(t, "Branch low left 2", new Vector3(-0.35f, -0.5f, 1.3f), new Vector3(0.6f, 0.25f, 0.4f), needles);
        Branch(t, "Branch top right", new Vector3(0.7f, 0.42f, 1.15f), new Vector3(0.9f, 0.3f, 0.6f), needles);
        Branch(t, "Branch top", new Vector3(0.1f, 0.55f, 1.4f), new Vector3(0.7f, 0.2f, 0.4f), needles);
        GameObject twig = Primitive(PrimitiveType.Cylinder, t, "Twig", new Vector3(-0.45f, 0.42f, 0.95f), new Vector3(0.025f, 0.5f, 0.025f), bark);
        twig.transform.localRotation = Quaternion.Euler(0f, 0f, 68f);
        GameObject near = Primitive(PrimitiveType.Cylinder, t, "Near trunk", Vector3.zero, new Vector3(0.42f, 6f, 0.42f), bark);
        near.transform.rotation = Quaternion.identity;
        near.transform.position = t.TransformPoint(new Vector3(1.5f, 0f, 2.6f)) + Vector3.up * 3f;

        GameObject ir = new GameObject("Infrared lamp");
        ir.transform.SetParent(t, false);
        infrared = ir.AddComponent<Light>();
        infrared.type = LightType.Spot;
        infrared.color = new Color(0.9f, 1f, 0.92f);
        infrared.intensity = 9f;
        infrared.range = 45f;
        infrared.spotAngle = 70f;
        infrared.innerSpotAngle = 35f;
        infrared.shadows = LightShadows.None;
        infrared.enabled = false;
        return t;
    }

    private static void Branch(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        GameObject b = Primitive(PrimitiveType.Sphere, parent, name, position, size, material);
        b.transform.localRotation = Quaternion.Euler(Random.Range(-15f, 15f), Random.Range(0f, 360f), Random.Range(-20f, 20f));
    }

    // ------------------------------------------------------------------ build settings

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

    private static Transform FindRoot(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == name)
                return go.transform;
        return null;
    }

    private static void SetActive(Transform parent, string childName, bool active)
    {
        foreach (Transform c in parent.GetComponentsInChildren<Transform>(true))
            if (c.name == childName)
                c.gameObject.SetActive(active);
    }

    private static GameObject Block(Transform parent, string name, Vector3 position, Vector3 size, Material material) =>
        Primitive(PrimitiveType.Cube, parent, name, position, size, material);

    private static GameObject Sphere(Transform parent, string name, Vector3 position, float diameter, Material material) =>
        Primitive(PrimitiveType.Sphere, parent, name, position, Vector3.one * diameter, material);

    private static GameObject Primitive(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = material;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    private static Material Existing(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{EndingMaterials}/{name}.mat");

    private static Material Lit(string name, Color color, float metallic, float smoothness)
    {
        Material m = LoadOrCreate(name);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Glow(string name, Color baseColor, Color glow, float strength)
    {
        Material m = LoadOrCreate(name);
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Smoothness", 0.2f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", glow * strength);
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
            AssetDatabase.CreateFolder("Assets/Materials", "Ending2");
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
