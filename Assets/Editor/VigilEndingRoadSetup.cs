using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the ending: Vigil > Build Ending Road (EndingScene1).
/// A long, straight two-lane road at night running along +Z. At the near end (-Z) the house sits alone, garage
/// door open. The other way the road runs on into fog and darkness. Big dark forest on both sides, sidewalks,
/// occasional streetlights (some dead, one flickering) on the left, wooden electrical poles with sagging wires
/// on the right, and one odd, crooked bus stop about 60 m from the house.
/// The forest is merged into a few large meshes per stretch of road so it stays cheap to draw.
/// Everything goes under "Ending - Long Road". The camera is placed at the end of the driveway, looking down
/// the road. Also sets this scene's fog, ambient light and background to night.
/// Opens EndingScene1 in the background if it isn't open, builds, and saves it. Running it again rebuilds.
/// The first time Unity compiles this, it runs by itself.
/// </summary>
[InitializeOnLoad]
public static class VigilEndingRoadSetup
{
    private const string EndingPath = "Assets/Scenes/EndingScene1.unity";
    private const string RootName = "Ending - Long Road";
    private const string MaterialFolder = "Assets/Materials/Ending";
    private const string ArtFolder = "Assets/Art/Ending";

    // ---- layout (meters). Road centered on x = 0, running from the house (RoadStartZ) out to RoadEndZ.
    private const float RoadHalf = 3.5f;
    private const float WalkWidth = 1.8f;
    private const float VergeWidth = 2.2f;
    private const float RoadStartZ = -10f;
    private const float RoadEndZ = 340f;
    private const float ForestEdge = RoadHalf + 0.15f + WalkWidth + VergeWidth;   // first trees, from the center line
    private const float ForestDepth = 30f;
    private const float HouseFrontZ = -16f;
    private const float BusStopZ = 48f;

    private struct Mats
    {
        public Material asphalt, line, walk, curb, verge, forestFloor, bark, needles, leaves, bush, poleWood, metal,
            darkMetal, wire, lampGlow, lampDead, siding, trim, roof, glassDark, glassLit, doorWood, garageDark,
            concrete, shelterGlass, shelterFrame, sign, tubeGlow;
    }

    private static Mesh cubeMesh, cylinderMesh, sphereMesh, coneMesh;

    static VigilEndingRoadSetup()
    {
        string flag = "Vigil.EndingRoad.Built.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EndingPath) == null)
                return;   // the Garage ending setup creates the scene; try again on a later compile
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Build Ending Road (EndingScene1)")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EndingPath) == null)
        {
            EditorUtility.DisplayDialog("Vigil setup", $"{EndingPath} doesn't exist yet. Run Vigil > Set Up Garage Ending Exit first.", "OK");
            return;
        }
        Build();
    }

