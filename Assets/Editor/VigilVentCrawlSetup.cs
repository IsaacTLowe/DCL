using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using M = VigilToolboxVentSetup;

/// <summary>
/// Vigil > Build Vent Crawl. Rebuilds Assets/Scenes/VentScene.unity as a short, playable crawl:
/// an L-shaped duct with the Boiler Room at one end and the Garage at the other, and a low crawling player who
/// starts at whichever end they came in at (VentPassage) and can leave by either end.
///  - Boiler Room end: the open vent, lit from the room. Inspect it and click the opening to go back.
///  - Garage end: a copy of the Boiler Room's screwed-on vent. Unscrew both screws (screwdriver), the cover drops,
///    click the opening to crawl out into the Garage. The cover stays off after that (RoomTravel).
/// Also turns the Garage's open wall vent into the same kind of inspectable hole (it used to send you straight
/// through on click), so every vent opens the inspect view first. The Garage is saved.
/// Replaces everything in VentScene. Safe to run again.
/// </summary>
public static class VigilVentCrawlSetup
{
    private const string VentPath = "Assets/Scenes/VentScene.unity";
    private const string RememberKey = "VentScene.EndCoverOff";

    private const string BoilerPath = "Assets/Scenes/BoilerRoom.unity";
    private const string GaragePath = "Assets/Scenes/Garage.unity";

    // Wide enough for the Boiler Room vent (about 1.33 x 0.62 m) at both ends.
    private const float Width = 1.45f, Height = 0.75f, Thick = 0.05f;
    private const float FirstLeg = 6f, SecondLeg = 3.5f;

