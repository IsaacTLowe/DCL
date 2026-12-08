using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the living room: Vigil > Build Living Room.
/// Creates Assets/Scenes/LivingRoom.unity, a small open-plan living room and kitchen, the same way the Garage was put together:
/// the Low Poly Household pack's models (Assets/LivingRoom/Household, colors remapped to the shared "Pack - ..." materials
/// in Assets/Garage/Materials) inside room geometry built here (meshes saved in Assets/LivingRoom/RoomGeometry.asset).
///  - Oak plank floor, a tiled kitchen corner, warm plaster walls with skirting boards, a painted plaster ceiling with coving.
///  - Four doors: the front door (locked for now: ExitDoor, call Unlock() later), two locked placeholder doors that bang
///    (DoorRattle with door-rattle.wav), and the open basement door the player has just come up through from the boiler room.
///  - Dim: cold moonlight through the front windows, one warm floor lamp, a faint light over the kitchen sink, a glow up the
///    basement stairs, and rain outside.
///  - Player, crosshair and event system are copied from the Garage. The player starts at the top of the basement stairs.
/// The first time Unity compiles this (and the scene doesn't exist yet) it runs by itself. Running it from the menu
/// rebuilds the scene from scratch.
/// </summary>
[InitializeOnLoad]
public static class VigilLivingRoomSetup
{
    private const string ScenePath = "Assets/Scenes/LivingRoom.unity";
    private const string GaragePath = "Assets/Scenes/Garage.unity";
    private const string Root = "Assets/LivingRoom";
    private const string HouseholdFolder = Root + "/Household";
    private const string TextureFolder = Root + "/Textures";
    private const string MaterialFolder = Root + "/Materials";
    private const string GeometryPath = Root + "/RoomGeometry.asset";
    private const string PackMaterialFolder = "Assets/Garage/Materials";
    private const string RattleClipPath = "Assets/Audio/door-rattle.wav";

    // ---- layout (meters). Interior runs x 0..W, z 0..D. The front of the house (front door, windows) is the z = 0 wall.
    private const float W = 9f;
    private const float D = 7f;
    private const float H = 2.6f;          // ceiling height
    private const float T = 0.15f;         // wall thickness
    private const float KitchenX = 6f;     // tiled kitchen: x KitchenX..W, z KitchenZ..D
    private const float KitchenZ = 2.5f;
    private const float PackScale = 0.2f;  // the pack is modeled about 5x real size

    private enum Side { South, North, West, East }
    private enum Fit { Scale, Height, Width }

    private struct Opening
    {
        public Side side;
        public float center, width, bottom, top;
    }

    private static readonly List<Opening> openings = new List<Opening>();
    private static readonly List<Mesh> meshes = new List<Mesh>();
    private static Material plaster, ceiling, oak, tiles, trim, glass, stairWall, stairWood, threshold, lawn, filler;