    private static void Build()
    {
        Scene scene = SceneManager.GetSceneByPath(EndingPath);
        bool openedHere = !scene.isLoaded;
        if (openedHere)
            scene = EditorSceneManager.OpenScene(EndingPath, OpenSceneMode.Additive);
        Scene previousActive = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);   // new objects and RenderSettings go to this scene

        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == RootName || root.name.StartsWith("README"))
                Object.DestroyImmediate(root);

        LoadMeshes();
        Mats m = MakeMaterials();
        var rng = new System.Random(20261204);

        Transform rootT = new GameObject(RootName).transform;
        BuildGround(Group(rootT, "Road and ground"), m);
        BuildForest(Group(rootT, "Forest"), m, rng);
        BuildStreetLights(Group(rootT, "Streetlights"), m);
        BuildPoles(Group(rootT, "Electrical poles"), m, rng);
        BuildBusStop(Group(rootT, "Bus stop"), m);
        BuildHouse(Group(rootT, "House"), m);
        BuildBounds(Group(rootT, "Invisible walls"));
        SetUpCameraAndLight(scene);
        SetUpAtmosphere();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (previousActive.IsValid() && previousActive != scene && previousActive.isLoaded)
            SceneManager.SetActiveScene(previousActive);
        if (openedHere)
            EditorSceneManager.CloseScene(scene, true);
        Debug.Log("Ending road built in EndingScene1 and saved.");
    }

    // ------------------------------------------------------------------ road and ground

    private static void BuildGround(Transform g, Mats m)
    {
        float length = RoadEndZ - RoadStartZ;
        float mid = (RoadStartZ + RoadEndZ) * 0.5f;

        Block(g, "Road", new Vector3(0f, -0.1f, mid), new Vector3(RoadHalf * 2f, 0.2f, length), m.asphalt);
        // Dashed center line: merged into one mesh.
        var dashes = new Batch();
        for (float z = RoadStartZ + 6f; z < RoadEndZ; z += 9f)
            dashes.Add(cubeMesh, Matrix4x4.TRS(new Vector3(0f, 0.003f, z), Quaternion.identity, new Vector3(0.12f, 0.004f, 3f)), m.line);
        dashes.Flush(g, "Center line", false);

        foreach (float side in new[] { -1f, 1f })
        {
            string s = side < 0 ? "left" : "right";
            float curbX = side * (RoadHalf + 0.075f);
            float walkX = side * (RoadHalf + 0.15f + WalkWidth * 0.5f);
            float vergeX = side * (RoadHalf + 0.15f + WalkWidth + VergeWidth * 0.5f);
            Block(g, $"Curb {s}", new Vector3(curbX, -0.05f, mid), new Vector3(0.15f, 0.2f, length), m.curb);
            Block(g, $"Sidewalk {s}", new Vector3(walkX, -0.05f, mid), new Vector3(WalkWidth, 0.2f, length), m.walk);
            var joints = new Batch();
            for (float z = RoadStartZ + 1.5f; z < RoadEndZ; z += 1.5f)
                joints.Add(cubeMesh, Matrix4x4.TRS(new Vector3(walkX, 0.051f, z), Quaternion.identity, new Vector3(WalkWidth, 0.002f, 0.02f)), m.curb);
            joints.Flush(g, $"Sidewalk joints {s}", false);
            Block(g, $"Verge {s}", new Vector3(vergeX, -0.08f, mid), new Vector3(VergeWidth, 0.2f, length), m.verge);
        }

        // Forest floor under everything, out past the trees.
        Block(g, "Forest floor", new Vector3(0f, -0.15f, mid - 20f), new Vector3((ForestEdge + ForestDepth + 20f) * 2f, 0.2f, length + 80f), m.forestFloor);
    }

    // ------------------------------------------------------------------ forest

    private static void BuildForest(Transform g, Mats m, System.Random rng)
    {
        const float chunk = 50f;
        const float spacing = 4.5f;
        for (float z0 = RoadStartZ - 40f; z0 < RoadEndZ + 10f; z0 += chunk)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                var batch = new Batch();
                for (float z = z0; z < z0 + chunk; z += spacing)
                for (float d = ForestEdge + 2.5f; d < ForestEdge + ForestDepth; d += spacing)
                {
                    // Keep the clearing around the house.
                    float x = side * (d + Jitter(rng, 1.6f));
                    float zz = z + Jitter(rng, 1.6f);
                    if (zz > HouseFrontZ - 14f && zz < RoadStartZ + 4f && Mathf.Abs(x) < 16f)
                        continue;
                    if (rng.NextDouble() < 0.12)
                        continue;   // a few gaps
                    float height = Mathf.Lerp(11f, 20f, (float)rng.NextDouble());
                    if (rng.NextDouble() < 0.75)
                        Conifer(batch, new Vector3(x, 0f, zz), height, rng, m);
                    else
                        Broadleaf(batch, new Vector3(x, 0f, zz), height * 0.75f, rng, m);
                    if (d < ForestEdge + 7f && rng.NextDouble() < 0.5)
                        batch.Add(sphereMesh, Matrix4x4.TRS(new Vector3(x - side * 1.8f, 0.5f, zz + Jitter(rng, 1.5f)),
                            Quaternion.identity, new Vector3(1.8f, 1.2f, 1.6f) * (0.7f + (float)rng.NextDouble() * 0.6f)), m.bush);
                }
                batch.Flush(g, $"Forest {(side < 0 ? "left" : "right")} z{z0:0}", false);
            }
        }

        // Behind the house, closing it in.
        var behind = new Batch();
        for (float z = HouseFrontZ - 16f; z > HouseFrontZ - 50f; z -= 4.2f)
        for (float x = -18f; x <= 18f; x += 4.2f)
        {
            Vector3 p = new Vector3(x + Jitter(rng, 1.5f), 0f, z + Jitter(rng, 1.5f));
            Conifer(behind, p, Mathf.Lerp(12f, 21f, (float)rng.NextDouble()), rng, m);
        }
        behind.Flush(g, "Forest behind house", false);
    }

    private static void Conifer(Batch b, Vector3 p, float h, System.Random rng, Mats m)
    {
        float yaw = (float)rng.NextDouble() * 360f;
        Quaternion q = Quaternion.Euler(Jitter(rng, 2f), yaw, Jitter(rng, 2f));
        float trunkR = h * 0.028f;
        b.Add(cylinderMesh, Matrix4x4.TRS(p + Vector3.up * h * 0.2f, q, new Vector3(trunkR * 2f, h * 0.2f, trunkR * 2f)), m.bark);
        float baseR = h * 0.17f;
        for (int i = 0; i < 4; i++)
        {
            float t = i / 4f;
            float tierY = h * (0.25f + 0.18f * i);
            float tierH = h * (0.42f - 0.06f * i);
            float r = baseR * (1f - t * 0.55f);
            b.Add(coneMesh, Matrix4x4.TRS(p + q * (Vector3.up * tierY), q, new Vector3(r * 2f, tierH, r * 2f)), m.needles);
        }
    }

    private static void Broadleaf(Batch b, Vector3 p, float h, System.Random rng, Mats m)
    {
        Quaternion q = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
        float trunkR = h * 0.035f;
        b.Add(cylinderMesh, Matrix4x4.TRS(p + Vector3.up * h * 0.3f, q, new Vector3(trunkR * 2f, h * 0.3f, trunkR * 2f)), m.bark);
        for (int i = 0; i < 4; i++)
        {
            Vector3 offset = new Vector3(Jitter(rng, h * 0.15f), h * (0.62f + 0.1f * (i % 2)), Jitter(rng, h * 0.15f));
            float s = h * (0.38f + (float)rng.NextDouble() * 0.12f);
            b.Add(sphereMesh, Matrix4x4.TRS(p + offset, q, new Vector3(s, s * 0.8f, s)), m.leaves);
        }
    }

    // ------------------------------------------------------------------ streetlights (left side)

    private static void BuildStreetLights(Transform g, Mats m)
    {
        float x = -(RoadHalf + 0.15f + WalkWidth - 0.3f);
        int index = 0;
        for (float z = 6f; z < RoadEndZ - 20f; z += 52f, index++)
        {
            bool dead = index % 3 == 2;          // every third one is out
            bool flicker = index == 1;           // and one is failing
            Transform light = Group(g, dead ? "Streetlight (dead)" : flicker ? "Streetlight (flickering)" : "Streetlight");
            light.localPosition = new Vector3(x, 0f, z);
            Cylinder(light, "Pole", new Vector3(0f, 3f, 0f), new Vector3(0.16f, 3f, 0.16f), m.metal);
            Block(light, "Arm", new Vector3(0.7f, 5.9f, 0f), new Vector3(1.5f, 0.09f, 0.09f), m.metal, false);
            Block(light, "Head", new Vector3(1.45f, 5.85f, 0f), new Vector3(0.6f, 0.14f, 0.32f), m.metal, false);
            GameObject lens = Block(light, "Lens", new Vector3(1.45f, 5.77f, 0f), new Vector3(0.5f, 0.02f, 0.26f), dead ? m.lampDead : m.lampGlow, false);
            if (dead)
                continue;
            Light spot = Spot(light, "Light", new Vector3(1.45f, 5.7f, 0f), 125f, 16f, 3.2f, new Color(1f, 0.74f, 0.45f));
            if (flicker)
            {
                LightFlicker f = light.gameObject.AddComponent<LightFlicker>();
                SetRef(f, "target", spot);
                SetRef(f, "glow", lens.GetComponent<Renderer>());
            }
        }
    }

    // ------------------------------------------------------------------ electrical poles (right side)

    private static void BuildPoles(Transform g, Mats m, System.Random rng)
    {
        float x = RoadHalf + 0.15f + WalkWidth + 0.8f;
        const float spacing = 38f;
        const float poleHeight = 9.5f;
        float[] wireOffsets = { -1.1f, 0f, 1.1f };
        var poles = new Batch();
        var wires = new Batch();
        Vector3? previousTop = null;
        Quaternion previousLean = Quaternion.identity;
        for (float z = HouseFrontZ + 4f; z < RoadEndZ; z += spacing)
        {
            Quaternion lean = Quaternion.Euler(Jitter(rng, 1.5f), 0f, Jitter(rng, 1.5f));
            Vector3 basePos = new Vector3(x, 0f, z);
            poles.Add(cylinderMesh, Matrix4x4.TRS(basePos + lean * (Vector3.up * poleHeight * 0.5f), lean, new Vector3(0.28f, poleHeight * 0.5f, 0.28f)), m.poleWood);
            Vector3 top = basePos + lean * (Vector3.up * (poleHeight - 0.6f));
            poles.Add(cubeMesh, Matrix4x4.TRS(top, lean, new Vector3(2.6f, 0.14f, 0.14f)), m.poleWood);   // crossarm (across the road)
            foreach (float o in wireOffsets)
                poles.Add(cylinderMesh, Matrix4x4.TRS(top + lean * new Vector3(o, 0.14f, 0f), lean, new Vector3(0.07f, 0.08f, 0.07f)), m.darkMetal);
            if (z < HouseFrontZ + 40f)   // a transformer on the pole nearest the house
                poles.Add(cylinderMesh, Matrix4x4.TRS(top + lean * new Vector3(0f, -1.3f, -0.35f), lean, new Vector3(0.55f, 0.45f, 0.55f)), m.darkMetal);

            if (previousTop.HasValue)
                foreach (float o in wireOffsets)
                    Wire(wires, previousTop.Value + previousLean * new Vector3(o, 0.2f, 0f), top + lean * new Vector3(o, 0.2f, 0f), 0.8f, m.wire);
            previousTop = top;
            previousLean = lean;
        }
        // Service drop from the first pole to the house.
        Wire(wires, new Vector3(x, poleHeight - 0.8f, HouseFrontZ + 4f), new Vector3(-1.2f, 5.6f, HouseFrontZ - 0.1f), 0.6f, m.wire);
        poles.Flush(g, "Poles", true);
        wires.Flush(g, "Wires", false);
    }

    /// <summary>A sagging wire between a and b, as short straight pieces along a parabola.</summary>
    private static void Wire(Batch b, Vector3 a, Vector3 c, float sag, Material mat)
    {
        const int pieces = 8;
        Vector3 previous = a;
        for (int i = 1; i <= pieces; i++)
        {
            float t = i / (float)pieces;
            Vector3 p = Vector3.Lerp(a, c, t) + Vector3.down * (sag * 4f * t * (1f - t));
            Vector3 d = p - previous;
            b.Add(cylinderMesh, Matrix4x4.TRS((p + previous) * 0.5f, Quaternion.FromToRotation(Vector3.up, d.normalized),
                new Vector3(0.025f, d.magnitude * 0.5f, 0.025f)), mat);
            previous = p;
        }
    }

    // ------------------------------------------------------------------ bus stop

    private static void BuildBusStop(Transform g, Mats m)
    {
        // On the right sidewalk, facing the road, a little crooked. Nothing else around it.
        Transform stop = g;
        stop.localPosition = new Vector3(RoadHalf + 0.15f + WalkWidth - 0.1f, 0f, BusStopZ);
        stop.localRotation = Quaternion.Euler(0f, -90f + 4f, 2.5f);   // local +Z faces the road (-X); slightly askew
        // Local frame: X along the road, Z toward the road, Y up.
        Block(stop, "Back panel", new Vector3(0f, 1.25f, -0.7f), new Vector3(3f, 2f, 0.04f), m.shelterGlass, true);
        Block(stop, "Side panel", new Vector3(-1.48f, 1.25f, 0f), new Vector3(0.04f, 2f, 1.4f), m.shelterGlass, true);
        Block(stop, "Roof", new Vector3(0f, 2.45f, 0f), new Vector3(3.2f, 0.08f, 1.6f), m.shelterFrame, false);
        foreach (float px in new[] { -1.5f, 1.5f })
        foreach (float pz in new[] { -0.7f, 0.7f })
            Block(stop, "Post", new Vector3(px, 1.2f, pz), new Vector3(0.06f, 2.4f, 0.06f), m.shelterFrame, false);
        Block(stop, "Bench seat", new Vector3(0.2f, 0.45f, -0.45f), new Vector3(2f, 0.05f, 0.36f), m.doorWood, false);
        Block(stop, "Bench leg", new Vector3(-0.6f, 0.22f, -0.45f), new Vector3(0.05f, 0.44f, 0.3f), m.shelterFrame, false);
        Block(stop, "Bench leg", new Vector3(1f, 0.22f, -0.45f), new Vector3(0.05f, 0.44f, 0.3f), m.shelterFrame, false);
        Block(stop, "Timetable (blank)", new Vector3(0.9f, 1.5f, -0.66f), new Vector3(0.6f, 0.8f, 0.01f), m.walk, false);

        // Sign on its own pole at the curb.
        Cylinder(stop, "Sign pole", new Vector3(2.1f, 1.4f, 1.5f), new Vector3(0.07f, 1.4f, 0.07f), m.metal);
        Block(stop, "Sign", new Vector3(2.1f, 2.65f, 1.5f), new Vector3(0.55f, 0.4f, 0.03f), m.sign, false);
        Label(stop, "Sign text", "BUS STOP", new Vector3(2.1f, 2.65f, 1.53f), new Vector2(0.5f, 0.12f), Color.white);
        Label(stop, "Route text", "ROUTE 0", new Vector3(2.1f, 2.53f, 1.53f), new Vector2(0.35f, 0.06f), Color.white);

        // One failing fluorescent tube under the roof.
        GameObject tube = Block(stop, "Tube", new Vector3(0f, 2.39f, -0.2f), new Vector3(1.2f, 0.04f, 0.06f), m.tubeGlow, false);
        GameObject lightObject = new GameObject("Tube light");
        lightObject.transform.SetParent(stop, false);
        lightObject.transform.localPosition = new Vector3(0f, 2.2f, 0f);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 6f;
        light.intensity = 1.6f;
        light.color = new Color(0.8f, 1f, 0.88f);
        light.shadows = LightShadows.None;
        LightFlicker flicker = stop.gameObject.AddComponent<LightFlicker>();
        SetRef(flicker, "target", light);
        SetRef(flicker, "glow", tube.GetComponent<Renderer>());
    }

    // ------------------------------------------------------------------ house

    private static void BuildHouse(Transform g, Mats m)
    {
        // Two-storey house on the left, attached garage on the right with its door open (where the player walked out).
        float back = HouseFrontZ - 10f;
        float houseL = -12f, houseR = -1f, houseH = 6.4f;
        float garageL = -1f, garageR = 8.5f, garageH = 3.5f;
        float houseMidX = (houseL + houseR) * 0.5f, garageMidX = (garageL + garageR) * 0.5f;
        float depthMid = (HouseFrontZ + back) * 0.5f;

        Block(g, "House", new Vector3(houseMidX, houseH * 0.5f, depthMid), new Vector3(houseR - houseL, houseH, 10f), m.siding);
        Gable(g, "House roof", new Vector3(houseMidX, houseH, depthMid), houseR - houseL + 0.6f, 10.6f, 2.6f, m.roof);

        // Garage walls around an open doorway (6 m wide, 2.7 m tall), dark inside.
        float doorL = garageMidX - 3f, doorR = garageMidX + 3f, doorH = 2.7f;
        Block(g, "Garage back", new Vector3(garageMidX, garageH * 0.5f, back + 0.1f), new Vector3(garageR - garageL, garageH, 0.2f), m.siding);
        Block(g, "Garage side", new Vector3(garageR - 0.1f, garageH * 0.5f, depthMid), new Vector3(0.2f, garageH, 10f), m.siding);
        Block(g, "Garage front left", new Vector3((garageL + doorL) * 0.5f, garageH * 0.5f, HouseFrontZ - 0.1f), new Vector3(doorL - garageL, garageH, 0.2f), m.siding);
        Block(g, "Garage front right", new Vector3((doorR + garageR) * 0.5f, garageH * 0.5f, HouseFrontZ - 0.1f), new Vector3(garageR - doorR, garageH, 0.2f), m.siding);
        Block(g, "Garage header", new Vector3(garageMidX, (doorH + garageH) * 0.5f, HouseFrontZ - 0.1f), new Vector3(doorR - doorL, garageH - doorH, 0.2f), m.siding);
        Block(g, "Garage ceiling", new Vector3(garageMidX, garageH - 0.1f, depthMid), new Vector3(garageR - garageL, 0.2f, 10f), m.garageDark, false);
        Block(g, "Garage interior", new Vector3(garageMidX, garageH * 0.5f, back + 0.25f), new Vector3(garageR - garageL - 0.4f, garageH, 0.05f), m.garageDark, false);
        Block(g, "Garage floor", new Vector3(garageMidX, 0.01f, depthMid), new Vector3(garageR - garageL, 0.02f, 10f), m.concrete, false);
        Block(g, "Rolled-up door", new Vector3(garageMidX, garageH - 0.35f, HouseFrontZ - 2.6f), new Vector3(6f, 0.08f, 5f), m.doorWood, false);
        Gable(g, "Garage roof", new Vector3(garageMidX, garageH, depthMid), garageR - garageL + 0.6f, 10.6f, 1.6f, m.roof);
        // A dim bulb left on inside.
        PointLight(g, "Garage bulb", new Vector3(garageMidX, garageH - 0.5f, depthMid), 7f, 1.2f, new Color(1f, 0.8f, 0.55f));

        // Front: door, porch light, windows (one lit upstairs).
        float front = HouseFrontZ - 0.02f;
        Block(g, "Front door", new Vector3(-3.2f, 1.05f, front), new Vector3(1f, 2.1f, 0.08f), m.doorWood, false);
        Block(g, "Door trim", new Vector3(-3.2f, 1.1f, front + 0.01f), new Vector3(1.2f, 2.3f, 0.04f), m.trim, false);
        Block(g, "Porch step", new Vector3(-3.2f, 0.09f, HouseFrontZ + 0.5f), new Vector3(1.8f, 0.18f, 1f), m.concrete);
        Block(g, "Porch lamp", new Vector3(-2.4f, 2.2f, front - 0.06f), new Vector3(0.14f, 0.22f, 0.12f), m.lampGlow, false);
        PointLight(g, "Porch light", new Vector3(-2.4f, 2.2f, HouseFrontZ + 0.5f), 5f, 0.9f, new Color(1f, 0.75f, 0.45f));
        Window(g, new Vector3(-9.5f, 1.6f, front), m.glassDark, m);
        Window(g, new Vector3(-6.2f, 1.6f, front), m.glassDark, m);
        Window(g, new Vector3(-9.5f, 4.6f, front), m.glassDark, m);
        Window(g, new Vector3(-6.2f, 4.6f, front), m.glassLit, m);   // someone's home
        Window(g, new Vector3(-2.8f, 4.6f, front), m.glassDark, m);

        // Driveway from the garage out to the road, and a little lawn.
        Block(g, "Driveway", new Vector3(garageMidX, -0.08f, (HouseFrontZ + RoadStartZ) * 0.5f), new Vector3(6.2f, 0.2f, RoadStartZ - HouseFrontZ + 0.2f), m.concrete);
        Block(g, "Front walk", new Vector3(-3.2f, -0.08f, (HouseFrontZ + RoadStartZ) * 0.5f), new Vector3(1.2f, 0.2f, RoadStartZ - HouseFrontZ), m.walk);
        Block(g, "Lawn", new Vector3(-2f, -0.1f, RoadStartZ - 10f), new Vector3(28f, 0.2f, 20f), m.verge);
        // The road ends in a broad turnaround in front of the house.
        Block(g, "Turnaround", new Vector3(0f, -0.095f, RoadStartZ - 1.5f), new Vector3(16f, 0.2f, 3f), m.asphalt);

        // Mailbox at the end of the driveway.
        Block(g, "Mailbox post", new Vector3(garageR - 0.8f, 0.55f, RoadStartZ - 0.3f), new Vector3(0.09f, 1.1f, 0.09f), m.poleWood);
        Block(g, "Mailbox", new Vector3(garageR - 0.8f, 1.2f, RoadStartZ - 0.3f), new Vector3(0.2f, 0.2f, 0.46f), m.darkMetal, false);
    }

    private static void Window(Transform g, Vector3 center, Material glass, Mats m)
    {
        Block(g, "Window frame", center + new Vector3(0f, 0f, 0.01f), new Vector3(1.4f, 1.6f, 0.05f), m.trim, false);
        Block(g, "Window", center, new Vector3(1.2f, 1.4f, 0.06f), glass, false);
    }

    /// <summary>A gable roof: two sloped slabs meeting at a ridge running along X.</summary>
    private static void Gable(Transform g, string name, Vector3 eaveCenter, float width, float depth, float rise, Material mat)
    {
        float half = depth * 0.5f;
        float slope = Mathf.Sqrt(half * half + rise * rise);
        float angle = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
        GameObject frontSlab = Block(g, name + " front", eaveCenter + new Vector3(0f, rise * 0.5f, half * 0.5f), new Vector3(width, 0.15f, slope), mat, false);
        frontSlab.transform.localRotation = Quaternion.Euler(angle, 0f, 0f);
        GameObject backSlab = Block(g, name + " back", eaveCenter + new Vector3(0f, rise * 0.5f, -half * 0.5f), new Vector3(width, 0.15f, slope), mat, false);
        backSlab.transform.localRotation = Quaternion.Euler(-angle, 0f, 0f);
        // Gable ends, as thin wedges approximated by a squashed, rotated cube.
        foreach (float sx in new[] { -1f, 1f })
        {
            GameObject end = Block(g, name + " gable end", eaveCenter + new Vector3(sx * (width * 0.5f - 0.35f), rise * 0.35f, 0f), new Vector3(0.1f, rise * 0.7f, depth * 0.5f), mat, false);
            end.transform.localRotation = Quaternion.identity;
        }
    }

    // ------------------------------------------------------------------ bounds, camera, atmosphere

    private static void BuildBounds(Transform g)
    {
        // Keep a walking player on the road, sidewalks and verges, and in front of the house.
        float edge = ForestEdge - 0.3f;
        float length = RoadEndZ - RoadStartZ;
        float mid = (RoadStartZ + RoadEndZ) * 0.5f;
        Wall(g, "Left", new Vector3(-edge, 2f, mid), new Vector3(0.3f, 4f, length));
        Wall(g, "Right", new Vector3(edge, 2f, mid), new Vector3(0.3f, 4f, length));
        Wall(g, "Far end", new Vector3(0f, 2f, RoadEndZ - 5f), new Vector3(edge * 2f, 4f, 0.3f));
        Wall(g, "House yard left", new Vector3(-13f, 2f, -18.5f), new Vector3(0.3f, 4f, 19f));
        Wall(g, "House yard right", new Vector3(10f, 2f, -18.5f), new Vector3(0.3f, 4f, 19f));
        Wall(g, "Behind house", new Vector3(-1.5f, 2f, -27.8f), new Vector3(23f, 4f, 0.3f));
        Wall(g, "Yard to forest left", new Vector3(-(13f + edge) * 0.5f, 2f, RoadStartZ + 2f), new Vector3(13f - edge, 4f, 0.3f));
        Wall(g, "Yard to forest right", new Vector3((10f + edge) * 0.5f, 2f, RoadStartZ + 2f), new Vector3(10f - edge, 4f, 0.3f));
    }

    private static void SetUpCameraAndLight(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.TryGetComponent(out Camera cam))
            {
                // End of the driveway, eye height, looking down the road away from the house.
                root.transform.SetPositionAndRotation(new Vector3(2.5f, 1.7f, RoadStartZ + 2f), Quaternion.Euler(4f, -4f, 0f));
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f);
                cam.farClipPlane = 250f;
            }
            if (root.TryGetComponent(out Light light) && light.type == LightType.Directional)
            {
                light.intensity = 0.12f;
                light.color = new Color(0.55f, 0.65f, 1f);
                light.shadows = LightShadows.None;
                root.transform.rotation = Quaternion.Euler(35f, 150f, 0f);
            }
        }
    }

    private static void SetUpAtmosphere()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.03f;   // clear for ~20 m, mostly gone by ~50 m, nothing past ~70 m
        RenderSettings.fogColor = new Color(0.01f, 0.012f, 0.02f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.035f, 0.04f, 0.055f);
        RenderSettings.skybox = null;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
    }

    // ------------------------------------------------------------------ mesh batching

    /// <summary>Collects many small mesh copies per material and writes them out as a few merged objects.</summary>
    private class Batch
    {
        private readonly Dictionary<Material, List<CombineInstance>> parts = new Dictionary<Material, List<CombineInstance>>();

        public void Add(Mesh mesh, Matrix4x4 matrix, Material material)
        {
            if (!parts.TryGetValue(material, out List<CombineInstance> list))
                parts[material] = list = new List<CombineInstance>();
            list.Add(new CombineInstance { mesh = mesh, transform = matrix });
        }

        public void Flush(Transform parent, string name, bool collider)
        {
            foreach (KeyValuePair<Material, List<CombineInstance>> kv in parts)
            {
                var mesh = new Mesh { name = $"{name} ({kv.Key.name})", indexFormat = IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.tangents = null;   // not needed (no normal maps) and keeps the scene file smaller
                mesh.uv2 = null;
                mesh.RecalculateBounds();
                GameObject go = new GameObject(parts.Count > 1 ? $"{name} - {kv.Key.name}" : name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
                go.isStatic = true;
                if (collider)
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            parts.Clear();
        }
    }

    /// <summary>
    /// Low-poly stand-ins for the built-in primitives (same sizes: cylinder radius 0.5 from y -1 to 1, sphere
    /// radius 0.5, cone radius 0.5 from y 0 to 1), so a thousand trees stay small in the scene file and cheap to draw.
    /// </summary>
    private static void LoadMeshes()
    {
        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cubeMesh = temp.GetComponent<MeshFilter>().sharedMesh;
        Object.DestroyImmediate(temp);
        cylinderMesh = Lathe("Prism", new[] { new Vector2(0.5f, -1f), new Vector2(0.5f, 1f) }, 7, false);
        coneMesh = Lathe("Cone", new[] { new Vector2(0.5f, 0f), new Vector2(0f, 1f) }, 9, true);
        var ring = new List<Vector2>();
        for (int i = 0; i <= 5; i++)
        {
            float a = Mathf.PI * i / 5f;
            ring.Add(new Vector2(Mathf.Sin(a) * 0.5f, -Mathf.Cos(a) * 0.5f));
        }
        sphereMesh = Lathe("Blob", ring.ToArray(), 8, false);
    }

    /// <summary>
    /// Spins a profile (x = radius, y = height) around the Y axis. Faces don't share vertices, so it shades
    /// flat (a faceted, low-poly look). capBottom closes the first ring with a disc.
    /// </summary>
    private static Mesh Lathe(string name, Vector2[] profile, int sides, bool capBottom)
    {
        var vertices = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        for (int s = 0; s < sides; s++)
        {
            float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
            for (int i = 0; i < profile.Length - 1; i++)
            {
                Vector2 p = profile[i], q = profile[i + 1];
                Vector3 v00 = new Vector3(Mathf.Cos(a0) * p.x, p.y, Mathf.Sin(a0) * p.x);
                Vector3 v10 = new Vector3(Mathf.Cos(a1) * p.x, p.y, Mathf.Sin(a1) * p.x);
                Vector3 v01 = new Vector3(Mathf.Cos(a0) * q.x, q.y, Mathf.Sin(a0) * q.x);
                Vector3 v11 = new Vector3(Mathf.Cos(a1) * q.x, q.y, Mathf.Sin(a1) * q.x);
                int b = vertices.Count;
                vertices.Add(v00); vertices.Add(v10); vertices.Add(v01); vertices.Add(v11);
                float u0 = s / (float)sides, u1 = (s + 1) / (float)sides;
                uvs.Add(new Vector2(u0, p.y)); uvs.Add(new Vector2(u1, p.y)); uvs.Add(new Vector2(u0, q.y)); uvs.Add(new Vector2(u1, q.y));
                // Outward-facing winding (Unity is clockwise-front).
                if (p.x > 0f) { triangles.Add(b); triangles.Add(b + 2); triangles.Add(b + 1); }
                if (q.x > 0f) { triangles.Add(b + 1); triangles.Add(b + 2); triangles.Add(b + 3); }
            }
            if (capBottom)
            {
                Vector2 p = profile[0];
                int b = vertices.Count;
                vertices.Add(new Vector3(0f, p.y, 0f));
                vertices.Add(new Vector3(Mathf.Cos(a0) * p.x, p.y, Mathf.Sin(a0) * p.x));
                vertices.Add(new Vector3(Mathf.Cos(a1) * p.x, p.y, Mathf.Sin(a1) * p.x));
                uvs.Add(new Vector2(0.5f, 0.5f)); uvs.Add(Vector2.zero); uvs.Add(Vector2.right);
                triangles.Add(b); triangles.Add(b + 1); triangles.Add(b + 2);
            }
        }
        var mesh = new Mesh { name = name };
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // ------------------------------------------------------------------ pieces

    private static float Jitter(System.Random rng, float amount) => ((float)rng.NextDouble() * 2f - 1f) * amount;

    private static Transform Group(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static GameObject Block(Transform parent, string name, Vector3 position, Vector3 size, Material material, bool collider = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!collider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static GameObject Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material, bool collider = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        if (!collider)
            Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    private static void Wall(Transform parent, string name, Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    private static Light Spot(Transform parent, string name, Vector3 position, float angle, float range, float intensity, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // straight down
        Light light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * 0.4f;
        light.range = range;
        light.intensity = intensity;
        light.color = color;
        light.shadows = LightShadows.None;
        return light;
    }

    private static void PointLight(Transform parent, string name, Vector3 position, float range, float intensity, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = range;
        light.intensity = intensity;
        light.color = color;
        light.shadows = LightShadows.None;
    }

    private static void Label(Transform parent, string name, string text, Vector3 position, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // TextMeshPro reads toward -Z; flip to face the road (+Z)
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.rectTransform.sizeDelta = size;
        tmp.text = text;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.01f;
        tmp.fontSizeMax = 10f;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
    }

    private static void SetRef(Object target, string property, Object value)
    {
        SerializedObject so = new SerializedObject(target);
        so.FindProperty(property).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ materials

    private static Mats MakeMaterials()
    {
        EnsureFolder(MaterialFolder);
        EnsureFolder(ArtFolder);
        Texture2D asphaltTex = NoiseTexture("Asphalt", new Color(0.13f, 0.13f, 0.14f), 0.07f, 24f, 0.12f);
        Texture2D concreteTex = NoiseTexture("Concrete", new Color(0.46f, 0.45f, 0.43f), 0.10f, 6f, 0.05f);
        Texture2D grassTex = NoiseTexture("Grass", new Color(0.09f, 0.14f, 0.06f), 0.14f, 10f, 0.25f);
        Texture2D floorTex = NoiseTexture("ForestFloor", new Color(0.08f, 0.07f, 0.05f), 0.15f, 12f, 0.3f);
        Texture2D barkTex = NoiseTexture("Bark", new Color(0.14f, 0.10f, 0.08f), 0.15f, 14f, 0.2f);
        Texture2D needleTex = NoiseTexture("Needles", new Color(0.04f, 0.08f, 0.05f), 0.18f, 18f, 0.35f);
        Texture2D sidingTex = NoiseTexture("Siding", new Color(0.36f, 0.35f, 0.33f), 0.06f, 4f, 0.05f);

        return new Mats
        {
            asphalt = Lit("Road Asphalt", Color.white, asphaltTex, new Vector2(2f, 60f), 0f, 0.25f),
            line = Lit("Road Line", new Color(0.55f, 0.46f, 0.16f), null, Vector2.one, 0f, 0.3f),
            walk = Lit("Sidewalk", Color.white, concreteTex, new Vector2(1f, 120f), 0f, 0.12f),
            curb = Lit("Curb", new Color(0.8f, 0.8f, 0.78f), concreteTex, new Vector2(1f, 200f), 0f, 0.1f),
            verge = Lit("Verge Grass", Color.white, grassTex, new Vector2(1f, 80f), 0f, 0.05f),
            forestFloor = Lit("Forest Floor", Color.white, floorTex, new Vector2(30f, 120f), 0f, 0.05f),
            bark = Lit("Tree Bark", Color.white, barkTex, new Vector2(1f, 4f), 0f, 0.05f),
            needles = Lit("Pine Needles", Color.white, needleTex, Vector2.one, 0f, 0.08f),
            leaves = Lit("Dark Leaves", new Color(0.9f, 1f, 0.85f), needleTex, Vector2.one, 0f, 0.1f),
            bush = Lit("Undergrowth", new Color(0.8f, 0.9f, 0.75f), needleTex, Vector2.one, 0f, 0.08f),
            poleWood = Lit("Pole Wood", new Color(0.22f, 0.17f, 0.12f), barkTex, new Vector2(1f, 6f), 0f, 0.08f),
            metal = Lit("Lamp Metal", new Color(0.25f, 0.26f, 0.27f), null, Vector2.one, 0.6f, 0.4f),
            darkMetal = Lit("Dark Metal", new Color(0.08f, 0.08f, 0.09f), null, Vector2.one, 0.5f, 0.35f),
            wire = Lit("Wire", new Color(0.03f, 0.03f, 0.03f), null, Vector2.one, 0.2f, 0.3f),
            lampGlow = Glow("Lamp Glow", new Color(1f, 0.74f, 0.45f), 3f),
            lampDead = Lit("Lamp Dead", new Color(0.2f, 0.19f, 0.17f), null, Vector2.one, 0f, 0.6f),
            siding = Lit("House Siding", Color.white, sidingTex, new Vector2(3f, 2f), 0f, 0.1f),
            trim = Lit("House Trim", new Color(0.55f, 0.54f, 0.5f), null, Vector2.one, 0f, 0.2f),
            roof = Lit("Roof Shingles", new Color(0.09f, 0.09f, 0.1f), asphaltTex, new Vector2(4f, 4f), 0f, 0.15f),
            glassDark = Lit("Window Dark", new Color(0.02f, 0.025f, 0.03f), null, Vector2.one, 0.2f, 0.9f),
            glassLit = Glow("Window Lit", new Color(0.9f, 0.7f, 0.4f), 0.8f),
            doorWood = Lit("Door Wood", new Color(0.25f, 0.17f, 0.11f), barkTex, Vector2.one, 0f, 0.2f),
            garageDark = Lit("Garage Inside", new Color(0.03f, 0.03f, 0.03f), null, Vector2.one, 0f, 0.05f),
            concrete = Lit("Driveway Concrete", Color.white, concreteTex, new Vector2(2f, 2f), 0f, 0.12f),
            shelterGlass = Lit("Shelter Panel", new Color(0.12f, 0.14f, 0.14f), null, Vector2.one, 0.3f, 0.85f),
            shelterFrame = Lit("Shelter Frame", new Color(0.16f, 0.17f, 0.17f), null, Vector2.one, 0.7f, 0.4f),
            sign = Lit("Sign Blue", new Color(0.05f, 0.12f, 0.3f), null, Vector2.one, 0.2f, 0.5f),
            tubeGlow = Glow("Tube Glow", new Color(0.85f, 1f, 0.9f), 2.5f),
        };
    }

    private static Material Lit(string name, Color color, Texture2D texture, Vector2 tiling, float metallic, float smoothness)
    {
        Material mat = LoadOrCreate(name, "Universal Render Pipeline/Lit", "Standard");
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (texture != null)
        {
            if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", texture); mat.SetTextureScale("_BaseMap", tiling); }
            if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", texture); mat.SetTextureScale("_MainTex", tiling); }
        }
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material Glow(string name, Color color, float intensity)
    {
        Material mat = Lit(name, color, null, Vector2.one, 0f, 0.5f);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", color * intensity);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material LoadOrCreate(string name, string shaderName, string fallbackShader)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find(shaderName) ?? Shader.Find(fallbackShader));
            AssetDatabase.CreateAsset(mat, path);
        }
        return mat;
    }

    private static Texture2D NoiseTexture(string name, Color color, float variation, float frequency, float speckle)
    {
        string path = $"{ArtFolder}/{name}.png";
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null)
            return existing;

        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        var random = new System.Random(name.GetHashCode());
        float offset = (float)random.NextDouble() * 100f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (float)x / size, v = (float)y / size;
            float n = TileablePerlin(u, v, frequency, offset) * 0.65f + TileablePerlin(u, v, frequency * 2f, offset + 37f) * 0.35f;
            float s = ((float)random.NextDouble() - 0.5f) * speckle;
            float k = 1f + (n - 0.5f) * 2f * variation + s * variation * 2f;
            tex.SetPixel(x, y, new Color(color.r * k, color.g * k, color.b * k));
        }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static float TileablePerlin(float u, float v, float frequency, float offset)
    {
        float a = Mathf.PerlinNoise(offset + u * frequency, offset + v * frequency);
        float b = Mathf.PerlinNoise(offset + (u - 1f) * frequency, offset + v * frequency);
        float c = Mathf.PerlinNoise(offset + u * frequency, offset + (v - 1f) * frequency);
        float d = Mathf.PerlinNoise(offset + (u - 1f) * frequency, offset + (v - 1f) * frequency);
        return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
    }

    private static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder))
            return;
        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
