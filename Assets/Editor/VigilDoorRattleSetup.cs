using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup for the Garage scene: Vigil > Set Up Door Rattles.
/// Clicking the locked house door, or the garage door while it's still shut, plays a door rattle.
/// Adds a DoorRattle to each (and a collider to the house door if it has none). Safe to run again.
/// The first time Unity compiles this with the Garage scene open, it runs by itself. Save the scene afterwards.
/// </summary>
[InitializeOnLoad]
public static class VigilDoorRattleSetup
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string RattleSoundPath = "Assets/Audio/door-rattle.wav";
    private static readonly string[] DoorNames = { "Locked house door", "Closed wooden garage door" };

    static VigilDoorRattleSetup()
    {
        string flag = "Vigil.DoorRattle.SetUp.v1." + Application.dataPath.GetHashCode();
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
            Build(active);
        };
    }

    [MenuItem("Vigil/Set Up Door Rattles")]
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
            EditorUtility.DisplayDialog("Vigil setup", "Open the Garage scene first.", "OK");
            return;
        }
        Build(scene);
    }

    private static void Build(Scene scene)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(RattleSoundPath);
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Set Up Door Rattles");
        int undoGroup = Undo.GetCurrentGroup();

        string done = "";
        foreach (string doorName in DoorNames)
        {
            GameObject door = GameObject.Find(doorName);
            if (door == null)
            {
                Debug.LogWarning($"Door rattle: no \"{doorName}\" in the scene.");
                continue;
            }

            if (door.GetComponentInChildren<Collider>() == null)
            {
                BoxCollider box = Undo.AddComponent<BoxCollider>(door);
                Bounds local = LocalBounds(door.transform);
                box.center = local.center;
                box.size = local.size;
            }

            DoorRattle rattle = door.GetComponent<DoorRattle>();
            if (rattle == null)
                rattle = Undo.AddComponent<DoorRattle>(door);
            SerializedObject so = new SerializedObject(rattle);
            so.FindProperty("rattleSound").objectReferenceValue = clip;
            so.ApplyModifiedProperties();
            done += $" \"{doorName}\"";
        }

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Door rattles set up on{done}. Save the scene (Ctrl+S).");
    }

    /// <summary>Bounds of all renderers under root, in root's local space.</summary>
    private static Bounds LocalBounds(Transform root)
    {
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);
        bool any = false;
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null)
                continue;
            Matrix4x4 m = root.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            Bounds mb = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(c);
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }
}