    static VigilLivingRoomSetup()
    {
        string flag = "Vigil.LivingRoom.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            if (File.Exists(ScenePath) || !AssetDatabase.IsValidFolder(HouseholdFolder))
                return;
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Build Living Room")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Vigil setup",
                "Rebuild the living room from scratch? Changes made by hand in LivingRoom.unity will be lost.", "Rebuild", "Cancel"))
            return;
        Build();
    }

    // ------------------------------------------------------------------ build

    private static void Build()
    {
        openings.Clear();
        meshes.Clear();

        ConfigureImports();
        MakeMaterials();

        Scene previous = SceneManager.GetActiveScene();
        Scene existing = SceneManager.GetSceneByPath(ScenePath);
        if (existing.IsValid() && existing.isLoaded)
        {
            if (existing == previous)
            {
                EditorUtility.DisplayDialog("Vigil setup", "Open another scene first (the living room is rebuilt in the background).", "OK");
                return;
            }
            EditorSceneManager.CloseScene(existing, true);
        }

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);

        Transform shell = new GameObject("01 - Plaster walls, floors and ceiling").transform;
        Transform doorsGroup = new GameObject("02 - Doors and windows").transform;
        Transform living = new GameObject("03 - Living room").transform;
        Transform kitchen = new GameObject("04 - Kitchen").transform;
        Transform lights = new GameObject("05 - Dim lighting").transform;
        Transform outside = new GameObject("06 - Outside (rain)").transform;

        BuildDoorsAndWindows(doorsGroup, out float sinkX);
        BuildShell(shell);
        BuildStairwell(shell);
        BuildLivingRoom(living);
        BuildKitchen(kitchen, sinkX);
        BuildLighting(lights);
        BuildOutside(outside);
        CopyPlayerFromGarage(scene);
        VigilKitchenLightFixture.Build(scene);   // pendant + bulb so the sink light has a source

        SaveMeshes();
        EditorSceneManager.SaveScene(scene, ScenePath);
        AddToBuild(ScenePath, GaragePath);

        if (previous.IsValid() && previous.isLoaded)
            SceneManager.SetActiveScene(previous);
        EditorSceneManager.CloseScene(scene, true);
        AssetDatabase.SaveAssets();
        Debug.Log("Vigil living room built: Assets/Scenes/LivingRoom.unity (added to the build).");
    }

    // ------------------------------------------------------------------ imports and materials

    private static void ConfigureImports()
    {
        // Pack models: remap their embedded colors ("Brown", "White", ...) to the shared Pack materials the Garage uses.
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { HouseholdFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                continue;
            bool changed = false;
            var existingMap = importer.GetExternalObjectMap();
            foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (!(sub is Material embedded))
                    continue;
                Material pack = AssetDatabase.LoadAssetAtPath<Material>($"{PackMaterialFolder}/Pack - {embedded.name}.mat");
                if (pack == null)
                    continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                if (existingMap.TryGetValue(id, out Object current) && current == pack)
                    continue;
                importer.AddRemap(id, pack);
                changed = true;
            }
            if (changed)
                importer.SaveAndReimport();
        }

        // Textures: normal maps flagged as such, everything repeats.
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TextureFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti))
                continue;
            bool normal = path.EndsWith("_Normal.png");
            TextureImporterType want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType == want && ti.wrapMode == TextureWrapMode.Repeat && ti.anisoLevel == 4)
                continue;
            ti.textureType = want;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 4;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
    }

    private static void MakeMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder(Root, "Materials");

        // UVs are in meters, so tiling = 1 / (meters the texture covers).
        oak = Lit("Oak plank floor", Color.white, "OakPlanks", 0.5f, 0.35f, 0.7f);
        tiles = Lit("Kitchen floor tiles", Color.white, "KitchenTiles", 1f / 1.2f, 0.55f, 0.8f);
        plaster = Lit("Warm plaster walls", new Color(0.93f, 0.88f, 0.8f), "Plaster", 0.5f, 0.08f, 0.5f);
        ceiling = Lit("Painted plaster ceiling", new Color(0.97f, 0.96f, 0.93f), "Plaster", 0.35f, 0.05f, 0.3f);
        trim = Lit("Painted skirting and coving", new Color(0.88f, 0.86f, 0.82f), null, 1f, 0.35f, 0f);
        stairWall = Lit("Basement stairwell plaster", new Color(0.32f, 0.3f, 0.28f), "Plaster", 0.5f, 0.05f, 0.5f);
        stairWood = Lit("Worn stair treads", new Color(0.5f, 0.42f, 0.34f), "OakPlanks", 0.5f, 0.2f, 0.5f);
        threshold = Lit("Brass threshold strip", new Color(0.55f, 0.43f, 0.22f), null, 1f, 0.6f, 0f);
        threshold.SetFloat("_Metallic", 0.8f);
        filler = AssetDatabase.LoadAssetAtPath<Material>($"{PackMaterialFolder}/Pack - White.mat") ?? trim;
        lawn = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Exterior/Lawn.mat")
               ?? Lit("Night lawn", new Color(0.08f, 0.12f, 0.06f), null, 1f, 0.1f, 0f);

        // Window glass: transparent, so the moonlight comes in.
        string glassPath = MaterialFolder + "/Window glass.mat";
        glass = AssetDatabase.LoadAssetAtPath<Material>(glassPath);
        if (glass == null)
        {
            glass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(glass, glassPath);
        }
        glass.SetFloat("_Surface", 1f);
        glass.SetFloat("_Blend", 0f);
        glass.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        glass.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        glass.SetFloat("_ZWrite", 0f);
        glass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        glass.SetOverrideTag("RenderType", "Transparent");
        glass.renderQueue = (int)RenderQueue.Transparent;
        glass.SetColor("_BaseColor", new Color(0.5f, 0.6f, 0.7f, 0.16f));
        glass.SetFloat("_Smoothness", 0.95f);
        EditorUtility.SetDirty(glass);
    }

    private static Material Lit(string name, Color color, string texture, float tiling, float smoothness, float normalStrength)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", smoothness);
        m.SetFloat("_Metallic", 0f);
        if (texture != null)
        {
            Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texture}.png");
            Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TextureFolder}/{texture}_Normal.png");
            m.SetTexture("_BaseMap", albedo);
            m.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            if (normal != null && normalStrength > 0f)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", normalStrength);
                m.EnableKeyword("_NORMALMAP");
            }
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ doors and windows

    private static void BuildDoorsAndWindows(Transform g, out float sinkX)
    {
        AudioClip rattle = AssetDatabase.LoadAssetAtPath<AudioClip>(RattleClipPath);

        // 1. Front door, between the two front windows. Locked for now.
        GameObject front = PlaceDoor(g, "Front door (locked)", "Door A", Side.South, 2.6f, out Transform frontLeaf, out _);
        ExitDoor exit = front.AddComponent<ExitDoor>();
        var so = new SerializedObject(exit);
        so.FindProperty("panel").objectReferenceValue = frontLeaf;
        so.FindProperty("startsLocked").boolValue = true;
        so.FindProperty("winOnOpen").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();

        // 2 and 3. Placeholder doors (hallway, back hall). Locked; they bang when clicked.
        foreach (var (name, side, along) in new[]
                 {
                     ("Hallway door (locked placeholder)", Side.North, 2.2f),
                     ("Back hall door (locked placeholder)", Side.East, 1.2f),
                 })
        {
            GameObject door = PlaceDoor(g, name, "Door B", side, along, out _, out _);
            DoorRattle bang = door.AddComponent<DoorRattle>();
            var rso = new SerializedObject(bang);
            rso.FindProperty("rattleSound").objectReferenceValue = rattle;
            rso.ApplyModifiedPropertiesWithoutUndo();
        }

        // 4. The basement door the player came up through, standing open onto the stairs down to the boiler room.
        GameObject basement = PlaceDoor(g, "Basement door (open)", "Door C", Side.West, 5.5f, out Transform basementLeaf, out Bounds leafBounds);
        GameObject hinge = new GameObject("Hinge");
        hinge.transform.SetParent(basement.transform, false);
        hinge.transform.localPosition = new Vector3(leafBounds.min.x, 0f, leafBounds.center.z);
        basementLeaf.SetParent(hinge.transform, true);
        hinge.transform.localRotation = Quaternion.Euler(0f, 100f, 0f);   // swung open, away from the room, onto the landing

        // Windows: two at the front either side of the door, one over the kitchen sink (placed after the kitchen run is known).
        PlaceWindow(g, "Front window (small)", "Window A", Side.South, 1.0f, 0.9f);
        PlaceWindow(g, "Front window (wide)", "Window B", Side.South, 4.4f, 0.85f);

        // The kitchen run along the north wall: fridge, cupboard, sink. Work out where the sink lands for the window above it.
        float fridgeW = RawSize("Fridge A").x * PackScale;
        float cupboardW = RawSize("Cupboard B").x * PackScale;
        float sinkW = RawSize("Cupboard Sink").x * PackScale;
        sinkX = KitchenX + 0.05f + fridgeW + cupboardW + sinkW * 0.5f + 0.01f;
        PlaceWindow(g, "Kitchen window", "Window C", Side.North, sinkX, 1.15f);
    }

    private static GameObject PlaceDoor(Transform g, string name, string model, Side side, float along, out Transform leaf, out Bounds leafLocal)
    {
        GameObject door = Prop(g, name, model, Fit.Height, 2.05f, false, out Vector3 size, unpack: true);

        // The leaf is the narrower of the two parts (the other is the frame).
        Renderer[] parts = door.GetComponentsInChildren<Renderer>();
        Renderer leafRenderer = parts.OrderBy(r => r.bounds.size.x).First();
        leaf = leafRenderer.transform;
        if (leaf.GetComponent<Collider>() == null)
            leaf.gameObject.AddComponent<BoxCollider>();
        leafLocal = LocalBounds(door.transform, leaf);   // measured before the door is turned to face into the room

        Pose(door.transform, side, along, 0f, 0f, inWall: true);
        openings.Add(new Opening { side = side, center = along, width = size.x - 0.06f, bottom = 0f, top = size.y - 0.03f });
        return door;
    }

    private static void PlaceWindow(Transform g, string name, string model, Side side, float along, float sill)
    {
        GameObject window = Prop(g, name, model, Fit.Scale, PackScale, false, out Vector3 size);
        foreach (Renderer r in window.GetComponentsInChildren<Renderer>())
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.StartsWith("Pack - Blue 2"))
                    mats[i] = glass;
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;   // let the moonlight through
        }
        Pose(window.transform, side, along, sill, 0f, inWall: true);
        openings.Add(new Opening { side = side, center = along, width = size.x - 0.02f, bottom = sill, top = sill + size.y - 0.01f });
    }

    // ------------------------------------------------------------------ walls, floor, ceiling

    private static void BuildShell(Transform g)
    {
        // Floors: oak everywhere except the kitchen corner, which is tiled. Tops at y = 0.
        Box(g, "Oak floor (living room)", new Vector3(KitchenX * 0.5f, -0.05f, D * 0.5f), new Vector3(KitchenX, 0.1f, D), oak);
        Box(g, "Oak floor (by the back hall)", new Vector3((KitchenX + W) * 0.5f, -0.05f, KitchenZ * 0.5f), new Vector3(W - KitchenX, 0.1f, KitchenZ), oak);
        Box(g, "Kitchen tile floor", new Vector3((KitchenX + W) * 0.5f, -0.05f, (KitchenZ + D) * 0.5f), new Vector3(W - KitchenX, 0.1f, D - KitchenZ), tiles);
        Box(g, "Threshold strip (front)", new Vector3((KitchenX + W) * 0.5f, 0.003f, KitchenZ), new Vector3(W - KitchenX, 0.006f, 0.04f), threshold, false);
        Box(g, "Threshold strip (side)", new Vector3(KitchenX, 0.003f, (KitchenZ + D) * 0.5f), new Vector3(0.04f, 0.006f, D - KitchenZ), threshold, false);

        // Ceiling slab over everything (it also keeps the moonlight out except through the windows).
        Box(g, "Plaster ceiling", new Vector3(W * 0.5f, H + 0.05f, D * 0.5f), new Vector3(W + 2f * T, 0.1f, D + 2f * T), ceiling);

        // Walls, with their door and window openings cut out.
        Wall(g, Side.South);
        Wall(g, Side.North);
        Wall(g, Side.West);
        Wall(g, Side.East);
    }

    private static void Wall(Transform g, Side side)
    {
        bool alongX = side == Side.South || side == Side.North;
        float from = alongX ? -T : 0f;
        float to = alongX ? W + T : D;
        float interiorFrom = 0f, interiorTo = alongX ? W : D;
        Transform wall = new GameObject($"{side} wall").transform;
        wall.SetParent(g, false);

        var holes = openings.Where(o => o.side == side).OrderBy(o => o.center).ToList();
        float cursor = from;
        int n = 0;
        foreach (Opening o in holes)
        {
            float a = o.center - o.width * 0.5f, b = o.center + o.width * 0.5f;
            if (a > cursor)
                WallPiece(wall, side, $"Wall {++n}", cursor, a, 0f, H, interiorFrom, interiorTo);
            if (o.bottom > 0f)
                WallPiece(wall, side, $"Below opening {n}", a, b, 0f, o.bottom, interiorFrom, interiorTo);
            if (o.top < H)
                WallPiece(wall, side, $"Above opening {n}", a, b, o.top, H, interiorFrom, interiorTo);
            cursor = b;
        }
        if (cursor < to)
            WallPiece(wall, side, $"Wall {++n}", cursor, to, 0f, H, interiorFrom, interiorTo);

        // Coving along the top of the whole wall.
        float len = interiorTo - interiorFrom;
        Box(wall, "Coving", WallPoint(side, (interiorFrom + interiorTo) * 0.5f, H - 0.035f, 0.025f),
            WallSize(side, len, 0.07f, 0.05f), trim, false);
    }

    private static void WallPiece(Transform wall, Side side, string name, float a, float b, float y0, float y1, float interiorFrom, float interiorTo)
    {
        if (b - a < 0.005f || y1 - y0 < 0.005f)
            return;
        // Centered in the wall's thickness, just outside the interior.
        Box(wall, name, WallPoint(side, (a + b) * 0.5f, (y0 + y1) * 0.5f, -T * 0.5f), WallSize(side, b - a, y1 - y0, T), plaster);

        // Skirting board on the room side wherever the wall meets the floor.
        if (y0 <= 0f)
        {
            float sa = Mathf.Max(a, interiorFrom), sb = Mathf.Min(b, interiorTo);
            if (sb - sa > 0.02f)
                Box(wall, name + " skirting", WallPoint(side, (sa + sb) * 0.5f, 0.05f, 0.009f), WallSize(side, sb - sa, 0.1f, 0.018f), trim, false);
        }
    }

    /// <summary>A point on a wall: along the wall, at height y, offset into the room (negative = into the wall).</summary>
    private static Vector3 WallPoint(Side side, float along, float y, float inward)
    {
        switch (side)
        {
            case Side.South: return new Vector3(along, y, inward);
            case Side.North: return new Vector3(along, y, D - inward);
            case Side.West: return new Vector3(inward, y, along);
            default: return new Vector3(W - inward, y, along);
        }
    }

    private static Vector3 WallSize(Side side, float length, float height, float depth)
    {
        return side == Side.South || side == Side.North ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
    }

    // ------------------------------------------------------------------ basement stairs

    private static void BuildStairwell(Transform g)
    {
        // Behind the open basement door (west wall, z 5.5): a short landing, then steps down into the dark,
        // with a faint warm glow from the boiler room at the bottom.
        Transform s = new GameObject("Basement stairwell").transform;
        s.SetParent(g, false);
        const float z0 = 4.95f, z1 = 6.05f, zc = (z0 + z1) * 0.5f, width = z1 - z0;
        const float landingEnd = -1.1f, rise = 0.18f, run = 0.27f;
        const int steps = 7;
        float bottom = -rise * steps;
        float endX = landingEnd - run * steps - 1.2f;

        Box(s, "Landing", new Vector3((landingEnd - T) * 0.5f, -0.05f, zc), new Vector3(-T - landingEnd, 0.1f, width), stairWood);
        for (int i = 0; i < steps; i++)
        {
            float top = -rise * (i + 1);
            float xa = landingEnd - run * i, xb = landingEnd - run * (i + 1);
            Box(s, $"Step {i + 1}", new Vector3((xa + xb) * 0.5f, (top + bottom - 0.2f) * 0.5f, zc),
                new Vector3(run, top - bottom + 0.2f, width), stairWood);
        }
        float lastX = landingEnd - run * steps;
        Box(s, "Bottom floor", new Vector3((lastX + endX) * 0.5f, bottom - 0.05f, zc), new Vector3(lastX - endX, 0.1f, width), stairWood);

        float wallH = H - bottom + 0.2f, wallY = (H + bottom - 0.2f) * 0.5f;
        float lenX = -T - endX, midX = (-T + endX) * 0.5f;
        Box(s, "Stair wall (south)", new Vector3(midX, wallY, z0 - 0.075f), new Vector3(lenX, wallH, 0.15f), stairWall);
        Box(s, "Stair wall (north)", new Vector3(midX, wallY, z1 + 0.075f), new Vector3(lenX, wallH, 0.15f), stairWall);
        Box(s, "Stair end wall", new Vector3(endX - 0.075f, wallY, zc), new Vector3(0.15f, wallH, width + 0.3f), stairWall);
        Box(s, "Stair ceiling", new Vector3(midX, H + 0.05f, zc), new Vector3(lenX + 0.15f, 0.1f, width + 0.3f), stairWall);

        // Keeps the player at the top of the stairs (the way down isn't linked yet).
        GameObject block = new GameObject("Stair blocker (invisible)");
        block.transform.SetParent(s, false);
        block.transform.localPosition = new Vector3(-0.85f, 1.2f, zc);
        block.AddComponent<BoxCollider>().size = new Vector3(0.1f, 2.6f, width);

        MakeLight(s, "Boiler room glow (below)", new Vector3(endX + 0.5f, bottom + 0.6f, zc), LightType.Point,
            new Color(1f, 0.55f, 0.25f), 0.5f, 3.2f, LightShadows.None);
    }

    // ------------------------------------------------------------------ furniture

    private static void BuildLivingRoom(Transform g)
    {
        // TV wall (west), sofa facing it, coffee table and rug between, a loveseat at the end, lamp by the sofa.
        GameObject stand = OnWall(g, "TV stand", "Drawer A", Side.West, 2.5f, 0f, Fit.Scale, PackScale, 0.02f, true, out Vector3 standSize);
        GameObject tv = Prop(g, "TV", "TV B", Fit.Height, 0.8f, false, out _);
        tv.transform.SetPositionAndRotation(new Vector3(stand.transform.position.x, standSize.y, 2.5f), Quaternion.Euler(0f, 90f, 0f));

        GameObject rug = Prop(g, "Rug", "Carpet A", Fit.Width, 2.6f, false, out _);
        rug.transform.SetPositionAndRotation(new Vector3(2.2f, 0.002f, 2.5f), Quaternion.Euler(0f, 90f, 0f));
        rug.transform.localScale = new Vector3(1f, 0.3f, 1f);

        Place(g, "Coffee table", "Table C", Fit.Height, 0.4f, true, new Vector3(2.05f, 0f, 2.5f), 90f);
        Place(g, "Sofa", "Sofa A", Fit.Width, 2.0f, true, new Vector3(3.5f, 0f, 2.5f), -90f);
        Place(g, "Loveseat", "Sofa C", Fit.Height, 0.6f, true, new Vector3(2.1f, 0f, 4.25f), 180f);
        GameObject lamp = Place(g, "Floor lamp", "Lamp A", Fit.Height, 1.6f, true, new Vector3(3.75f, 0f, 4.0f), 0f);
        foreach (Renderer r in lamp.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = ShadowCastingMode.Off;   // its own bulb is inside the shade

        Place(g, "Books", "Books A", Fit.Height, 0.12f, false, new Vector3(2.0f, 0.4f, 2.2f), 20f);
        Place(g, "Vase", "Vase", Fit.Height, 0.25f, false, new Vector3(stand.transform.position.x + 0.2f, standSize.y, 1.9f), 0f);
        Place(g, "Pot plant (corner)", "Plant A", Fit.Height, 1.1f, true, new Vector3(0.38f, 0f, 0.42f), 30f);

        OnWall(g, "Bookshelf", "Shelf B", Side.North, 4.2f, 0f, Fit.Height, 1.95f, 0.02f, true, out Vector3 shelfSize);
        Place(g, "Little plant (bookshelf)", "Plant B", Fit.Height, 0.22f, false, new Vector3(4.2f, shelfSize.y, D - 0.25f), 0f);
        Place(g, "Books (bookshelf)", "Books B", Fit.Height, 0.12f, false, new Vector3(4.5f, shelfSize.y, D - 0.25f), 180f);

        OnWall(g, "Radiator", "Radiator A", Side.South, 4.4f, 0.1f, Fit.Height, 0.55f, 0.03f, true, out _);
        OnWall(g, "Curtains (wide window)", "Curtains", Side.South, 4.4f, 0.72f, Fit.Height, 1.75f, 0.02f, false, out _);
        OnWall(g, "Curtains (small window)", "Curtains", Side.South, 1.0f, 0.75f, Fit.Height, 1.6f, 0.02f, false, out _);
        OnWall(g, "Wall clock", "Clock", Side.North, 5.3f, 1.85f, Fit.Height, 0.32f, 0f, false, out _);
        OnWall(g, "Light switch (front door)", "Light Switch", Side.South, 3.25f, 1.15f, Fit.Height, 0.08f, 0f, false, out _);
        OnWall(g, "Light switch (basement door)", "Light Switch", Side.West, 6.15f, 1.15f, Fit.Height, 0.08f, 0f, false, out _);

        GameObject pendant = Prop(g, "Ceiling light (off)", "Ceiling Light", Fit.Height, 0.55f, false, out Vector3 pendantSize);
        pendant.transform.position = new Vector3(2.6f, H - pendantSize.y, 3.0f);
    }

    private static void BuildKitchen(Transform g, float sinkX)
    {
        // Run along the north wall (fridge, cupboard, sink), then down the east wall (dishwasher, oven, cupboard).
        float x = KitchenX + 0.05f;
        GameObject fridge = OnWallAt(g, "Fridge", "Fridge A", Side.North, ref x, 0.005f, out _);
        GameObject cupboard = OnWallAt(g, "Cupboard", "Cupboard B", Side.North, ref x, 0.005f, out Vector3 cupboardSize);
        GameObject sink = OnWallAt(g, "Sink", "Cupboard Sink", Side.North, ref x, 0.005f, out Vector3 sinkSize);
        float runDepth = cupboardSize.z;

        float z = D - runDepth - 0.01f;
        GameObject dishwasher = OnWallDown(g, "Dishwasher", "Dishwasher", ref z, out Vector3 dwSize);
        GameObject oven = OnWallDown(g, "Oven", "Oven", ref z, out _);
        GameObject corner = OnWallDown(g, "Corner cupboard", "Cupboard A", ref z, out _);

        // Fill the little gap in the corner where the two runs meet.
        float fillFrom = x;
        if (W - fillFrom > 0.01f)
            Box(g, "Corner filler", new Vector3((fillFrom + W) * 0.5f, cupboardSize.y * 0.5f, D - runDepth * 0.5f),
                new Vector3(W - fillFrom, cupboardSize.y, runDepth), filler);

        float counter = cupboardSize.y;
        Place(g, "Microwave", "Microwave", Fit.Scale, PackScale, false,
            new Vector3(cupboard.transform.position.x, counter, D - 0.32f), 180f);
        Place(g, "Kettle", "Kettle", Fit.Height, 0.24f, false, new Vector3(W - 0.3f, counter, corner.transform.position.z), -90f);
        Place(g, "Toaster", "Toaster", Fit.Height, 0.2f, false, new Vector3(W - 0.32f, counter, dishwasher.transform.position.z), -90f);
        OnWall(g, "Wall shelf", "Wall Shelf A", Side.East, oven.transform.position.z, 1.5f, Fit.Scale, PackScale, 0f, false, out _);

        // Small round dining table with two chairs.
        Place(g, "Dining table", "Rounded Table B", Fit.Scale, PackScale, true, new Vector3(7.2f, 0f, 4.2f), 0f);
        Place(g, "Dining chair (south)", "Chair A", Fit.Scale, PackScale, true, new Vector3(7.2f, 0f, 3.45f), 0f);
        Place(g, "Dining chair (north)", "Chair A", Fit.Scale, PackScale, true, new Vector3(7.2f, 0f, 4.95f), 180f);
        Place(g, "Mug", "Mug", Fit.Height, 0.1f, false, new Vector3(7.05f, 0.712f, 4.3f), 40f);
        Place(g, "Bin", "Bin", Fit.Height, 0.45f, true, new Vector3(8.62f, 0f, 3.9f), 0f);
    }

    private static GameObject OnWallAt(Transform g, string name, string model, Side side, ref float cursor, float gap, out Vector3 size)
    {
        GameObject go = Prop(g, name, model, Fit.Scale, PackScale, true, out size);
        float along = cursor + size.x * 0.5f;
        cursor += size.x + gap;
        Pose(go.transform, side, along, 0f, size.z * 0.5f + 0.01f, inWall: false);
        return go;
    }

    private static GameObject OnWallDown(Transform g, string name, string model, ref float cursorZ, out Vector3 size)
    {
        GameObject go = Prop(g, name, model, Fit.Scale, PackScale, true, out size);
        float along = cursorZ - size.x * 0.5f;
        cursorZ -= size.x + 0.005f;
        Pose(go.transform, Side.East, along, 0f, size.z * 0.5f + 0.01f, inWall: false);
        return go;
    }

    private static GameObject OnWall(Transform g, string name, string model, Side side, float along, float y, Fit fit, float value,
        float gap, bool collider, out Vector3 size)
    {
        GameObject go = Prop(g, name, model, fit, value, collider, out size);
        Pose(go.transform, side, along, y, size.z * 0.5f + gap, inWall: false);
        return go;
    }

    private static GameObject Place(Transform g, string name, string model, Fit fit, float value, bool collider, Vector3 position, float yaw)
    {
        GameObject go = Prop(g, name, model, fit, value, collider, out _);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        return go;
    }

    /// <summary>Faces the prop into the room from a wall (pack models face +Z) and sets it in place.</summary>
    private static void Pose(Transform t, Side side, float along, float y, float inward, bool inWall)
    {
        float off = inWall ? -T * 0.5f : inward;
        t.position = WallPoint(side, along, y, off);
        float yaw = side == Side.South ? 0f : side == Side.North ? 180f : side == Side.West ? 90f : -90f;
        t.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>
    /// Instantiates a pack model inside an empty wrapper, sizes it, and moves it so the wrapper's origin is at the model's
    /// bottom-center. The wrapper's local +Z is the model's front. Returns the wrapper (at the origin) and the fitted size.
    /// </summary>
    private static GameObject Prop(Transform g, string name, string model, Fit fit, float value, bool collider, out Vector3 size, bool unpack = false)
    {
        GameObject wrapper = new GameObject(name);
        wrapper.transform.SetParent(g, false);

        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{HouseholdFolder}/{model}.fbx");
        if (asset == null)
        {
            Debug.LogWarning($"Vigil living room: {HouseholdFolder}/{model}.fbx not found; skipping {name}.");
            size = Vector3.zero;
            return wrapper;
        }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, wrapper.scene);
        inst.transform.SetParent(wrapper.transform, false);
        if (unpack)
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        Bounds b = LocalBounds(wrapper.transform, inst.transform);
        float s = fit == Fit.Scale ? value
            : fit == Fit.Height ? value / Mathf.Max(1e-4f, b.size.y)
            : value / Mathf.Max(1e-4f, b.size.x);
        inst.transform.localScale *= s;
        b = LocalBounds(wrapper.transform, inst.transform);
        inst.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        size = b.size;

        foreach (Collider c in inst.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(c);
        if (collider)
        {
            BoxCollider box = wrapper.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size;
        }
        return wrapper;
    }

    /// <summary>Bounds of everything rendered under 'of', in 'space' local coordinates (space is unrotated and unscaled here).</summary>
    private static Bounds LocalBounds(Transform space, Transform of)
    {
        Renderer[] rs = of.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0)
            return new Bounds(Vector3.zero, Vector3.zero);
        Bounds world = rs[0].bounds;
        foreach (Renderer r in rs)
            world.Encapsulate(r.bounds);
        Vector3 c = space.InverseTransformPoint(world.center);
        return new Bounds(c, world.size);
    }

    private static Vector3 RawSize(string model)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{HouseholdFolder}/{model}.fbx");
        if (asset == null)
            return Vector3.one * 4f;
        GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        temp.transform.position = Vector3.zero;
        Bounds b = LocalBounds(temp.transform, temp.transform);
        Object.DestroyImmediate(temp);
        return b.size;
    }

    // ------------------------------------------------------------------ lighting

    private static void BuildLighting(Transform g)
    {
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.085f, 0.09f, 0.11f);
        RenderSettings.fog = false;
        RenderSettings.skybox = null;
        RenderSettings.reflectionIntensity = 0.25f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

        // Cold moonlight slanting in through the front windows.
        Light moon = MakeLight(g, "Moonlight (through the front windows)", Vector3.zero, LightType.Directional,
            new Color(0.55f, 0.65f, 1f), 0.7f, 0f, LightShadows.Soft);
        moon.transform.rotation = Quaternion.Euler(30f, 18f, 0f);
        moon.shadowStrength = 1f;

        // One warm floor lamp by the sofa.
        MakeLight(g, "Floor lamp bulb", new Vector3(3.75f, 1.42f, 4.0f), LightType.Point,
            new Color(1f, 0.72f, 0.45f), 1.4f, 5.5f, LightShadows.Soft);

        // A faint light over the kitchen sink.
        MakeLight(g, "Light over the sink", new Vector3(8.3f, 2.1f, D - 0.45f), LightType.Point,
            new Color(1f, 0.82f, 0.62f), 0.6f, 3.8f, LightShadows.Soft);
    }

    private static Light MakeLight(Transform parent, string name, Vector3 position, LightType type, Color color, float intensity,
        float range, LightShadows shadows)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        Light light = go.AddComponent<Light>();
        light.type = type;
        light.color = color;
        light.intensity = intensity;
        if (type != LightType.Directional)
            light.range = range;
        light.shadows = shadows;
        return light;
    }

    // ------------------------------------------------------------------ outside

    private static void BuildOutside(Transform g)
    {
        // Dark lawn around the house, seen through the windows.
        Box(g, "Lawn", new Vector3(W * 0.5f, -0.07f, D * 0.5f - 6f), new Vector3(40f, 0.1f, 40f), lawn);

        // Rain: borrow the Garage's rain and rain sound, moved to the front of the house.
        Scene garage = SceneManager.GetSceneByPath(GaragePath);
        bool opened = false;
        if (!garage.IsValid() || !garage.isLoaded)
        {
            if (!File.Exists(GaragePath))
                return;
            garage = EditorSceneManager.OpenScene(GaragePath, OpenSceneMode.Additive);
            opened = true;
        }
        foreach (GameObject root in garage.GetRootGameObjects())
        {
            if (root.name == "Rain (yard)")
            {
                GameObject rain = Object.Instantiate(root, g);
                rain.name = "Rain (front yard)";
                rain.transform.position = new Vector3(W * 0.5f, 10f, -14f);
            }
            else if (root.name == "Rain sound (yard)")
            {
                GameObject snd = Object.Instantiate(root, g);
                snd.name = "Rain sound (muffled, outside)";
                snd.transform.position = new Vector3(W * 0.5f, 1.5f, -1.5f);
                if (snd.TryGetComponent(out AudioSource a))
                {
                    a.volume = 0.4f;
                    a.minDistance = 4f;
                    a.maxDistance = 16f;
                }
                snd.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1400f;   // heard through the walls
            }
        }
        if (opened)
            EditorSceneManager.CloseScene(garage, true);
    }

    // ------------------------------------------------------------------ player

    private static void CopyPlayerFromGarage(Scene target)
    {
        Scene garage = SceneManager.GetSceneByPath(GaragePath);
        bool opened = false;
        if (!garage.IsValid() || !garage.isLoaded)
        {
            garage = EditorSceneManager.OpenScene(GaragePath, OpenSceneMode.Additive);
            opened = true;
        }

        float playerY = 1.06f;
        foreach (GameObject root in garage.GetRootGameObjects())
        {
            if (root.name != "Player" && root.name != "Crosshair" && root.name != "EventSystem")
                continue;
            GameObject copy = Object.Instantiate(root);
            copy.name = root.name;
            SceneManager.MoveGameObjectToScene(copy, target);
            if (root.name == "Player")
            {
                playerY = root.transform.position.y;
                // Top of the basement stairs, just inside the open door, looking into the room.
                copy.transform.SetPositionAndRotation(new Vector3(0.85f, playerY, 5.5f), Quaternion.Euler(0f, 90f, 0f));
            }
        }
        if (opened)
            EditorSceneManager.CloseScene(garage, true);

        // A spawn point for when the boiler room stairs are linked up later.
        GameObject spawn = new GameObject("Arrive from Boiler Room (basement stairs)");
        SceneManager.MoveGameObjectToScene(spawn, target);
        spawn.transform.SetPositionAndRotation(new Vector3(0.85f, playerY, 5.5f), Quaternion.Euler(0f, 90f, 0f));
        SpawnPoint sp = spawn.AddComponent<SpawnPoint>();
        var so = new SerializedObject(sp);
        SerializedProperty id = so.FindProperty("id");
        if (id != null)
            id.stringValue = "LivingRoomBasement";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ geometry helpers

    /// <summary>A box with UVs in meters (continuous across neighboring boxes), saved later into RoomGeometry.asset.</summary>
    private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collider = true)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        Mesh mesh = UVBox(center, size);
        mesh.name = $"{parent.name} - {name} {meshes.Count}";
        meshes.Add(mesh);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (collider)
            go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    private static Mesh UVBox(Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        foreach (Vector3 n in normals)
        {
            Vector3 u = Mathf.Abs(n.y) > 0.5f ? Vector3.right : (Mathf.Abs(n.x) > 0.5f ? Vector3.forward : Vector3.right);
            Vector3 v = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
            int start = verts.Count;
            for (int i = 0; i < 4; i++)
            {
                float su = (i == 1 || i == 2) ? 1f : -1f;
                float sv = (i >= 2) ? 1f : -1f;
                Vector3 local = Vector3.Scale(n, h) + Vector3.Scale(u * su, h) + Vector3.Scale(v * sv, h);
                verts.Add(local);
                norms.Add(n);
                Vector3 w = center + local;
                uvs.Add(new Vector2(Vector3.Dot(w, u), Vector3.Dot(w, v)));
            }
            // Wind each triangle so it faces along n.
            int[] q = { start, start + 1, start + 2, start, start + 2, start + 3 };
            for (int t = 0; t < 6; t += 3)
            {
                Vector3 a = verts[q[t]], b = verts[q[t + 1]], c = verts[q[t + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f)
                    (q[t + 1], q[t + 2]) = (q[t + 2], q[t + 1]);
                tris.Add(q[t]);
                tris.Add(q[t + 1]);
                tris.Add(q[t + 2]);
            }
        }
        Mesh mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetNormals(norms);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void SaveMeshes()
    {
        if (File.Exists(GeometryPath))
            AssetDatabase.DeleteAsset(GeometryPath);
        if (meshes.Count == 0)
            return;
        AssetDatabase.CreateAsset(meshes[0], GeometryPath);
        for (int i = 1; i < meshes.Count; i++)
            AssetDatabase.AddObjectToAsset(meshes[i], GeometryPath);
        AssetDatabase.ImportAsset(GeometryPath);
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
}
