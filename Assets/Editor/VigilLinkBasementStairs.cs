using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Link Basement Stairs (Boiler Room and Living Room).
/// The basement stairs between the two rooms, seen from either side as a short flight of steps that
/// disappears into darkness:
///  - Boiler Room: the exit door no longer wins the game. Behind it, a short staircase climbs into the dark.
///    Once the door is open, stepping through the doorway does a quick fade and loads the Living Room, where the
///    player arrives at the top of the basement stairs (SpawnPoint "LivingRoomBasement").
///  - Living Room: the basement doorway is widened so the player fits, and the stairwell is rebuilt as a short flight going down into the dark (no glow, no
///    invisible blocker). Stepping through the basement doorway fades and loads the Boiler Room, where the player
///    arrives just inside the exit door (SpawnPoint "BoilerRoomStairs"), with the door already standing open.
/// The darkness is done with materials: each piece of the stairwell is darker the farther it is from the door,
/// ending in pure black (unlit), so it reads as dark whatever the room's lights do.
/// Both scenes are opened in the background, changed and saved. Safe to run again (it rebuilds both stairwells).
/// The first time Unity compiles this, it runs by itself (unless one of the two scenes is open with unsaved changes).
/// </summary>
[InitializeOnLoad]
public static class VigilLinkBasementStairs
{
    private const string BoilerPath = "Assets/Scenes/BoilerRoom.unity";
    private const string LivingPath = "Assets/Scenes/LivingRoom.unity";
    private const string GaragePath = "Assets/Scenes/Garage.unity";
    private const string MaterialFolder = "Assets/Materials/BasementStairs";

    private const string LivingArrival = "LivingRoomBasement";   // already in the Living Room (VigilLivingRoomSetup)
    private const string BoilerArrival = "BoilerRoomStairs";
    private const string DoorRemember = "BoilerRoom.StairDoorOpen";

    private const string BoilerStairsName = "Basement stairs (up to Living Room)";
    private const string BoilerSpawnName = "Arrive from Living Room (basement stairs)";
    private const string LivingStairwellName = "Basement stairwell";

    // Stair shape (meters).
    private const float Rise = 0.18f, StepRun = 0.28f, StairWall = 0.15f;
    private const int Steps = 6;
    private const float Beyond = 1.2f;          // flat bit past the last step, already pitch black
    private const float FadeDuration = 0.35f;   // the quick fade
    private const float TriggerPastDoor = 0.15f; // how far past the outer face of the wall the player's middle has to go
    private const float DoorOpenAngle = 85f;
    // The Living Room's basement doorway was cut 0.83 m wide, narrower than the player's capsule (0.85 m), so
    // nobody could walk through it. It's widened to this (and the door frame stretched to match).
    private const float LivingDoorwayWidth = 1.0f;    // so the door lies against the stairwell wall instead of through it

