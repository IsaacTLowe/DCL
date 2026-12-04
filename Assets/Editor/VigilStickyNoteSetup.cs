using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup for the Garage scene: Vigil > Add Key Hint Sticky Note (Garage).
/// Sticks a handwritten note on the wall above the key puzzle on the work table:
///   "He told me to let them bite. Half a secret each. Like us."
/// The player can click it to read it up close (InspectableItem).
/// The first time Unity compiles this with the Garage scene open, it places the note by itself and leaves
/// the scene unsaved. One Undo step. Save the scene afterwards. Running it again replaces the note.
/// </summary>
[InitializeOnLoad]
public static class VigilStickyNoteSetup
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string TexturePath = "Assets/Art/KeyPuzzle/StickyNote_KeyHint.png";
    private const string MaterialPath = "Assets/Materials/KeyPuzzle/StickyNote_KeyHint.mat";
    private const string NoteName = "Key Hint Sticky Note";
    private const string PuzzleName = "KeyPuzzle";

    // Above the key puzzle (falls back to these if the puzzle isn't in the scene).
    private static readonly Vector3 FallbackAim = new Vector3(3.70f, 1.27f, -1.45f);
    private const float HeightAboveTable = 0.42f;   // note center above the table top
    private const float FallbackWallX = 4.49f;      // inner face of the east wall, if the raycast misses
    private const float Size = 0.15f;               // bigger than a real 76 mm note so players notice it
    private const float Thickness = 0.0012f;
    private const float Tilt = -4f;                 // stuck on a little crooked

    static VigilStickyNoteSetup()
    {
        string flag = "Vigil.StickyNote.AutoPlaced.v3." + Application.dataPath.GetHashCode();   // v3: rebuilds the note at the larger size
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
            Build(active, false);   // places it, or replaces an older version
        };
    }

    [MenuItem("Vigil/Add Key Hint Sticky Note (Garage)")]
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
            if (!EditorUtility.DisplayDialog("Vigil setup", "This adds the sticky note to the Garage scene. Open it now?", "Open Garage", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(GarageScenePath, OpenSceneMode.Single);
        }
        Build(scene, true);
    }

    private static void Build(Scene scene, bool interactive)
    {
        Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (texture == null)
        {
            Debug.LogWarning($"Sticky note art missing at {TexturePath}.");
            return;
        }

        GameObject existing = GameObject.Find(NoteName);
        if (existing != null && interactive &&
            !EditorUtility.DisplayDialog("Vigil setup", "The sticky note is already in the scene. Replace it?", "Replace", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Add Key Hint Sticky Note");
        int undoGroup = Undo.GetCurrentGroup();
        if (existing != null)
            Undo.DestroyObjectImmediate(existing);

        // Aim from just above the key puzzle toward the east wall (+X), and stick the note where it hits.
        Vector3 aim = FallbackAim;
        GameObject puzzle = GameObject.Find(PuzzleName);
        if (puzzle != null)
            aim = puzzle.transform.position + Vector3.up * HeightAboveTable;

        Vector3 position;
        Vector3 wallNormal;
        if (Physics.Raycast(aim, Vector3.right, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore) &&
            hit.collider.GetComponentInParent<KeyPuzzle>() == null)
        {
            wallNormal = hit.normal;
            position = hit.point + hit.normal * (Thickness * 0.5f + 0.0005f);
        }
        else
        {
            Debug.LogWarning("Sticky note: didn't hit the east wall, using a fixed spot. Nudge it onto the wall if needed.");
            wallNormal = Vector3.left;
            position = new Vector3(FallbackWallX, aim.y, aim.z);
        }

        // Root holds the collider and InspectableItem; a quad on each side shows the art (front) and plain paper (back).
        // Quads are used instead of a cube because a cube's faces don't all map the texture upright.
        GameObject note = new GameObject(NoteName);
        Undo.RegisterCreatedObjectUndo(note, "Create sticky note");
        // Local -Z points out of the wall, toward the room.
        Quaternion faceRoom = Quaternion.LookRotation(-wallNormal, Vector3.up);
        note.transform.SetPositionAndRotation(position, faceRoom * Quaternion.Euler(0f, 0f, Tilt));
        BoxCollider box = note.AddComponent<BoxCollider>();
        box.size = new Vector3(Size, Size, Thickness);

        Material front = MakeMaterial(texture);
        Material back = MakeBackMaterial();
        MakeFace(note.transform, "Front", new Vector3(0f, 0f, -Thickness * 0.5f), Quaternion.identity, front);
        MakeFace(note.transform, "Back", new Vector3(0f, 0f, Thickness * 0.5f), Quaternion.Euler(0f, 180f, 0f), back);

        InspectableItem inspectable = note.AddComponent<InspectableItem>();
        SerializedObject so = new SerializedObject(inspectable);
        so.FindProperty("displayName").stringValue = "Sticky note";
        so.FindProperty("description").stringValue = "Stuck on the wall above the work table.";
        // Open it straight on and the right way up, whatever angle the player looked at it from.
        so.FindProperty("useCustomStartRotation").boolValue = true;
        so.FindProperty("customStartRotation").vector3Value = Vector3.zero;
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = note;
        Debug.Log($"Sticky note placed at {note.transform.position}. Save the scene (Ctrl+S).", note);
    }

    private static void MakeFace(Transform parent, string name, Vector3 localPosition, Quaternion localRotation, Material material)
    {
        GameObject face = GameObject.CreatePrimitive(PrimitiveType.Quad);   // faces -Z, texture upright
        face.name = name;
        Object.DestroyImmediate(face.GetComponent<Collider>());
        face.transform.SetParent(parent, false);
        face.transform.localPosition = localPosition;
        face.transform.localRotation = localRotation;
        face.transform.localScale = new Vector3(Size, Size, 1f);
        MeshRenderer renderer = face.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static Material MakeBackMaterial()
    {
        const string path = "Assets/Materials/KeyPuzzle/StickyNote_Back.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        Color paper = new Color(0.93f, 0.84f, 0.36f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", paper);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", paper);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material MakeMaterial(Texture2D texture)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder("Assets/Materials/KeyPuzzle"))
            AssetDatabase.CreateFolder("Assets/Materials", "KeyPuzzle");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }
        mat.mainTexture = texture;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