    [MenuItem("Vigil/Build Vent Crawl")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        Scene scene = EditorSceneManager.OpenScene(VentPath, OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
            Object.DestroyImmediate(root);

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.04f, 0.04f, 0.045f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = Color.black;
        RenderSettings.fogDensity = 0.18f;

        M.Materials m = M.CreateMaterials();
        float endX = Width / 2f + SecondLeg;

        BuildDuct(m, endX);
        VentPassage passage = new GameObject("Vent passage (places the player)").AddComponent<VentPassage>();
        var passageSo = new SerializedObject(passage);
        passageSo.FindProperty("showPlaceholder").boolValue = false;
        passageSo.ApplyModifiedPropertiesWithoutUndo();

        Material glow = M.GetOrCreateMaterial("Vent_Glow", new Color(1f, 0.9f, 0.65f), 0f, 0f, unlit: true);
        Vector2 openingSize = CopyBoilerRoomVent(new Vector3(endX, Height / 2f, FirstLeg + Width / 2f), glow);
        BuildBoilerRoomHole(openingSize, glow);
        AddSpawn("Garage", new Vector3(0f, 0.01f, 0.5f), 0f);
        AddSpawn("BoilerRoom", new Vector3(endX - 0.6f, 0.01f, FirstLeg + Width / 2f), -90f);
        BuildPlayer();
        new GameObject("Crosshair").AddComponent<Crosshair>();

        AddLight(new Vector3(0f, Height / 2f, 0.45f), 2.5f, 1.2f, new Color(1f, 0.85f, 0.6f));
        AddLight(new Vector3(0f, 0.6f, FirstLeg + Width / 2f), 2.5f, 0.35f, new Color(0.6f, 0.7f, 0.9f));
        AddLight(new Vector3(endX - 0.45f, Height / 2f, FirstLeg + Width / 2f), 2.5f, 1.6f, new Color(1f, 0.85f, 0.6f));

        EditorSceneManager.SaveScene(scene);
        ConvertGarageVent();
        Debug.Log("Vigil: VentScene rebuilt as a crawl. Play from the Boiler Room to test (the end screws need the screwdriver).");
    }

    private static void BuildDuct(M.Materials m, float endX)
    {
        Transform duct = new GameObject("Duct").transform;
        float w = Width / 2f, t = Thick, h = Height, z1 = FirstLeg, z2 = FirstLeg + Width;

        Block("FloorA", duct, new Vector3(-w - t, -t, -t), new Vector3(w + t, 0f, z2 + t), m.tunnel);
        Block("CeilingA", duct, new Vector3(-w - t, h, -t), new Vector3(w + t, h + t, z2 + t), m.tunnel);
        Block("FloorB", duct, new Vector3(w, -t, z1 - t), new Vector3(endX + t, 0f, z2 + t), m.tunnel);
        Block("CeilingB", duct, new Vector3(w, h, z1 - t), new Vector3(endX + t, h + t, z2 + t), m.tunnel);
        Block("Back", duct, new Vector3(-w - t, 0f, -t), new Vector3(w + t, h, 0f), m.tunnel);
        Block("WallLeft", duct, new Vector3(-w - t, 0f, 0f), new Vector3(-w, h, z2), m.tunnel);
        Block("WallRight", duct, new Vector3(w, 0f, 0f), new Vector3(w + t, h, z1), m.tunnel);
        Block("WallFar", duct, new Vector3(-w - t, 0f, z2), new Vector3(endX + t, h, z2 + t), m.tunnel);
        Block("WallNear", duct, new Vector3(w, 0f, z1 - t), new Vector3(endX, h, z1), m.tunnel);
        Block("End", duct, new Vector3(endX, 0f, z1), new Vector3(endX + t, h, z2), m.tunnel);

        // Seams between duct sections; visual only, so they don't snag the player.
        for (float z = 1.5f; z < z1; z += 1.5f)
        {
            Block("Seam", duct, new Vector3(-w, h - 0.015f, z - 0.02f), new Vector3(w, h, z + 0.02f), m.metal, false);
            Block("Seam", duct, new Vector3(-w, 0f, z - 0.02f), new Vector3(-w + 0.015f, h, z + 0.02f), m.metal, false);
            Block("Seam", duct, new Vector3(w - 0.015f, 0f, z - 0.02f), new Vector3(w, h, z + 0.02f), m.metal, false);
        }
    }

    /// <summary>
    /// Copies the Boiler Room's CrawlVent (grille, screws, opening, puzzle) onto the duct's Garage end, unchanged in size.
    /// Returns the size of its opening.
    /// </summary>
    private static Vector2 CopyBoilerRoomVent(Vector3 wallCenter, Material glow)
    {
        Scene boiler = EditorSceneManager.OpenScene(BoilerPath, OpenSceneMode.Additive);
        VentCover source = null;
        foreach (GameObject root in boiler.GetRootGameObjects())
            if ((source = root.GetComponentInChildren<VentCover>(true)) != null)
                break;
        GameObject copy = source != null ? Object.Instantiate(source.gameObject) : null;
        EditorSceneManager.CloseScene(boiler, true);
        if (copy == null)
            throw new System.InvalidOperationException("No VentCover (CrawlVent) in the Boiler Room to copy.");

        // Local +Z points into the end wall, -Z back down the duct (VentCover's convention).
        copy.name = "EndVent";
        copy.transform.SetPositionAndRotation(wallCenter, Quaternion.LookRotation(Vector3.right, Vector3.up));

        VentCover vent = copy.GetComponent<VentCover>();
        var ventSo = new SerializedObject(vent);
        ventSo.FindProperty("sceneToLoad").stringValue = "Garage";
        ventSo.FindProperty("viaScene").stringValue = "";
        ventSo.FindProperty("arriveAt").stringValue = "GarageVent";
        ventSo.FindProperty("rememberKey").stringValue = RememberKey;
        ventSo.FindProperty("coverOffMessage").stringValue = "The cover's off. Click the opening to crawl out.";
        Transform opening = ((Component)ventSo.FindProperty("opening").objectReferenceValue).transform;
        ventSo.ApplyModifiedPropertiesWithoutUndo();

        // Lit room on the other side: an unlit warm glow behind the grille.
        opening.GetComponent<Renderer>().sharedMaterial = glow;

        var itemSo = new SerializedObject(copy.GetComponent<InspectableItem>());
        itemSo.FindProperty("description").stringValue = "The end of the duct. Light leaks through the grille. Two screws hold the cover on.";
        itemSo.FindProperty("interactionDistance").floatValue = 2.5f;
        itemSo.ApplyModifiedPropertiesWithoutUndo();
        return opening.localScale;
    }

    /// <summary>The Boiler Room end: its vent is already open, so just the lit hole. Inspect it to crawl back out.</summary>
    private static void BuildBoilerRoomHole(Vector2 size, Material glow)
    {
        GameObject hole = GameObject.CreatePrimitive(PrimitiveType.Quad);
        hole.name = "Boiler Room Opening";
        Object.DestroyImmediate(hole.GetComponent<Collider>());
        // A quad shows its -Z side; this faces it down the duct.
        hole.transform.SetPositionAndRotation(new Vector3(0f, Height / 2f, 0.003f), Quaternion.LookRotation(Vector3.back));
        hole.transform.localScale = new Vector3(size.x, size.y, 1f);
        Renderer renderer = hole.GetComponent<Renderer>();
        renderer.sharedMaterial = glow;
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        MakeOpenVent(hole.transform, "BoilerRoom", "", "BoilerRoomVent", 2.5f);
    }

    /// <summary>
    /// Garage wall vent: swaps its click-to-leave VentExit for an inspectable open hole leading the same way.
    /// The grille lying on the floor stays out of it. Does nothing if already done.
    /// </summary>
    private static void ConvertGarageVent()
    {
        Scene garage = EditorSceneManager.OpenScene(GaragePath, OpenSceneMode.Additive);
        VentExit exit = null;
        foreach (GameObject root in garage.GetRootGameObjects())
            if ((exit = root.GetComponentInChildren<VentExit>(true)) != null)
                break;
        Transform opening = exit != null ? exit.transform.Find("Dark vent opening") : null;
        if (opening != null)
        {
            var so = new SerializedObject(exit);
            string scene = so.FindProperty("sceneToLoad").stringValue;
            string via = so.FindProperty("viaScene").stringValue;
            string arrive = so.FindProperty("arriveAt").stringValue;
            float reach = so.FindProperty("interactionDistance").floatValue;
            GameObject vent = exit.gameObject;
            Object.DestroyImmediate(exit);
            Object.DestroyImmediate(vent.GetComponent<BoxCollider>());
            MakeOpenVent(opening, scene, via, arrive, reach);
            EditorSceneManager.SaveScene(garage);
        }
        EditorSceneManager.CloseScene(garage, true);
    }

    /// <summary>
    /// Wraps an opening quad in an open vent you inspect to crawl through: a parent with InspectableItem and a
    /// screwless VentCover, the quad as its clickable opening.
    /// </summary>
    private static void MakeOpenVent(Transform opening, string sceneToLoad, string viaScene, string arriveAt, float reach)
    {
        Transform root = new GameObject("Open vent").transform;
        root.SetParent(opening.parent, false);
        root.SetPositionAndRotation(opening.position, opening.rotation);
        opening.SetParent(root, true);
        if (opening.GetComponent<Collider>() == null)
            opening.gameObject.AddComponent<BoxCollider>().size = new Vector3(1f, 1f, 0.02f);
        InspectPart part = opening.gameObject.AddComponent<InspectPart>();

        var itemSo = new SerializedObject(root.gameObject.AddComponent<InspectableItem>());
        itemSo.FindProperty("displayName").stringValue = "Hole where vent used to be...";
        itemSo.FindProperty("interactionDistance").floatValue = reach;
        itemSo.FindProperty("clickPadding").floatValue = 0.05f;
        itemSo.FindProperty("hideWhileInspecting").boolValue = false;
        itemSo.ApplyModifiedPropertiesWithoutUndo();

        var ventSo = new SerializedObject(root.gameObject.AddComponent<VentCover>());
        ventSo.FindProperty("opening").objectReferenceValue = part;
        ventSo.FindProperty("sceneToLoad").stringValue = sceneToLoad;
        ventSo.FindProperty("viaScene").stringValue = viaScene;
        ventSo.FindProperty("arriveAt").stringValue = arriveAt;
        ventSo.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Where the player starts when heading toward `destination`: the other end of the duct.</summary>
    private static void AddSpawn(string destination, Vector3 position, float yaw)
    {
        GameObject go = new GameObject("Arrive heading to " + destination);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        var so = new SerializedObject(go.AddComponent<SpawnPoint>());
        so.FindProperty("id").stringValue = VentPassage.ArrivalPrefix + destination;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildPlayer()
    {
        GameObject player = new GameObject("Player");
        player.transform.SetPositionAndRotation(new Vector3(0f, 0.01f, 0.5f), Quaternion.identity);

        CharacterController controller = player.AddComponent<CharacterController>();
        controller.height = 0.5f;
        controller.radius = 0.2f;
        controller.center = new Vector3(0f, 0.25f, 0f);
        controller.stepOffset = 0.1f;
        controller.skinWidth = 0.02f;

        GameObject camObject = new GameObject("Main Camera");
        camObject.tag = "MainCamera";
        camObject.transform.SetParent(player.transform, false);
        camObject.transform.localPosition = new Vector3(0f, 0.42f, 0f);
        Camera cam = camObject.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.02f;
        camObject.AddComponent<AudioListener>();

        var so = new SerializedObject(player.AddComponent<PlayerController>());
        so.FindProperty("cameraTransform").objectReferenceValue = camObject.transform;
        so.FindProperty("walkSpeed").floatValue = 1.3f;
        so.FindProperty("sprintSpeed").floatValue = 1.8f;
        so.FindProperty("jumpHeight").floatValue = 0f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Block(string name, Transform parent, Vector3 min, Vector3 max, Material material, bool collider = true) =>
        M.Box(name, parent, (min + max) / 2f, max - min, material, collider);

    private static void AddLight(Vector3 position, float range, float intensity, Color color)
    {
        Light light = new GameObject("Light").AddComponent<Light>();
        light.type = LightType.Point;
        light.transform.position = position;
        light.range = range;
        light.intensity = intensity;
        light.color = color;
    }
}
