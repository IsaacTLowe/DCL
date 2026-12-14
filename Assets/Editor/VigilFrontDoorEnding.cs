using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Link Front Door To Ending Scene 2 (Living Room).
/// Once the front door is unlocked (front door key) and open, stepping out through the doorway stops the run clock
/// (counted as a win), does a quick fade to black and plays EndingScene2.
///  - The front door no longer shows the "you escaped" win message when it opens (winOnOpen off); the clock stops as
///    the player walks out instead.
///  - A StairTravel trigger ("Front door exit (to Ending Scene 2)") covers the doorway and the porch just outside it.
///    It reaches a little inside the doorway too, so it fires as soon as the player steps into the open door.
/// If LivingRoom is open, the change goes into it and you save (Ctrl+S); otherwise it's opened, changed and saved.
/// Runs by itself once after Unity compiles it. Safe to run again.
/// </summary>
[InitializeOnLoad]
public static class VigilFrontDoorEnding
{
    private const string ScenePath = "Assets/Scenes/LivingRoom.unity";
    private const string DoorName = "Front door (locked)";
    private const string TriggerName = "Front door exit (to Ending Scene 2)";
    private const string EndingScene = "EndingScene2";
    private const float FadeDuration = 0.35f;

    static VigilFrontDoorEnding()
    {
        string flag = "Vigil.FrontDoorEnding.v1." + Application.dataPath.GetHashCode();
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

    [MenuItem("Vigil/Link Front Door To Ending Scene 2 (Living Room)")]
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
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool wasOpen = scene.IsValid() && scene.isLoaded;
        if (!wasOpen)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);

        bool ok = Link(scene, out string report);
        if (ok)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasOpen)
                EditorSceneManager.SaveScene(scene);
        }
        if (!wasOpen)
            EditorSceneManager.CloseScene(scene, true);
        Debug.Log("Vigil front door: " + report + (ok && wasOpen ? " Save the Living Room (Ctrl+S) to keep it." : ""));
    }

    private static bool Link(Scene scene, out string report)
    {
        ExitDoor door = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (ExitDoor d in root.GetComponentsInChildren<ExitDoor>(true))
                if (d.name == DoorName || door == null)
                    door = d;
        if (door == null)
        {
            report = "no front door (ExitDoor) in the Living Room.";
            return false;
        }

        var doorSo = new SerializedObject(door);
        doorSo.FindProperty("winOnOpen").boolValue = false;
        doorSo.ApplyModifiedPropertiesWithoutUndo();

        // The doorway, from the door's panel: which way is outside, and how wide.
        Transform panel = doorSo.FindProperty("panel").objectReferenceValue as Transform;
        Bounds pb = RendererBounds(panel != null ? panel : door.transform);
        bool widthAlongX = pb.size.x >= pb.size.z;
        Vector3 normal = widthAlongX ? Vector3.forward : Vector3.right;
        float width = widthAlongX ? pb.size.x : pb.size.z;
        Vector3 roomCenter = RoomCenter(scene, pb.center);
        Vector3 outward = Vector3.Dot(pb.center - roomCenter, normal) >= 0f ? normal : -normal;
        Vector3 across = widthAlongX ? Vector3.right : Vector3.forward;

        // From 0.45 m inside the door (where the player's middle is when they step into the opening) to 2 m outside.
        const float inside = 0.45f, outside = 2f;
        float doorPlane = Vector3.Dot(pb.center, outward);
        Vector3 floorCenter = new Vector3(pb.center.x, pb.min.y, pb.center.z);
        Vector3 center = floorCenter + outward * ((outside - inside) * 0.5f + (doorPlane - Vector3.Dot(floorCenter, outward))) + Vector3.up * 1.5f;
        Vector3 size = Abs(across * (width + 0.1f)) + Vector3.up * 3f + Abs(outward * (inside + outside));

        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == TriggerName)
                Object.DestroyImmediate(root);
        GameObject trigger = new GameObject(TriggerName);
        SceneManager.MoveGameObjectToScene(trigger, scene);
        trigger.transform.position = center;
        StairTravel travel = trigger.AddComponent<StairTravel>();
        var t = new SerializedObject(travel);
        t.FindProperty("sceneToLoad").stringValue = EndingScene;
        t.FindProperty("arriveAt").stringValue = "";
        t.FindProperty("size").vector3Value = size;
        t.FindProperty("fadeDuration").floatValue = FadeDuration;
        t.FindProperty("door").objectReferenceValue = door;
        t.FindProperty("roomSide").vector3Value = pb.center - outward * 3f;
        t.FindProperty("rememberKey").stringValue = "";
        t.FindProperty("stopClock").boolValue = true;
        t.ApplyModifiedPropertiesWithoutUndo();

        bool inBuild = System.Array.Exists(EditorBuildSettings.scenes, s => s.path.EndsWith("/" + EndingScene + ".unity") && s.enabled);
        report = $"walking out of the open front door now stops the clock, fades ({FadeDuration} s) and plays {EndingScene}." +
                 (inBuild ? "" : $" WARNING: {EndingScene} isn't in the build list, so it won't load.");
        return true;
    }

    private static Vector3 RoomCenter(Scene scene, Vector3 fallback)
    {
        Bounds? all = null;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            {
                if (!c.name.StartsWith("Wall"))
                    continue;
                if (all == null) all = c.bounds;
                else { Bounds b = all.Value; b.Encapsulate(c.bounds); all = b; }
            }
        return all?.center ?? fallback;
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

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