    static VigilLinkBasementStairs()
    {
        string flag = "Vigil.LinkBasementStairs.v3." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            foreach (string path in new[] { BoilerPath, LivingPath })
            {
                Scene s = SceneManager.GetSceneByPath(path);
                if (s.IsValid() && s.isLoaded && s.isDirty)
                {
                    Debug.Log($"Basement stairs: save {System.IO.Path.GetFileNameWithoutExtension(path)} first, then run Vigil > Link Basement Stairs (Boiler Room and Living Room).");
                    return;
                }
            }
            EditorPrefs.SetBool(flag, true);
            Link();
        };
    }

    [MenuItem("Vigil/Link Basement Stairs (Boiler Room and Living Room)")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        Link();
    }

    private static void Link()
    {
        var log = new System.Text.StringBuilder("Linked the basement stairs:\n");
        FixBuildList(log);
        WithScene(BoilerPath, s => SetUpBoilerRoom(s, log));
        WithScene(LivingPath, s => SetUpLivingRoom(s, log));
        AssetDatabase.SaveAssets();
        Debug.Log(log.ToString());
    }

    private static bool WithScene(string path, System.Func<Scene, bool> work)
    {
        Scene scene = SceneManager.GetSceneByPath(path);
        bool openedHere = !scene.IsValid() || !scene.isLoaded;
        if (openedHere)
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        Physics.SyncTransforms();
        bool ok = work(scene);
        if (ok)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        if (openedHere)
            EditorSceneManager.CloseScene(scene, true);
        return ok;
    }

    // ------------------------------------------------------------------ build list

    private static void FixBuildList(System.Text.StringBuilder log)
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == LivingPath))
            return;
        int after = scenes.FindIndex(s => s.path == GaragePath);
        if (after < 0)
            after = scenes.FindIndex(s => s.path == BoilerPath);
        scenes.Insert(after >= 0 ? after + 1 : scenes.Count, new EditorBuildSettingsScene(LivingPath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        log.AppendLine("- Build list: Living Room added.");
    }

    // ------------------------------------------------------------------ boiler room

    private static bool SetUpBoilerRoom(Scene scene, System.Text.StringBuilder log)
    {
        ExitDoor door = FindInScene<ExitDoor>(scene);
        if (door == null)
        {
            Debug.LogWarning("Basement stairs: no ExitDoor in the Boiler Room.");
            return false;
        }

        // The door leads on to the stairs now, instead of winning.
        var doorSo = new SerializedObject(door);
        doorSo.FindProperty("winOnOpen").boolValue = false;
        doorSo.FindProperty("openAngle").floatValue = DoorOpenAngle;
        doorSo.ApplyModifiedPropertiesWithoutUndo();

        // Work out the doorway from the swinging panel.
        Transform panel = doorSo.FindProperty("panel").objectReferenceValue as Transform;
        if (panel == null)
            panel = door.transform;
        Bounds pb = RendererBounds(panel);
        bool widthAlongX = pb.size.x >= pb.size.z;
        Vector3 across = widthAlongX ? Vector3.right : Vector3.forward;
        Vector3 normal = widthAlongX ? Vector3.forward : Vector3.right;
        float doorWidth = widthAlongX ? pb.size.x : pb.size.z;

        // Outward = away from the middle of the room's walls.
        Vector3 roomCenter = WallsCenter(scene, pb.center);
        Vector3 outward = Vector3.Dot(pb.center - roomCenter, normal) >= 0f ? normal : -normal;

        PlayerController player = FindInScene<PlayerController>(scene);
        float floorY = FloorY(scene, pb.center - outward * 1.5f + Vector3.up * 0.5f, pb.min.y);
        float standHeight = 1f;
        if (player != null)
            standHeight = player.transform.position.y - FloorY(scene, player.transform.position + Vector3.up * 0.5f, player.transform.position.y - 1f);

        // Where the wall ends on the outside: the farthest wall collider around the doorway, along outward.
        float outerFace = Vector3.Dot(pb.center, outward) + 0.3f;
        Vector3 probe = new Vector3(pb.center.x, Mathf.Min(pb.max.y + 0.3f, pb.center.y + 3f), pb.center.z);
        foreach (Collider c in Physics.OverlapBox(probe, Abs(across * 0.05f + Vector3.up * 0.05f + outward * 1.5f) + new Vector3(0.01f, 0.01f, 0.01f)))
        {
            if (c.gameObject.scene != scene || c.isTrigger || c.transform.IsChildOf(door.transform))
                continue;
            if (c.GetComponentInParent<PlayerController>() != null || c.transform.root.name == BoilerStairsName)
                continue;
            outerFace = Mathf.Max(outerFace, Vector3.Dot(c.bounds.center, outward) + Mathf.Abs(Vector3.Dot(c.bounds.extents, outward)));
        }

        Vector3 doorFloor = new Vector3(pb.center.x, floorY, pb.center.z);
        float wallDepth = outerFace - Vector3.Dot(doorFloor, outward);
        Vector3 origin = doorFloor + outward * wallDepth;   // stairwell starts here, on the floor, centered on the door

        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == BoilerStairsName)
                Object.DestroyImmediate(root);
        GameObject stairs = new GameObject(BoilerStairsName);
        SceneManager.MoveGameObjectToScene(stairs, scene);
        stairs.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(outward, Vector3.up));

        Material wallMat = MaterialOf(scene, "Wall (2)") ?? MaterialOf(scene, "Wall");
        Material stepMat = MaterialOf(scene, "Floor") ?? wallMat;

        float landing = Mathf.Max(0.9f, doorWidth + 0.15f);   // room for the door to swing open onto
        float headroom = Mathf.Max(pb.max.y - floorY + 0.25f, 2.4f);
        Bounds trigger = BuildStairwell(stairs.transform, +1, doorWidth + 0.3f, landing, wallDepth, headroom, stepMat, wallMat);

        AddTravel(stairs.transform, "Stairs trigger (up to Living Room)", trigger, "LivingRoom", LivingArrival,
            door, pb.center - outward * 3f);

        // Arriving back down from the Living Room: just inside the door, facing into the room.
        Transform spawn = FindOrCreate(scene, BoilerSpawnName);
        Vector3 at = doorFloor - outward * 2.2f;
        spawn.SetPositionAndRotation(new Vector3(at.x, FloorY(scene, at + Vector3.up * 1f, floorY) + standHeight, at.z),
            Quaternion.LookRotation(-outward, Vector3.up));
        SetSpawnId(spawn.gameObject, BoilerArrival);

        log.AppendLine($"- Boiler Room (saved): exit door no longer wins; {Steps} steps up into the dark behind it; " +
                       $"stepping through the open door fades to the Living Room. Arrival from upstairs at {spawn.position}.");
        return true;
    }

    // ------------------------------------------------------------------ living room

    private static bool SetUpLivingRoom(Scene scene, System.Text.StringBuilder log)
    {
        Transform stairwell = FindDeep(scene, LivingStairwellName);
        if (stairwell == null)
        {
            Debug.LogWarning("Basement stairs: no \"Basement stairwell\" in the Living Room (rebuild it with Vigil > Build Living Room).");
            return false;
        }

        // Read the doorway off the stairwell that's there: the landing starts at the outside face of the wall,
        // and the stairs run away from it toward the end wall. (Works on the original build and on a rebuild by this script.)
        Transform landingT = stairwell.Find("Landing");
        Transform endT = stairwell.Find("Stair end wall");
        if (landingT == null || endT == null)
        {
            Debug.LogWarning("Basement stairs: the Living Room stairwell has no \"Landing\" or \"Stair end wall\".");
            return false;
        }
        Bounds lb = RendererBounds(landingT);
        Vector3 toEnd = endT.position - lb.center;
        toEnd.y = 0f;
        Vector3 outward = Mathf.Abs(toEnd.x) >= Mathf.Abs(toEnd.z)
            ? new Vector3(Mathf.Sign(toEnd.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(toEnd.z));
        Vector3 across = new Vector3(Mathf.Abs(outward.z), 0f, Mathf.Abs(outward.x));
        float width = Mathf.Abs(Vector3.Dot(lb.size, across));

        // Built by this script before: its origin is the root's position. Otherwise: the landing's room-side edge.
        Vector3 origin;
        Material stepMat, wallMat;
        Transform marker = stairwell.Find("Origin");
        if (marker != null)
        {
            origin = marker.position;
        }
        else
        {
            float back = Vector3.Dot(lb.center, outward) - Mathf.Abs(Vector3.Dot(lb.extents, outward));
            Vector3 c = lb.center;
            origin = c + outward * (back - Vector3.Dot(c, outward));
            origin.y = lb.max.y;
        }
        stepMat = OriginalMaterial(stairwell, "Step 1") ?? OriginalMaterial(stairwell, "Landing");
        wallMat = OriginalMaterial(stairwell, "Stair wall (south)") ?? OriginalMaterial(stairwell, "Stair wall (left) 1") ?? stepMat;

        float headroom = 2.6f;
        Transform ceilingT = stairwell.Find("Stair ceiling");
        if (ceilingT != null)
            headroom = Mathf.Max(2.2f, RendererBounds(ceilingT).min.y - origin.y);

        WidenDoorway(scene, origin, outward, across, Mathf.Min(width - 0.1f, LivingDoorwayWidth), log);

        // Clear out the old stairwell (steps, walls, blocker, glow) and rebuild it in place.
        for (int i = stairwell.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(stairwell.GetChild(i).gameObject);
        Transform frame = new GameObject("Stairs").transform;
        frame.SetParent(stairwell, false);
        frame.SetPositionAndRotation(origin, Quaternion.LookRotation(outward, Vector3.up));
        Transform originMarker = new GameObject("Origin").transform;
        originMarker.SetParent(stairwell, false);
        originMarker.SetPositionAndRotation(origin, frame.rotation);

        Bounds trigger = BuildStairwell(frame, -1, width, 0.95f, 0.15f, headroom, stepMat, wallMat);
        // The names the original build used, so this can find things again next time.
        RenameChild(frame, "Landing", stairwell);
        RenameChild(frame, "Stair end wall", stairwell);
        RenameChild(frame, "Stair ceiling", stairwell);

        AddTravel(frame, "Basement stairs trigger (down to Boiler Room)", trigger, "BoilerRoom", BoilerArrival, null, Vector3.zero);

        bool hasArrival = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<SpawnPoint>(true)).Any(p => p.Id == LivingArrival);
        if (!hasArrival)
            Debug.LogWarning($"Basement stairs: the Living Room has no SpawnPoint \"{LivingArrival}\"; the player will appear at the scene's start.");

        log.AppendLine("- Living Room (saved): basement stairs rebuilt as a short flight down into the dark; stepping through the doorway fades to the Boiler Room.");
        return true;
    }

    // ------------------------------------------------------------------ living room doorway

    /// <summary>
    /// Widens the wall opening at the top of the basement stairs to `target`: the wall pieces on either side are
    /// shortened, the piece above is stretched, and the door frame is stretched to fit (the open leaf's hinge moves
    /// out with it). Does nothing if the opening is already that wide.
    /// </summary>
    private static void WidenDoorway(Scene scene, Vector3 origin, Vector3 outward, Vector3 across, float target, System.Text.StringBuilder log)
    {
        Physics.SyncTransforms();
        // The header: the "Above opening" piece over this doorway.
        Transform header = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Above opening") || t.GetComponent<Collider>() == null)
                    continue;
                Bounds hb = t.GetComponent<Collider>().bounds;
                Vector3 off = hb.center - origin;
                if (Mathf.Abs(Vector3.Dot(off, across)) < 0.1f && Mathf.Abs(Vector3.Dot(off, outward)) < 0.5f)
                    header = t;
            }
        if (header == null)
        {
            Debug.LogWarning("Basement stairs: couldn't find the wall piece above the basement doorway; the doorway wasn't widened.");
            return;
        }
        Bounds h = header.GetComponent<Collider>().bounds;
        float centerA = Vector3.Dot(h.center, across);
        float oldWidth = Mathf.Abs(Vector3.Dot(h.size, across));
        if (oldWidth >= target - 0.005f)
            return;
        float lo = centerA - oldWidth * 0.5f, hi = centerA + oldWidth * 0.5f;
        float newLo = centerA - target * 0.5f, newHi = centerA + target * 0.5f;

        StretchAlong(header, across, lo, hi, newLo, newHi);
        // Wall pieces (and their skirting) that end at the old edges.
        foreach (Transform t in header.parent.Cast<Transform>().ToList())
        {
            if (t == header)
                continue;
            Bounds b = WorldBounds(t);
            float a = Vector3.Dot(b.min, across), z = Vector3.Dot(b.max, across);
            if (Mathf.Abs(z - lo) < 0.03f)
                StretchAlong(t, across, a, z, a, newLo);
            else if (Mathf.Abs(a - hi) < 0.03f)
                StretchAlong(t, across, a, z, newHi, z);
        }

        // The door frame and hinge.
        Transform door = FindDeep(scene, "Basement door (open)");
        if (door != null)
        {
            Transform hinge = door.Find("Hinge");
            Transform scaler = door.Find("Frame (widened)");
            Transform frame = door.Cast<Transform>().FirstOrDefault(c => c != hinge && c != scaler);
            if (scaler == null && frame != null)
            {
                scaler = new GameObject("Frame (widened)").transform;
                scaler.SetParent(door, false);
                frame.SetParent(scaler, true);
            }
            if (scaler != null)
            {
                // The door's width runs along its own local X (see VigilLivingRoomSetup.PlaceDoor).
                Bounds fb = WorldBounds(scaler);
                float frameWidth = Mathf.Abs(Vector3.Dot(fb.size, across));
                float k = (target + 0.06f) / Mathf.Max(0.1f, frameWidth);
                Vector3 sc = scaler.localScale;
                scaler.localScale = new Vector3(sc.x * k, sc.y, sc.z);
            }
            if (hinge != null)
            {
                float side = Mathf.Sign(Vector3.Dot(hinge.position, across) - centerA);
                hinge.position += across * side * (target - oldWidth) * 0.5f;
            }
        }
        log.AppendLine($"- Living Room: basement doorway widened from {oldWidth:0.00} m to {target:0.00} m so the player fits through.");
    }

    /// <summary>Moves/scales `t` along `axis` so the world span [a0,a1] becomes [b0,b1].</summary>
    private static void StretchAlong(Transform t, Vector3 axis, float a0, float a1, float b0, float b1)
    {
        float oldLen = a1 - a0, newLen = b1 - b0;
        if (oldLen < 1e-4f || newLen < 1e-4f)
            return;
        // Which local axis lines up with `axis`.
        Vector3 la = t.InverseTransformDirection(axis);
        int i = Mathf.Abs(la.x) >= Mathf.Abs(la.y) && Mathf.Abs(la.x) >= Mathf.Abs(la.z) ? 0 : Mathf.Abs(la.y) >= Mathf.Abs(la.z) ? 1 : 2;
        Vector3 sc = t.localScale;
        sc[i] *= newLen / oldLen;
        // Scale about the span's middle: keep the middle where the new middle should be.
        Vector3 oldMid = axis * ((a0 + a1) * 0.5f);
        Vector3 pivotOffset = t.position - (t.position - axis * Vector3.Dot(t.position, axis)) - oldMid;   // pivot relative to old middle, along axis
        t.localScale = sc;
        float along = Vector3.Dot(pivotOffset, axis) * (newLen / oldLen) + (b0 + b1) * 0.5f;
        t.position += axis * (along - Vector3.Dot(t.position, axis));
    }

    private static Bounds WorldBounds(Transform t)
    {
        Collider c = t.GetComponent<Collider>();
        if (c != null)
            return c.bounds;
        return RendererBounds(t);
    }

    // ------------------------------------------------------------------ the stairwell

    /// <summary>
    /// Builds a stairwell in `s`'s local space: origin on the floor at the outside face of the room's wall, centered on
    /// the doorway, +Z running away from the room. dir +1 climbs, -1 descends. Returns the trigger box in local space.
    /// Every piece is darker the farther it is from the doorway, ending in unlit black.
    /// </summary>
    private static Bounds BuildStairwell(Transform s, int dir, float width, float landing, float wallDepth, float headroom,
        Material stepMat, Material wallMat)
    {
        float stairsEnd = landing + Steps * StepRun;
        // Going up (seen from the Boiler Room) it goes dark quickly; going down (seen from the Living Room) the
        // steps stay readable for longer and sink into black near the bottom.
        System.Func<float, float> shade = dir > 0
            ? (System.Func<float, float>)(d => Shade(d, 0.25f, 0.95f + StepRun * 4.5f, 2f))
            : d => Shade(d, landing, stairsEnd + 0.1f, 1.5f);
        float end = stairsEnd + Beyond;
        float lastLevel = dir * Rise * Steps;
        float yMin = Mathf.Min(0f, lastLevel) - 0.3f;
        float ceilingY = Mathf.Max(0f, lastLevel) + headroom;
        float sideX = width * 0.5f + StairWall * 0.5f;

        // Floor: the landing reaches back through the doorway so there's no gap at the threshold.
        Cube(s, "Landing", new Vector3(0f, -0.05f, (landing - wallDepth) * 0.5f), new Vector3(width, 0.1f, landing + wallDepth), Dark(stepMat, shade(landing * 0.5f)));
        for (int i = 0; i < Steps; i++)
        {
            float z = landing + StepRun * (i + 0.5f);
            float top = dir * Rise * (i + 1);
            float bottom = dir > 0 ? -0.1f : yMin;
            Cube(s, $"Step {i + 1}", new Vector3(0f, (top + bottom) * 0.5f, z), new Vector3(width, top - bottom, StepRun), Dark(stepMat, shade(z)));
        }
        Cube(s, "Floor beyond (dark)", new Vector3(0f, lastLevel - 0.05f, stairsEnd + Beyond * 0.5f), new Vector3(width, 0.1f, Beyond), Black());

        // Walls and ceiling, in short pieces so each can be its own shade.
        var cuts = new List<float> { 0f, landing * 0.5f, landing };
        for (int i = 1; i <= Steps; i++)
            cuts.Add(landing + StepRun * i);
        cuts.Add(end);
        float wallH = ceilingY - yMin;
        for (int i = 0; i < cuts.Count - 1; i++)
        {
            float a = cuts[i], b = cuts[i + 1], mid = (a + b) * 0.5f, len = b - a;
            Material wm = Dark(wallMat, shade(mid));
            Cube(s, $"Stair wall (left) {i + 1}", new Vector3(-sideX, yMin + wallH * 0.5f, mid), new Vector3(StairWall, wallH, len), wm);
            Cube(s, $"Stair wall (right) {i + 1}", new Vector3(sideX, yMin + wallH * 0.5f, mid), new Vector3(StairWall, wallH, len), wm);
            GameObject ceiling = Cube(s, i == 0 ? "Stair ceiling" : $"Stair ceiling {i + 1}", new Vector3(0f, ceilingY + 0.05f, mid),
                new Vector3(width + StairWall * 2f, 0.1f, len), wm);
            ceiling.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
        }
        Cube(s, "Stair end wall", new Vector3(0f, yMin + wallH * 0.5f, end + StairWall * 0.5f), new Vector3(width + StairWall * 2f, wallH, StairWall), Black());

        // Going up: an invisible ramp over the step edges so the walk is smooth.
        if (dir > 0)
        {
            float rampLen = Mathf.Sqrt((Steps * StepRun) * (Steps * StepRun) + (Steps * Rise) * (Steps * Rise));
            float angle = Mathf.Atan2(Steps * Rise, Steps * StepRun) * Mathf.Rad2Deg;
            GameObject ramp = new GameObject("Stair ramp (invisible)");
            ramp.transform.SetParent(s, false);
            ramp.transform.localPosition = new Vector3(0f, Steps * Rise * 0.5f - 0.05f, landing + Steps * StepRun * 0.5f);
            ramp.transform.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            ramp.AddComponent<BoxCollider>().size = new Vector3(width, 0.1f, rampLen);
        }

        // Trigger: everything just past the doorway.
        float trigStart = TriggerPastDoor;
        float trigY0 = yMin, trigY1 = ceilingY;
        return new Bounds(new Vector3(0f, (trigY0 + trigY1) * 0.5f, (trigStart + end) * 0.5f),
                          new Vector3(width, trigY1 - trigY0, end - trigStart));
    }

    /// <summary>1 up to `start`, falling off to 0 (black) at `black`.</summary>
    private static float Shade(float distance, float start, float black, float power)
    {
        float t = Mathf.Clamp01((distance - start) / (black - start));
        float f = Mathf.Pow(1f - t, power);
        return Mathf.Round(f * 10f) / 10f;   // a handful of shared materials, not one per piece
    }

    private static void AddTravel(Transform parent, string name, Bounds localBox, string scene, string arriveAt, ExitDoor door, Vector3 roomSide)
    {
        GameObject trigger = new GameObject(name);
        trigger.transform.SetParent(parent, false);
        trigger.transform.position = parent.TransformPoint(localBox.center);
        StairTravel travel = trigger.AddComponent<StairTravel>();
        var t = new SerializedObject(travel);
        t.FindProperty("sceneToLoad").stringValue = scene;
        t.FindProperty("arriveAt").stringValue = arriveAt;
        t.FindProperty("size").vector3Value = AxisSize(parent, localBox.size);
        t.FindProperty("fadeDuration").floatValue = FadeDuration;
        t.FindProperty("door").objectReferenceValue = door;
        t.FindProperty("roomSide").vector3Value = roomSide;
        t.FindProperty("rememberKey").stringValue = DoorRemember;
        t.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ materials

    private static Material Dark(Material source, float shade)
    {
        if (shade <= 0f)
            return Black();
        if (source == null)
            source = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Stair grey" };
        if (shade >= 1f && AssetDatabase.Contains(source))
            return source;

        EnsureFolder();
        string baseName = source.name.Replace(" (Instance)", "");
        int pct = Mathf.RoundToInt(shade * 100f);
        string path = $"{MaterialFolder}/{baseName} {pct}%.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(source);
            AssetDatabase.CreateAsset(m, path);
        }
        else
        {
            m.CopyPropertiesFromMaterial(source);
        }
        foreach (string prop in new[] { "_BaseColor", "_Color" })
            if (m.HasProperty(prop))
            {
                Color c = source.GetColor(prop) * shade;
                c.a = 1f;
                m.SetColor(prop, c);
            }
        if (m.HasProperty("_Smoothness"))
            m.SetFloat("_Smoothness", source.GetFloat("_Smoothness") * shade);
        m.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Black()
    {
        EnsureFolder();
        string path = $"{MaterialFolder}/Stair darkness (black).mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            m = new Material(unlit);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.black);
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.black);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void EnsureFolder()
    {
        if (AssetDatabase.IsValidFolder(MaterialFolder))
            return;
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        AssetDatabase.CreateFolder("Assets/Materials", "BasementStairs");
    }

    /// <summary>The material on a child, undoing our own darkening if this stairwell was built by this script before.</summary>
    private static Material OriginalMaterial(Transform root, string childName)
    {
        Transform t = FindDeepUnder(root, childName);
        Renderer r = t != null ? t.GetComponent<Renderer>() : null;
        Material m = r != null ? r.sharedMaterial : null;
        if (m == null)
            return null;
        string path = AssetDatabase.GetAssetPath(m);
        if (!path.StartsWith(MaterialFolder))
            return m;
        // A darkened copy: find its source by name ("<source> 70%.mat").
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        int space = name.LastIndexOf(' ');
        string sourceName = space > 0 ? name.Substring(0, space) : name;
        foreach (string guid in AssetDatabase.FindAssets($"\"{sourceName}\" t:Material"))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!p.StartsWith(MaterialFolder) && System.IO.Path.GetFileNameWithoutExtension(p) == sourceName)
                return AssetDatabase.LoadAssetAtPath<Material>(p);
        }
        return null;
    }

    // ------------------------------------------------------------------ helpers

    private static GameObject Cube(Transform parent, string name, Vector3 localCenter, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localCenter;
        go.transform.localScale = size;
        if (mat != null)
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    private static void RenameChild(Transform frame, string name, Transform stairwell)
    {
        // Lookups use stairwell.Find(name), which only sees direct children; keep the frame's piece findable.
        Transform t = frame.Find(name);
        if (t != null)
            t.SetParent(stairwell, true);
    }

    private static Vector3 AxisSize(Transform t, Vector3 localSize)
    {
        Vector3 r = t.right * localSize.x, u = t.up * localSize.y, f = t.forward * localSize.z;
        return new Vector3(Mathf.Abs(r.x) + Mathf.Abs(u.x) + Mathf.Abs(f.x),
                           Mathf.Abs(r.y) + Mathf.Abs(u.y) + Mathf.Abs(f.y),
                           Mathf.Abs(r.z) + Mathf.Abs(u.z) + Mathf.Abs(f.z));
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private static Vector3 WallsCenter(Scene scene, Vector3 fallback)
    {
        Bounds? all = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == BoilerStairsName)
                continue;
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            {
                if (!c.name.StartsWith("Wall"))
                    continue;
                if (all == null) all = c.bounds;
                else { Bounds b = all.Value; b.Encapsulate(c.bounds); all = b; }
            }
        }
        return all?.center ?? fallback;
    }

    private static Material MaterialOf(Scene scene, string objectName)
    {
        Transform t = FindDeep(scene, objectName);
        Renderer r = t != null ? t.GetComponent<Renderer>() : null;
        return r != null ? r.sharedMaterial : null;
    }

    private static Bounds RendererBounds(Transform target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(target.position, Vector3.one * 0.1f);
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    /// <summary>Height of the floor below `from`, counting only colliders in `scene` (other open scenes overlap in space).</summary>
    private static float FloorY(Scene scene, Vector3 from, float fallback)
    {
        RaycastHit[] hits = Physics.RaycastAll(from, Vector3.down, 50f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
            if (hit.collider.gameObject.scene == scene && hit.point.y > best && hit.point.y < from.y
                && hit.collider.GetComponentInParent<PlayerController>() == null
                && hit.collider.transform.root.name != BoilerStairsName)
                best = hit.point.y;
        return float.IsNegativeInfinity(best) ? fallback : best;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T found = root.GetComponentInChildren<T>(true);
            if (found != null)
                return found;
        }
        return null;
    }

    private static Transform FindDeep(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform t = FindDeepUnder(root.transform, name);
            if (t != null)
                return t;
        }
        return null;
    }

    private static Transform FindDeepUnder(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name)
                return t;
        return null;
    }

    private static Transform FindOrCreate(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name)
                return root.transform;
        GameObject go = new GameObject(name);
        SceneManager.MoveGameObjectToScene(go, scene);
        return go.transform;
    }

    private static void SetSpawnId(GameObject go, string id)
    {
        SpawnPoint point = go.GetComponent<SpawnPoint>();
        if (point == null)
            point = go.AddComponent<SpawnPoint>();
        var so = new SerializedObject(point);
        so.FindProperty("id").stringValue = id;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
