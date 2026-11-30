using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup for the Garage scene: Vigil > Set Up Key Puzzle (Garage).
/// Puts the two-house-keys puzzle on the old work table, next to the forgotten mug. Click the keys to
/// lean over the table (same controls as the boiler room's LetterPuzzle): drag to move, right-click/R and
/// Q to turn, Esc to stand up. Flip the nickel key and slide the brass key on, ends offset, and the gaps
/// between the teeth glow red as the code 735.
/// The scene changes are one Undo step. Save the scene afterwards. Safe to delete this file once saved.
/// Running it again offers to replace the existing KeyPuzzle.
/// The first time Unity compiles this with the Garage scene open, it places the puzzle by itself
/// (no dialogs) and leaves the scene unsaved so you can look before saving.
/// </summary>
[InitializeOnLoad]
public static class VigilKeyPuzzleSetup
{
    static VigilKeyPuzzleSetup()
    {
        string flag = "Vigil.KeyPuzzle.AutoPlaced." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            Scene active = SceneManager.GetActiveScene();
            if (active.path != GarageScenePath)
                return;   // not open: use the menu item later
            EditorPrefs.SetBool(flag, true);
            if (GameObject.Find(PuzzleName) == null)
                Build(active, false);
        };
    }

    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string ArtFolder = "Assets/Art/KeyPuzzle";
    private const string KeyATexturePath = ArtFolder + "/KeyA_Brass.png";
    private const string KeyBTexturePath = ArtFolder + "/KeyB_Nickel.png";
    private const string MaterialFolderParent = "Assets/Materials";
    private const string MaterialFolder = "Assets/Materials/KeyPuzzle";
    private const string RotateSoundPath = "Assets/Audio/key-turn.wav";
    private const string SolveSoundPath = "Assets/Audio/key-lock.wav";
    private const string PuzzleName = "KeyPuzzle";
    private const string TableName = "Old household work table";
    private const string TableColliderName = "Old household work table collision";

    // ---- placement (world space) ----
    // The table runs along Z. The mug sits at z ≈ -1.1 and the books at z ≈ -0.57, so use the free end.
    private static readonly Vector2 SpotXZ = new Vector2(3.70f, -1.45f);
    private const float Yaw = 90f;          // top of the focus view points at the wall (+X), away from the player
    private const float FallbackTopY = 0.86f;
    private const float Lift = 0.001f;

    // ---- art ----
    // The PNGs are drawn at 4 px per design unit; the design is 16 units per tooth.
    private const float MetersPerUnit = 0.0003f;                          // one tooth = 4.8 mm
    private static readonly Vector2 KeyASize = new Vector2(652f, 202f);   // design units
    private static readonly Vector2 KeyBSize = new Vector2(646f, 234f);
    // Centers in the shared design frame (y down) when SOLVED: B is turned to mesh with A, ends offset 6 teeth.
    private static readonly Vector2 KeyACenter = new Vector2(144f, 15f);
    private static readonly Vector2 KeyBCenter = new Vector2(221f, 117f);
    // The tooth area where the code appears, in the same frame.
    private static readonly Rect CodeZone = new Rect(0f, 0f, 368f, 112f);

    [MenuItem("Vigil/Set Up Key Puzzle (Garage)")]
    [MenuItem("Assets/Vigil - Set Up Key Puzzle (Garage)", false, 1)]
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
            if (!EditorUtility.DisplayDialog("Vigil setup", "This adds the key puzzle to the Garage scene. Open it now?", "Open Garage", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(GarageScenePath, OpenSceneMode.Single);
        }

        Build(scene, true);
    }

    private static void Build(Scene scene, bool interactive)
    {
        Texture2D texA = PrepareTexture(KeyATexturePath);
        Texture2D texB = PrepareTexture(KeyBTexturePath);
        if (texA == null || texB == null)
        {
            if (!interactive)
            {
                Debug.LogWarning("Key puzzle art missing; run Vigil > Set Up Key Puzzle (Garage) after it imports.");
                return;
            }
            EditorUtility.DisplayDialog("Vigil setup", $"Key art is missing. Expected:\n{KeyATexturePath}\n{KeyBTexturePath}", "OK");
            return;
        }

        GameObject existing = GameObject.Find(PuzzleName);
        if (existing != null)
        {
            if (!interactive)
                return;
            if (!EditorUtility.DisplayDialog("Vigil setup", "A KeyPuzzle is already in the scene. Replace it?", "Replace", "Cancel"))
                return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Set Up Key Puzzle");
        int undoGroup = Undo.GetCurrentGroup();

        if (existing != null)
            Undo.DestroyObjectImmediate(existing);

        Material brass = MakeLitMaterial("KeyA_Brass", texA);
        Material nickel = MakeLitMaterial("KeyB_Nickel", texB);
        Material glowMat = MakeGlowMaterial();

        float topY = FindTableTop();
        GameObject root = new GameObject(PuzzleName);
        Undo.RegisterCreatedObjectUndo(root, "Create KeyPuzzle");
        root.transform.SetPositionAndRotation(new Vector3(SpotXZ.x, topY + Lift, SpotXZ.y), Quaternion.Euler(0f, Yaw, 0f));

        // A thin box over the play area so clicking anywhere near the keys leans you over the table.
        BoxCollider area = root.AddComponent<BoxCollider>();
        area.size = new Vector3(0.40f, 0.004f, 0.30f);
        area.center = new Vector3(0f, 0.002f, 0f);

        // Solved layout, centered on the root. Design y points down = local -Z.
        Vector2 mid = (KeyACenter + KeyBCenter) * 0.5f;
        Vector3 posA = DesignToLocal(KeyACenter - mid, 0.001f);
        Vector3 posB = DesignToLocal(KeyBCenter - mid, 0.002f);

        GameObject keyA = MakeKey(root.transform, "KeyA_Brass", posA, KeyASize * MetersPerUnit, brass);
        GameObject keyB = MakeKey(root.transform, "KeyB_Nickel", posB, KeyBSize * MetersPerUnit, nickel);

        // Red glow under the tooth area, child of key B so it moves with it. Off until solved.
        GameObject glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
        glow.name = "CodeGlow";
        Object.DestroyImmediate(glow.GetComponent<Collider>());
        glow.transform.SetParent(keyB.transform, false);
        glow.transform.localPosition = DesignToLocal(CodeZone.center - KeyBCenter, -0.0006f);
        glow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        glow.transform.localScale = new Vector3(CodeZone.width * MetersPerUnit, CodeZone.height * MetersPerUnit, 1f);
        glow.GetComponent<MeshRenderer>().sharedMaterial = glowMat;
        glow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        KeyPuzzle puzzle = root.AddComponent<KeyPuzzle>();
        SerializedObject so = new SerializedObject(puzzle);
        so.FindProperty("glow").objectReferenceValue = glow;
        so.FindProperty("code").stringValue = "735";
        AudioClip rotate = AssetDatabase.LoadAssetAtPath<AudioClip>(RotateSoundPath);
        if (rotate != null)
            so.FindProperty("rotateSound").objectReferenceValue = rotate;
        AudioClip solve = AssetDatabase.LoadAssetAtPath<AudioClip>(SolveSoundPath);
        if (solve != null)
            so.FindProperty("solveSound").objectReferenceValue = solve;
        so.ApplyModifiedPropertiesWithoutUndo();
        glow.SetActive(false);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
        Debug.Log($"Key puzzle placed on the work table at {root.transform.position}. Save the scene (Ctrl+S).", root);
    }

    private static Vector3 DesignToLocal(Vector2 design, float height) =>
        new Vector3(design.x * MetersPerUnit, height, -design.y * MetersPerUnit);

    private static GameObject MakeKey(Transform parent, string name, Vector3 localPosition, Vector2 size, Material material)
    {
        GameObject key = new GameObject(name);
        key.transform.SetParent(parent, false);
        key.transform.localPosition = localPosition;

        BoxCollider box = key.AddComponent<BoxCollider>();
        box.size = new Vector3(size.x, 0.002f, size.y);

        GameObject art = GameObject.CreatePrimitive(PrimitiveType.Quad);
        art.name = "Art";
        Object.DestroyImmediate(art.GetComponent<Collider>());
        art.transform.SetParent(key.transform, false);
        art.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // lie flat, texture top = forward
        art.transform.localScale = new Vector3(size.x, size.y, 1f);
        MeshRenderer renderer = art.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;

        PuzzleKey puzzleKey = key.AddComponent<PuzzleKey>();
        SerializedObject so = new SerializedObject(puzzleKey);
        so.FindProperty("art").objectReferenceValue = renderer;
        so.ApplyModifiedPropertiesWithoutUndo();
        return key;
    }

    /// <summary>Top of the work table: the model's bounds if it's there, else the collision box, else a constant.</summary>
    private static float FindTableTop()
    {
        float? colliderTop = null;
        GameObject collision = GameObject.Find(TableColliderName);
        if (collision != null && collision.TryGetComponent(out Collider c))
            colliderTop = c.bounds.max.y;

        GameObject table = GameObject.Find(TableName);
        if (table != null)
        {
            Renderer[] renderers = table.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                foreach (Renderer r in renderers)
                    b.Encapsulate(r.bounds);
                // Trust the model unless it's far off the collision box (e.g. a raised back panel).
                if (colliderTop == null || Mathf.Abs(b.max.y - colliderTop.Value) < 0.08f)
                    return b.max.y;
            }
        }

        if (colliderTop != null)
            return colliderTop.Value;

        Debug.LogWarning($"Couldn't find '{TableName}'. Using y = {FallbackTopY}; move KeyPuzzle onto the table by hand.");
        return FallbackTopY;
    }

    private static Texture2D PrepareTexture(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                return null;
        }

        bool changed = importer.textureType != TextureImporterType.Default || !importer.isReadable ||
                       !importer.alphaIsTransparency || importer.wrapMode != TextureWrapMode.Clamp ||
                       importer.npotScale != TextureImporterNPOTScale.None || importer.maxTextureSize < 4096;
        if (changed)
        {
            importer.textureType = TextureImporterType.Default;
            importer.isReadable = true;            // PuzzleKey reads alpha so clicks pass through the gaps
            importer.alphaIsTransparency = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = true;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static void EnsureMaterialFolder()
    {
        if (!AssetDatabase.IsValidFolder(MaterialFolderParent))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder(MaterialFolderParent, "KeyPuzzle");
    }

    private static Material MakeLitMaterial(string name, Texture2D texture)
    {
        EnsureMaterialFolder();
        string path = $"{MaterialFolder}/{name}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        mat.mainTexture = texture;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.5f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.3f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.45f);
        mat.EnableKeyword("_ALPHATEST_ON");
        mat.SetOverrideTag("RenderType", "TransparentCutout");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material MakeGlowMaterial()
    {
        EnsureMaterialFolder();
        string path = $"{MaterialFolder}/KeyCodeGlow.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }

        Color red = new Color(1f, 0.23f, 0.19f, 1f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", red);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", red);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
