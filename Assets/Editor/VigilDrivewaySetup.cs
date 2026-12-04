using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup for the Garage scene: Vigil > Build Driveway and Front Yard (Garage).
/// Builds a small night-time exterior in front of the garage door (+Z): a concrete driveway, a sidewalk,
/// a curb and a residential street, lawns with shrubs, trees, a mailbox and a trash bin, a light over
/// the garage door and one street light. A black dome surrounds the yard, so with the scene's
/// existing black fog everything fades into darkness after about 15 to 20 meters.
/// Everything goes under one root, "Exterior - Driveway and Yard". The garage door is not touched.
/// One Undo step. Save the scene afterwards. Running it again replaces the exterior.
/// The first time Unity compiles this with the Garage scene open, it builds the exterior by itself.
/// </summary>
[InitializeOnLoad]
public static class VigilDrivewaySetup
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string RootName = "Exterior - Driveway and Yard";
    private const string MaterialFolder = "Assets/Materials/Exterior";
    private const string ArtFolder = "Assets/Art/Exterior";

    // ---- layout (world space, meters). The garage door opening is x -3..3 in the front wall at z 4.6;
    // the garage floor top is y 0. Outside is +Z.
    private const float FrontWallZ = 4.7f;      // outer face of the garage front wall
    private const float DriveHalfWidth = 3.2f;
    private const float DriveEndZ = 13f;        // driveway meets the sidewalk
    private const float WalkEndZ = 14.4f;       // sidewalk meets the curb
    private const float CurbDepth = 0.15f;
    private const float StreetTopY = -0.15f;
    private const float StreetWidth = 6.6f;
    private const float YardHalfWidth = 25f;

    private struct Mats
    {
        public Material concrete, walk, asphalt, curb, grass, mulch, bark, leaves, shrub, metal, darkMetal,
            wood, binGreen, flagRed, lampGlow, stain, joint, sky;
    }

    static VigilDrivewaySetup()
    {
        string flag = "Vigil.Driveway.AutoBuilt.v1." + Application.dataPath.GetHashCode();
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
            if (GameObject.Find(RootName) == null)
                Build(active, false);
        };
    }

    [MenuItem("Vigil/Build Driveway and Front Yard (Garage)")]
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
            if (!EditorUtility.DisplayDialog("Vigil setup", "This builds the driveway in the Garage scene. Open it now?", "Open Garage", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(GarageScenePath, OpenSceneMode.Single);
        }
        Build(scene, true);
    }

    private static void Build(Scene scene, bool interactive)
    {
        GameObject existing = GameObject.Find(RootName);
        if (existing != null && interactive &&
            !EditorUtility.DisplayDialog("Vigil setup", "The driveway is already in the scene. Replace it?", "Replace", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Build Driveway and Front Yard");
        int undoGroup = Undo.GetCurrentGroup();
        if (existing != null)
            Undo.DestroyObjectImmediate(existing);

        Mats m = MakeMaterials();

        GameObject rootObject = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootObject, "Create exterior");
        Transform root = rootObject.transform;

        BuildGround(Group(root, "Ground"), m);
        BuildPlanting(Group(root, "Planting"), m);
        BuildProps(Group(root, "Props"), m);
        BuildLights(Group(root, "Lights"), m);
        BuildSky(root, m);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = rootObject;
        Debug.Log("Driveway and front yard built outside the garage door. Save the scene (Ctrl+S).", rootObject);
    }

    // ------------------------------------------------------------------ ground

    private static void BuildGround(Transform g, Mats m)
    {
        float driveLength = DriveEndZ - FrontWallZ;
        float driveMidZ = (FrontWallZ + DriveEndZ) * 0.5f;

        // Driveway slab, flush with the garage floor.
        Block(g, "Driveway", new Vector3(0f, -0.1f, driveMidZ), new Vector3(DriveHalfWidth * 2f, 0.2f, driveLength), m.concrete);
        // Control joints across the slab and one down the middle.
        for (float z = FrontWallZ + 2.8f; z < DriveEndZ - 0.5f; z += 2.8f)
            Block(g, "Driveway joint", new Vector3(0f, 0.001f, z), new Vector3(DriveHalfWidth * 2f, 0.002f, 0.02f), m.joint, false);
        Block(g, "Driveway joint", new Vector3(0f, 0.001f, driveMidZ), new Vector3(0.02f, 0.002f, driveLength), m.joint, false);
        // An old oil stain where a car used to sit.
        Disc(g, "Oil stain", new Vector3(0.5f, 0.0015f, FrontWallZ + 2.4f), new Vector2(1.1f, 0.8f), m.stain);
        Disc(g, "Oil drip", new Vector3(0.9f, 0.0016f, FrontWallZ + 3.1f), new Vector2(0.35f, 0.25f), m.stain);

        // Sidewalk running across the front of the property (the driveway crosses it).
        float walkMidZ = (DriveEndZ + WalkEndZ) * 0.5f;
        Block(g, "Sidewalk", new Vector3(0f, -0.1f, walkMidZ), new Vector3(YardHalfWidth * 2f, 0.2f, WalkEndZ - DriveEndZ), m.walk);
        for (float x = -YardHalfWidth + 1.5f; x < YardHalfWidth; x += 1.5f)
            Block(g, "Sidewalk joint", new Vector3(x, 0.001f, walkMidZ), new Vector3(0.02f, 0.002f, WalkEndZ - DriveEndZ), m.joint, false);

        // Curb, with a ramp where the driveway drops to the street.
        float curbZ = WalkEndZ + CurbDepth * 0.5f;
        float curbHeight = -StreetTopY;
        float sideLength = YardHalfWidth - DriveHalfWidth - 0.4f;
        Block(g, "Curb left", new Vector3(-(DriveHalfWidth + 0.4f + sideLength * 0.5f), -0.1f, curbZ), new Vector3(sideLength, 0.2f, CurbDepth), m.curb);
        Block(g, "Curb right", new Vector3(DriveHalfWidth + 0.4f + sideLength * 0.5f, -0.1f, curbZ), new Vector3(sideLength, 0.2f, CurbDepth), m.curb);
        GameObject ramp = Block(g, "Curb ramp", Vector3.zero, new Vector3(DriveHalfWidth * 2f + 0.8f, 0.05f, 0.4f), m.walk);
        float rampAngle = Mathf.Atan2(curbHeight, 0.4f) * Mathf.Rad2Deg;
        ramp.transform.localRotation = Quaternion.Euler(rampAngle, 0f, 0f);
        ramp.transform.localPosition = new Vector3(0f, StreetTopY * 0.5f - 0.025f, WalkEndZ + 0.18f);

        // Street.
        float streetStartZ = WalkEndZ + CurbDepth;
        float streetMidZ = streetStartZ + StreetWidth * 0.5f;
        Block(g, "Street", new Vector3(0f, StreetTopY - 0.1f, streetMidZ), new Vector3(YardHalfWidth * 2f, 0.2f, StreetWidth), m.asphalt);
        Disc(g, "Manhole cover", new Vector3(-2.5f, StreetTopY + 0.002f, streetMidZ + 0.6f), new Vector2(0.7f, 0.7f), m.darkMetal);
        Block(g, "Storm drain grate", new Vector3(5.5f, StreetTopY + 0.002f, streetStartZ + 0.25f), new Vector3(0.9f, 0.004f, 0.4f), m.darkMetal, false);

        // Far side of the street: curb, sidewalk, lawn. Mostly lost in the fog, but it stops the street from ending in a hard edge.
        float farZ = streetStartZ + StreetWidth;
        Block(g, "Far curb", new Vector3(0f, -0.1f, farZ + CurbDepth * 0.5f), new Vector3(YardHalfWidth * 2f, 0.2f, CurbDepth), m.curb);
        Block(g, "Far sidewalk", new Vector3(0f, -0.1f, farZ + CurbDepth + 0.7f), new Vector3(YardHalfWidth * 2f, 0.2f, 1.4f), m.walk);
        float farLawnStart = farZ + CurbDepth + 1.4f;
        Block(g, "Far lawn", new Vector3(0f, -0.08f, farLawnStart + 10f), new Vector3(YardHalfWidth * 2f, 0.2f, 20f), m.grass);

        // Front lawns either side of the driveway, a touch above the concrete.
        float lawnWidth = YardHalfWidth - DriveHalfWidth;
        Block(g, "Lawn left", new Vector3(-(DriveHalfWidth + lawnWidth * 0.5f), -0.08f, driveMidZ), new Vector3(lawnWidth, 0.2f, driveLength), m.grass);
        Block(g, "Lawn right", new Vector3(DriveHalfWidth + lawnWidth * 0.5f, -0.08f, driveMidZ), new Vector3(lawnWidth, 0.2f, driveLength), m.grass);
        // Side yards past the garage walls, so the lawn doesn't stop at the front wall.
        Block(g, "Side yard left", new Vector3(-(4.8f + (YardHalfWidth - 4.8f) * 0.5f), -0.08f, FrontWallZ - 6f), new Vector3(YardHalfWidth - 4.8f, 0.2f, 12f), m.grass);
        Block(g, "Side yard right", new Vector3(4.8f + (YardHalfWidth - 4.8f) * 0.5f, -0.08f, FrontWallZ - 6f), new Vector3(YardHalfWidth - 4.8f, 0.2f, 12f), m.grass);

        // Mulch beds along the front of the house, either side of the garage door.
        Block(g, "Bed left", new Vector3(-6.4f, -0.06f, FrontWallZ + 0.6f), new Vector3(6.2f, 0.2f, 1.2f), m.mulch, false);
        Block(g, "Bed right", new Vector3(6.4f, -0.06f, FrontWallZ + 0.6f), new Vector3(6.2f, 0.2f, 1.2f), m.mulch, false);

        // Catch-all dirt underneath, in case anything peeks through a gap.
        Block(g, "Underground", new Vector3(0f, -0.45f, 15f), new Vector3(80f, 0.5f, 60f), m.mulch, false);
    }

    // ------------------------------------------------------------------ planting

    private static void BuildPlanting(Transform g, Mats m)
    {
        // Shrubs in the beds.
        Shrub(g, new Vector3(-4.3f, 0f, FrontWallZ + 0.55f), 0.9f, m);
        Shrub(g, new Vector3(-5.5f, 0f, FrontWallZ + 0.6f), 1.1f, m);
        Shrub(g, new Vector3(-7.0f, 0f, FrontWallZ + 0.55f), 0.95f, m);
        Shrub(g, new Vector3(4.3f, 0f, FrontWallZ + 0.55f), 0.9f, m);
        Shrub(g, new Vector3(5.6f, 0f, FrontWallZ + 0.6f), 1.05f, m);
        Shrub(g, new Vector3(7.1f, 0f, FrontWallZ + 0.55f), 0.9f, m);
        // A low hedge along the right property line.
        for (float z = FrontWallZ + 2f; z < DriveEndZ - 0.5f; z += 0.9f)
            Shrub(g, new Vector3(11.5f, 0f, z), 0.8f + Mathf.PerlinNoise(z, 0.3f) * 0.25f, m);

        Tree(g, "Front yard maple", new Vector3(-8.5f, 0f, 9.5f), 1f, m);
        Tree(g, "Front yard oak", new Vector3(9f, 0f, 7.5f), 1.15f, m);
        Tree(g, "Street tree", new Vector3(-14f, 0f, 12.2f), 0.9f, m);
        Tree(g, "Across the street", new Vector3(-4f, 0f, 25.5f), 1.1f, m);
        Tree(g, "Across the street", new Vector3(8f, 0f, 26.5f), 1f, m);
    }

    private static void Shrub(Transform parent, Vector3 basePos, float size, Mats m)
    {
        GameObject shrub = Ball(parent, "Shrub", basePos + Vector3.up * size * 0.38f, new Vector3(size, size * 0.8f, size * 0.9f), m.shrub);
        Ball(shrub.transform, "Shrub lump", new Vector3(0.25f, 0.15f, -0.1f), Vector3.one * 0.7f, m.shrub);
    }

    private static void Tree(Transform parent, string name, Vector3 basePos, float scale, Mats m)
    {
        GameObject tree = new GameObject(name);
        tree.transform.SetParent(parent, false);
        tree.transform.localPosition = basePos;
        tree.transform.localScale = Vector3.one * scale;

        Cylinder(tree.transform, "Trunk", new Vector3(0f, 1.4f, 0f), new Vector3(0.32f, 1.4f, 0.32f), m.bark);
        GameObject limb = Cylinder(tree.transform, "Limb", new Vector3(0.35f, 2.6f, 0f), new Vector3(0.14f, 0.6f, 0.14f), m.bark, false);
        limb.transform.localRotation = Quaternion.Euler(0f, 0f, -30f);

        Ball(tree.transform, "Canopy", new Vector3(0f, 3.7f, 0f), new Vector3(3.4f, 2.6f, 3.2f), m.leaves);
        Ball(tree.transform, "Canopy", new Vector3(0.9f, 3.3f, 0.4f), new Vector3(2.2f, 1.9f, 2.2f), m.leaves);
        Ball(tree.transform, "Canopy", new Vector3(-0.8f, 3.4f, -0.5f), new Vector3(2.4f, 2f, 2.3f), m.leaves);
        Ball(tree.transform, "Canopy", new Vector3(0.1f, 4.5f, -0.2f), new Vector3(2.2f, 1.6f, 2.1f), m.leaves);
    }

    // ------------------------------------------------------------------ props

    private static void BuildProps(Transform g, Mats m)
    {
        // Mailbox at the end of the driveway, on the right.
        GameObject mailbox = new GameObject("Mailbox");
        mailbox.transform.SetParent(g, false);
        mailbox.transform.localPosition = new Vector3(DriveHalfWidth + 0.6f, 0f, DriveEndZ - 0.35f);
        mailbox.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        Block(mailbox.transform, "Post", new Vector3(0f, 0.55f, 0f), new Vector3(0.09f, 1.1f, 0.09f), m.wood);
        Block(mailbox.transform, "Box", new Vector3(0f, 1.2f, 0f), new Vector3(0.48f, 0.2f, 0.2f), m.darkMetal);
        Cylinder(mailbox.transform, "Rounded top", new Vector3(0f, 1.3f, 0f), new Vector3(0.2f, 0.24f, 0.2f), m.darkMetal, false)
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Block(mailbox.transform, "Flag", new Vector3(0.05f, 1.36f, 0.11f), new Vector3(0.03f, 0.2f, 0.012f), m.flagRed, false);

        // Trash bin by the right edge of the driveway.
        GameObject bin = new GameObject("Trash bin");
        bin.transform.SetParent(g, false);
        bin.transform.localPosition = new Vector3(DriveHalfWidth - 0.45f, 0f, FrontWallZ + 1.6f);
        bin.transform.localRotation = Quaternion.Euler(0f, -12f, 0f);
        Block(bin.transform, "Body", new Vector3(0f, 0.5f, 0f), new Vector3(0.6f, 1f, 0.7f), m.binGreen);
        Block(bin.transform, "Lid", new Vector3(0f, 1.02f, 0.02f), new Vector3(0.64f, 0.05f, 0.76f), m.binGreen, false);
        Cylinder(bin.transform, "Wheel", new Vector3(-0.25f, 0.08f, -0.36f), new Vector3(0.16f, 0.03f, 0.16f), m.darkMetal, false)
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Cylinder(bin.transform, "Wheel", new Vector3(0.25f, 0.08f, -0.36f), new Vector3(0.16f, 0.03f, 0.16f), m.darkMetal, false)
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

        // A doormat-sized concrete step pad beside the right pier, like a side path.
        Block(g, "Stepping stone", new Vector3(5.3f, 0.005f, FrontWallZ + 2.2f), new Vector3(0.5f, 0.05f, 0.5f), m.walk, false);
        Block(g, "Stepping stone", new Vector3(5.9f, 0.005f, FrontWallZ + 3.0f), new Vector3(0.5f, 0.05f, 0.5f), m.walk, false);
        Block(g, "Stepping stone", new Vector3(6.4f, 0.005f, FrontWallZ + 3.9f), new Vector3(0.5f, 0.05f, 0.5f), m.walk, false);
    }

    // ------------------------------------------------------------------ lights

    private static void BuildLights(Transform g, Mats m)
    {
        // Light over the garage door, on the lintel. A downward spot so it lights the driveway but not the inside.
        Block(g, "Garage light fixture", new Vector3(0f, 3.3f, FrontWallZ + 0.06f), new Vector3(0.22f, 0.14f, 0.12f), m.darkMetal, false);
        Block(g, "Garage light bulb", new Vector3(0f, 3.22f, FrontWallZ + 0.12f), new Vector3(0.14f, 0.04f, 0.08f), m.lampGlow, false);
        Spot(g, "Garage light", new Vector3(0f, 3.15f, FrontWallZ + 0.2f), 50f, 100f, 9f, 2.2f, new Color(1f, 0.82f, 0.6f));

        // Street light on the left, at the edge of the lawn by the sidewalk.
        Vector3 pole = new Vector3(-6.5f, 0f, DriveEndZ - 0.25f);
        Cylinder(g, "Street light pole", pole + new Vector3(0f, 2.25f, 0f), new Vector3(0.14f, 2.25f, 0.14f), m.metal);
        Block(g, "Street light arm", pole + new Vector3(0f, 4.45f, 0.6f), new Vector3(0.08f, 0.08f, 1.2f), m.metal, false);
        Block(g, "Street light head", pole + new Vector3(0f, 4.4f, 1.25f), new Vector3(0.3f, 0.12f, 0.5f), m.metal, false);
        Block(g, "Street light lens", pole + new Vector3(0f, 4.33f, 1.25f), new Vector3(0.24f, 0.02f, 0.4f), m.lampGlow, false);
        Spot(g, "Street light", pole + new Vector3(0f, 4.3f, 1.25f), 8f, 120f, 9f, 2.6f, new Color(1f, 0.72f, 0.42f));
    }

    private static void Spot(Transform parent, string name, Vector3 position, float tiltFromDown, float angle, float range, float intensity, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        // Point straight down, then tip the beam out toward the street (+Z).
        go.transform.localRotation = Quaternion.Euler(90f - tiltFromDown, 0f, 0f);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = angle;
        light.innerSpotAngle = angle * 0.45f;
        light.range = range;
        light.intensity = intensity;
        light.color = color;
        light.shadows = LightShadows.None;   // the scene's shadow atlas is already full
    }

    // ------------------------------------------------------------------ sky

    /// <summary>
    /// A big black dome (inward-facing) over the yard, so the sky outside the door is night instead of the
    /// default daytime skybox. It sits far enough out that the fog turns it fully black anyway.
    /// </summary>
    private static void BuildSky(Transform root, Mats m)
    {
        Mesh dome = InvertedSphere();
        GameObject go = new GameObject("Night sky dome");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, 0f, 12f);
        go.transform.localScale = Vector3.one * 90f;
        go.AddComponent<MeshFilter>().sharedMesh = dome;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = m.sky;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private static Mesh InvertedSphere()
    {
        string path = $"{ArtFolder}/NightSkyDome.asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
            return existing;

        GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Mesh source = temp.GetComponent<MeshFilter>().sharedMesh;
        Mesh mesh = Object.Instantiate(source);
        Object.DestroyImmediate(temp);
        mesh.name = "NightSkyDome";
        int[] tris = mesh.triangles;
        for (int i = 0; i < tris.Length; i += 3)
            (tris[i + 1], tris[i + 2]) = (tris[i + 2], tris[i + 1]);
        mesh.triangles = tris;
        Vector3[] normals = mesh.normals;
        for (int i = 0; i < normals.Length; i++)
            normals[i] = -normals[i];
        mesh.normals = normals;
        EnsureFolder(ArtFolder);
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ------------------------------------------------------------------ pieces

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

    private static GameObject Ball(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }

    /// <summary>A flat ellipse lying on the ground (a squashed cylinder), for stains and covers.</summary>
    private static void Disc(Transform parent, string name, Vector3 position, Vector2 size, Material material)
    {
        GameObject go = Cylinder(parent, name, position, new Vector3(size.x, 0.001f, size.y), material, false);
        go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------ materials

    private static Mats MakeMaterials()
    {
        EnsureFolder(MaterialFolder);
        EnsureFolder(ArtFolder);

        Texture2D concreteTex = NoiseTexture("Concrete", new Color(0.52f, 0.51f, 0.48f), 0.10f, 6f, 0.05f);
        Texture2D asphaltTex = NoiseTexture("Asphalt", new Color(0.14f, 0.14f, 0.15f), 0.06f, 24f, 0.12f);
        Texture2D grassTex = NoiseTexture("Grass", new Color(0.13f, 0.20f, 0.08f), 0.12f, 10f, 0.25f);
        Texture2D mulchTex = NoiseTexture("Mulch", new Color(0.16f, 0.10f, 0.06f), 0.10f, 20f, 0.3f);
        Texture2D barkTex = NoiseTexture("Bark", new Color(0.20f, 0.14f, 0.10f), 0.12f, 14f, 0.2f);
        Texture2D leavesTex = NoiseTexture("Leaves", new Color(0.09f, 0.16f, 0.07f), 0.12f, 16f, 0.35f);

        return new Mats
        {
            concrete = Lit("Driveway Concrete", Color.white, concreteTex, new Vector2(4f, 6f), 0f, 0.45f),
            walk = Lit("Sidewalk Concrete", new Color(0.92f, 0.92f, 0.9f), concreteTex, new Vector2(12f, 1f), 0f, 0.45f),
            asphalt = Lit("Asphalt", Color.white, asphaltTex, new Vector2(10f, 2f), 0f, 0.72f),
            curb = Lit("Curb", new Color(0.85f, 0.85f, 0.83f), concreteTex, new Vector2(20f, 1f), 0f, 0.4f),
            grass = Lit("Lawn", Color.white, grassTex, new Vector2(8f, 3f), 0f, 0.05f),
            mulch = Lit("Mulch", Color.white, mulchTex, new Vector2(6f, 1f), 0f, 0.05f),
            bark = Lit("Bark", Color.white, barkTex, new Vector2(1f, 3f), 0f, 0.05f),
            leaves = Lit("Leaves", Color.white, leavesTex, Vector2.one, 0f, 0.1f),
            shrub = Lit("Shrub", new Color(0.85f, 0.95f, 0.85f), leavesTex, Vector2.one, 0f, 0.1f),
            metal = Lit("Pole Metal", new Color(0.28f, 0.29f, 0.30f), null, Vector2.one, 0.6f, 0.4f),
            darkMetal = Lit("Dark Metal", new Color(0.10f, 0.10f, 0.11f), null, Vector2.one, 0.5f, 0.35f),
            wood = Lit("Post Wood", new Color(0.30f, 0.22f, 0.15f), barkTex, Vector2.one, 0f, 0.1f),
            binGreen = Lit("Trash Bin", new Color(0.10f, 0.20f, 0.13f), null, Vector2.one, 0f, 0.35f),
            flagRed = Lit("Mailbox Flag", new Color(0.6f, 0.08f, 0.05f), null, Vector2.one, 0f, 0.3f),
            lampGlow = Glow("Lamp Glow", new Color(1f, 0.78f, 0.5f), 3f),
            stain = Lit("Oil Stain", new Color(0.12f, 0.12f, 0.12f), null, Vector2.one, 0f, 0.6f),
            joint = Lit("Concrete Joint", new Color(0.16f, 0.16f, 0.15f), null, Vector2.one, 0f, 0.1f),
            sky = Unlit("Night Sky", Color.black),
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

    private static Material Unlit(string name, Color color)
    {
        Material mat = LoadOrCreate(name, "Universal Render Pipeline/Unlit", "Unlit/Color");
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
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

    /// <summary>
    /// A tileable grayscale-ish noise texture tinted to color: a couple of octaves of Perlin noise plus
    /// fine speckle, so flat ground doesn't read as a single flat color. Saved as a PNG under ArtFolder.
    /// </summary>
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
            float n = TileablePerlin(u, v, frequency, offset) * 0.65f
                    + TileablePerlin(u, v, frequency * 2f, offset + 37f) * 0.35f;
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

    /// <summary>Perlin noise that wraps at u, v = 0..1, by blending the four shifted copies.</summary>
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
