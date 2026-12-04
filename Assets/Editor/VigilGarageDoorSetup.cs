using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup for the Garage scene: Vigil > Set Up Garage Door Opener.
/// Groups the closed garage door's sections and panels into four rows (bottom first), adds a GarageDoor
/// to the door so it rolls open when the garage switch is thrown with the breaker on, and puts invisible
/// walls around the front yard so the player can walk out onto the driveway but not off into the dark.
/// One Undo step. Save the scene afterwards. Safe to run again.
/// The first time Unity compiles this with the Garage scene open, it runs by itself.
/// </summary>
[InitializeOnLoad]
public static class VigilGarageDoorSetup
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string DoorName = "Closed wooden garage door";
    private const string BackingName = "Door solid back and collision";
    private const string HandleName = "Simple manual pull handle";
    private const string BoundaryName = "Yard boundary (invisible)";
    private const string MotorSoundPath = "Assets/Audio/garage-door-motor.wav";
    private const int RowCount = 4;
    private const float RowHeight = 0.66f;
    private const float DoorBottom = 0.02f;

    static VigilGarageDoorSetup()
    {
        string flag = "Vigil.GarageDoor.SetUp.v1." + Application.dataPath.GetHashCode();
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

    [MenuItem("Vigil/Set Up Garage Door Opener")]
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
        GameObject door = GameObject.Find(DoorName);
        if (door == null)
        {
            Debug.LogWarning($"Garage door setup: no object named \"{DoorName}\" in the scene.");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Set Up Garage Door Opener");
        int undoGroup = Undo.GetCurrentGroup();

        Transform root = door.transform;
        Transform[] rows = MakeRows(root);
        if (rows == null)
        {
            Undo.CollapseUndoOperations(undoGroup);
            return;
        }

        Transform backing = root.Find(BackingName);
        GarageDoor opener = door.GetComponent<GarageDoor>();
        if (opener == null)
            opener = Undo.AddComponent<GarageDoor>(door);

        SerializedObject so = new SerializedObject(opener);
        SerializedProperty rowArray = so.FindProperty("rows");
        rowArray.arraySize = rows.Length;
        for (int i = 0; i < rows.Length; i++)
            rowArray.GetArrayElementAtIndex(i).objectReferenceValue = rows[i];
        so.FindProperty("rowHeight").floatValue = RowHeight;
        so.FindProperty("trackTop").floatValue = DoorBottom + RowHeight * RowCount;
        SetSingle(so.FindProperty("hideWhenOpening"), backing != null ? backing.GetComponent<Renderer>() : null);
        SetSingle(so.FindProperty("disableWhenOpen"), backing != null ? backing.GetComponent<Collider>() : null);
        so.FindProperty("switchBox").objectReferenceValue = Object.FindAnyObjectByType<SwitchBox>();
        so.FindProperty("motorSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(MotorSoundPath);
        so.ApplyModifiedProperties();

        BuildBoundary();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = door;
        Debug.Log("Garage door opener set up: the door opens when the garage switch is thrown with the breaker on. Save the scene (Ctrl+S).", door);
    }

    /// <summary>
    /// Puts each door section, its panels and the pull handle under a "Door row N" pivot at the row's center.
    /// If the rows already exist, returns them as they are.
    /// </summary>
    private static Transform[] MakeRows(Transform root)
    {
        var rows = new Transform[RowCount];
        bool allThere = true;
        for (int i = 0; i < RowCount; i++)
        {
            rows[i] = root.Find($"Door row {i}");
            allThere &= rows[i] != null;
        }
        if (allThere)
            return rows;

        Transform section0 = root.Find("Wooden door section 0");
        if (section0 == null)
        {
            Debug.LogWarning("Garage door setup: couldn't find \"Wooden door section 0\" under the door.");
            return null;
        }
        float rowZ = section0.localPosition.z;

        // Decide every child's row before reparenting anything.
        var moves = new List<(Transform child, int row)>();
        foreach (Transform child in root)
        {
            string n = child.name;
            bool isDoorPiece = n.StartsWith("Wooden door section") || n.StartsWith("Inset door panel") || n == HandleName;
            if (!isDoorPiece)
                continue;
            int row = Mathf.Clamp(Mathf.FloorToInt((child.localPosition.y - DoorBottom) / RowHeight), 0, RowCount - 1);
            moves.Add((child, row));
        }

        for (int i = 0; i < RowCount; i++)
        {
            if (rows[i] != null)
                continue;
            GameObject pivot = new GameObject($"Door row {i}");
            Undo.RegisterCreatedObjectUndo(pivot, "Create door row");
            pivot.transform.SetParent(root, false);
            pivot.transform.localPosition = new Vector3(0f, DoorBottom + RowHeight * (i + 0.5f), rowZ);
            rows[i] = pivot.transform;
        }

        foreach ((Transform child, int row) in moves)
            Undo.SetTransformParent(child, rows[row], true, "Group door row");
        return rows;
    }

    /// <summary>
    /// Invisible walls around the front yard: down both sides, across at the sidewalk, and back to the
    /// garage's front wall, so the player can go out on the driveway and lawn but not wander into the dark.
    /// </summary>
    private static void BuildBoundary()
    {
        GameObject old = GameObject.Find(BoundaryName);
        if (old != null)
            Undo.DestroyObjectImmediate(old);

        GameObject root = new GameObject(BoundaryName);
        Undo.RegisterCreatedObjectUndo(root, "Create yard boundary");
        const float front = 14.2f, back = 4.65f, side = 11f, height = 4f;
        Wall(root.transform, "Left", new Vector3(-side, height * 0.5f, (front + back) * 0.5f), new Vector3(0.3f, height, front - back));
        Wall(root.transform, "Right", new Vector3(side, height * 0.5f, (front + back) * 0.5f), new Vector3(0.3f, height, front - back));
        Wall(root.transform, "Street side", new Vector3(0f, height * 0.5f, front), new Vector3(side * 2f, height, 0.3f));
        Wall(root.transform, "Beside garage left", new Vector3(-(4.7f + side) * 0.5f, height * 0.5f, back), new Vector3(side - 4.7f, height, 0.3f));
        Wall(root.transform, "Beside garage right", new Vector3((4.7f + side) * 0.5f, height * 0.5f, back), new Vector3(side - 4.7f, height, 0.3f));
    }

    private static void Wall(Transform parent, string name, Vector3 center, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    private static void SetSingle(SerializedProperty array, Object value)
    {
        array.arraySize = value != null ? 1 : 0;
        if (value != null)
            array.GetArrayElementAtIndex(0).objectReferenceValue = value;
    }
}
