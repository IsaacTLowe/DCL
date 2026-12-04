using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup for the Garage scene: Vigil > Set Up Garage Switch Box.
/// A small metal box on the east wall, right of the garage door, next to the ladder, locked with a
/// 3-wheel combination padlock (code 735, from the key puzzle). Click it to inspect, click each wheel to
/// roll its digit. When the code is right the lock drops off; click the door to open it. Inside:
/// a "GARAGE SWITCH" lever and "BREAKER -" with a dot that is red until the breaker panel is powered.
/// The scene changes are one Undo step. Save the scene afterwards. Running it again replaces the box.
/// The first time Unity compiles this with the Garage scene open, it places the box by itself.
/// </summary>
[InitializeOnLoad]
public static class VigilSwitchBoxSetup
{
    private const string GarageScenePath = "Assets/Scenes/Garage.unity";
    private const string MaterialFolder = "Assets/Materials/SwitchBox";
    private const string BoxName = "Garage Switch Box";
    private const string Code = "735";
    private const string TickSoundPath = "Assets/Audio/dial-tick.wav";
    private const string UnlockSoundPath = "Assets/Audio/toolbox-latch.mp3";
    private const string DoorSoundPath = "Assets/Audio/toolbox-latch.mp3";
    private const string LeverSoundPath = "Assets/Audio/switch-clunk.wav";

    // ---- placement (world space) ----
    // East wall, between the ladder (z ≈ 2.45) and the corner by the garage door (z ≈ 4.5).
    private static readonly Vector3 Aim = new Vector3(4.0f, 1.35f, 3.05f);
    private const float FallbackWallX = 4.5f;

    // ---- box size (meters). Local frame: X = right, Y = up, -Z = out of the wall toward the player.
    private const float W = 0.26f, H = 0.34f, D = 0.10f, Sheet = 0.008f;
    private const float PadlockScale = 1.8f;      // how much bigger than a real padlock, so the digits are readable

    private struct Mats
    {
        public Material paint, interior, steel, brass, wheel, black, chrome, dotRed, dotGreen;
    }

    static VigilSwitchBoxSetup()
    {
        string flag = "Vigil.SwitchBox.AutoPlaced." + Application.dataPath.GetHashCode();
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
            if (GameObject.Find(BoxName) == null)
                Build(active, false);
        };
    }

    [MenuItem("Vigil/Set Up Garage Switch Box")]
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
            if (!EditorUtility.DisplayDialog("Vigil setup", "This adds the switch box to the Garage scene. Open it now?", "Open Garage", "Cancel"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            scene = EditorSceneManager.OpenScene(GarageScenePath, OpenSceneMode.Single);
        }
        Build(scene, true);
    }

    private static void Build(Scene scene, bool interactive)
    {
        GameObject existing = GameObject.Find(BoxName);
        if (existing != null && interactive &&
            !EditorUtility.DisplayDialog("Vigil setup", "The switch box is already in the scene. Replace it?", "Replace", "Cancel"))
            return;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Set Up Garage Switch Box");
        int undoGroup = Undo.GetCurrentGroup();
        if (existing != null)
            Undo.DestroyObjectImmediate(existing);

        Mats m = MakeMaterials();

        // ---- find the wall ----
        Vector3 position;
        Vector3 normal;
        if (Physics.Raycast(Aim, Vector3.right, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore))
        {
            position = hit.point;
            normal = hit.normal;
        }
        else
        {
            Debug.LogWarning("Switch box: didn't hit the east wall, using a fixed spot. Nudge it onto the wall if needed.");
            position = new Vector3(FallbackWallX, Aim.y, Aim.z);
            normal = Vector3.left;
        }

        GameObject root = new GameObject(BoxName);
        Undo.RegisterCreatedObjectUndo(root, "Create switch box");
        root.transform.SetPositionAndRotation(position + normal * 0.001f, Quaternion.LookRotation(-normal, Vector3.up));
        Transform r = root.transform;

        // ---- body: open-front box made of five sheets ----
        Block(r, "Back", new Vector3(0f, 0f, -Sheet * 0.5f), new Vector3(W, H, Sheet), m.paint);
        Block(r, "Left", new Vector3(-W * 0.5f + Sheet * 0.5f, 0f, -D * 0.5f), new Vector3(Sheet, H, D), m.paint);
        Block(r, "Right", new Vector3(W * 0.5f - Sheet * 0.5f, 0f, -D * 0.5f), new Vector3(Sheet, H, D), m.paint);
        Block(r, "Top", new Vector3(0f, H * 0.5f - Sheet * 0.5f, -D * 0.5f), new Vector3(W, Sheet, D), m.paint);
        Block(r, "Bottom", new Vector3(0f, -H * 0.5f + Sheet * 0.5f, -D * 0.5f), new Vector3(W, Sheet, D), m.paint);
        Block(r, "Inner panel", new Vector3(0f, 0f, -Sheet - 0.0005f), new Vector3(W - 2f * Sheet, H - 2f * Sheet, 0.001f), m.interior, false);
        Block(r, "Staple", new Vector3(W * 0.5f - 0.004f, 0f, -D - 0.018f), new Vector3(0.008f, 0.012f, 0.012f), m.steel, false);

        // ---- inside ----
        float labelZ = -Sheet - 0.0015f;
        Label(r, "Label Garage Switch", "GARAGE SWITCH", new Vector3(0f, 0.115f, labelZ), new Vector2(0.20f, 0.028f), Color.black);
        Label(r, "Label On", "ON", new Vector3(0f, 0.078f, labelZ), new Vector2(0.04f, 0.014f), Color.black);
        Label(r, "Label Off", "OFF", new Vector3(0f, -0.038f, labelZ), new Vector2(0.04f, 0.014f), Color.black);
        Label(r, "Label Breaker", "BREAKER -", new Vector3(-0.02f, -0.105f, labelZ), new Vector2(0.13f, 0.024f), Color.black);

        Block(r, "Switch plate", new Vector3(0f, 0.02f, -Sheet - 0.005f), new Vector3(0.05f, 0.08f, 0.01f), m.black, false);
        GameObject leverPivot = new GameObject("Garage switch lever");
        leverPivot.transform.SetParent(r, false);
        leverPivot.transform.localPosition = new Vector3(0f, 0.02f, -Sheet - 0.01f);
        Block(leverPivot.transform, "Lever", new Vector3(0f, 0f, -0.02f), new Vector3(0.009f, 0.009f, 0.04f), m.chrome);
        Sphere(leverPivot.transform, "Knob", new Vector3(0f, 0f, -0.04f), 0.014f, m.black);
        InspectPart leverPart = leverPivot.AddComponent<InspectPart>();
        SetBool(leverPart, "singleUse", false);

        GameObject dot = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        dot.name = "Breaker indicator";
        Object.DestroyImmediate(dot.GetComponent<Collider>());
        dot.transform.SetParent(r, false);
        dot.transform.localPosition = new Vector3(0.068f, -0.105f, -Sheet - 0.0015f);
        dot.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // flat face toward the player
        dot.transform.localScale = new Vector3(0.016f, 0.0015f, 0.016f);
        MeshRenderer dotRenderer = dot.GetComponent<MeshRenderer>();
        dotRenderer.sharedMaterial = m.dotRed;

        // ---- door, hinged on the left edge ----
        GameObject hinge = new GameObject("Door hinge");
        hinge.transform.SetParent(r, false);
        hinge.transform.localPosition = new Vector3(-W * 0.5f, 0f, -D);
        Block(hinge.transform, "Door", new Vector3(W * 0.5f, 0f, -0.005f), new Vector3(W, H, 0.01f), m.paint);
        Block(hinge.transform, "Hasp", new Vector3(W - 0.0175f, 0f, -0.012f), new Vector3(0.055f, 0.03f, 0.004f), m.steel);
        Block(hinge.transform, "Warning plate", new Vector3(W * 0.42f, 0.09f, -0.0105f), new Vector3(0.11f, 0.05f, 0.001f), m.interior, false);
        Label(hinge.transform, "Warning text", "DANGER\nKEEP CLOSED", new Vector3(W * 0.42f, 0.09f, -0.0112f), new Vector2(0.10f, 0.04f), new Color(0.6f, 0.05f, 0.03f));
        InspectPart doorPart = hinge.AddComponent<InspectPart>();
        SetString(doorPart, "useMessage", "");

        // ---- padlock through the staple ----
        GameObject padlockObject = new GameObject("Combination padlock");
        padlockObject.transform.SetParent(r, false);
        // Scaled up around the staple so the shackle still runs through it; at real size the dials were unreadable.
        Vector3 staplePosition = new Vector3(W * 0.5f - 0.004f, 0f, -D - 0.018f);
        padlockObject.transform.localPosition = staplePosition + (new Vector3(W * 0.5f - 0.004f, -0.04f, -D - 0.026f) - staplePosition) * PadlockScale;
        padlockObject.transform.localScale = Vector3.one * PadlockScale;
        Block(padlockObject.transform, "Lock body", Vector3.zero, new Vector3(0.052f, 0.058f, 0.022f), m.brass);

        GameObject shackle = new GameObject("Shackle");
        shackle.transform.SetParent(padlockObject.transform, false);
        shackle.transform.localPosition = new Vector3(0f, 0.029f, 0f);
        Rod(shackle.transform, "Left leg", new Vector3(-0.015f, 0.016f, 0f), 0.006f, 0.032f, m.steel);
        Rod(shackle.transform, "Right leg", new Vector3(0.015f, 0.016f, 0f), 0.006f, 0.032f, m.steel);
        Block(shackle.transform, "Top", new Vector3(0f, 0.032f, 0f), new Vector3(0.036f, 0.006f, 0.006f), m.steel, false);

        const float wheelRadius = 0.0085f, wheelWidth = 0.013f;
        InspectPart[] wheels = new InspectPart[3];
        for (int i = 0; i < 3; i++)
            wheels[i] = MakeWheel(padlockObject.transform, i, new Vector3((i - 1) * 0.016f, -0.006f, -0.008f), wheelRadius, wheelWidth, m);

        CodePadlock padlock = padlockObject.AddComponent<CodePadlock>();
        SerializedObject lockSo = new SerializedObject(padlock);
        lockSo.FindProperty("code").stringValue = Code;
        SerializedProperty wheelArray = lockSo.FindProperty("wheels");
        wheelArray.arraySize = wheels.Length;
        for (int i = 0; i < wheels.Length; i++)
            wheelArray.GetArrayElementAtIndex(i).objectReferenceValue = wheels[i];
        lockSo.FindProperty("shackle").objectReferenceValue = shackle.transform;
        lockSo.FindProperty("tickSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(TickSoundPath);
        lockSo.FindProperty("unlockSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(UnlockSoundPath);
        lockSo.ApplyModifiedPropertiesWithoutUndo();

        // ---- the box script and the inspect hook ----
        SwitchBox box = root.AddComponent<SwitchBox>();
        SerializedObject boxSo = new SerializedObject(box);
        boxSo.FindProperty("padlock").objectReferenceValue = padlock;
        boxSo.FindProperty("door").objectReferenceValue = doorPart;
        boxSo.FindProperty("doorSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(DoorSoundPath);
        boxSo.FindProperty("lever").objectReferenceValue = leverPart;
        boxSo.FindProperty("leverSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(LeverSoundPath);
        boxSo.FindProperty("breakerPanel").objectReferenceValue = Object.FindAnyObjectByType<BreakerPanel>();
        boxSo.FindProperty("indicator").objectReferenceValue = dotRenderer;
        boxSo.FindProperty("indicatorOff").objectReferenceValue = m.dotRed;
        boxSo.FindProperty("indicatorOn").objectReferenceValue = m.dotGreen;
        boxSo.ApplyModifiedPropertiesWithoutUndo();

        InspectableItem inspectable = root.AddComponent<InspectableItem>();
        SerializedObject itemSo = new SerializedObject(inspectable);
        itemSo.FindProperty("displayName").stringValue = "Switch box";
        itemSo.FindProperty("description").stringValue = "A metal box with a combination padlock. Click a wheel to turn it.";
        itemSo.FindProperty("useCustomStartRotation").boolValue = true;   // open facing the player, upright
        itemSo.FindProperty("customStartRotation").vector3Value = Vector3.zero;
        itemSo.ApplyModifiedPropertiesWithoutUndo();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        Debug.Log($"Garage switch box placed at {root.transform.position}. Code {Code}. Save the scene (Ctrl+S).", root);
    }

    // ------------------------------------------------------------------ pieces

    private static InspectPart MakeWheel(Transform parent, int index, Vector3 position, float radius, float width, Mats m)
    {
        GameObject pivot = new GameObject($"Wheel {index + 1}");
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = position;
        BoxCollider col = pivot.AddComponent<BoxCollider>();
        col.size = new Vector3(width, radius * 2f, radius * 2f);

        GameObject drum = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        drum.name = "Drum";
        Object.DestroyImmediate(drum.GetComponent<Collider>());
        drum.transform.SetParent(pivot.transform, false);
        drum.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);           // axis along X
        drum.transform.localScale = new Vector3(radius * 2f, width * 0.5f, radius * 2f);
        drum.GetComponent<MeshRenderer>().sharedMaterial = m.wheel;

        // Digit k sits at -36°·k so that turning the wheel to +36°·k brings it to the front (-Z).
        for (int k = 0; k < 10; k++)
        {
            Quaternion around = Quaternion.Euler(-36f * k, 0f, 0f);
            TextMeshPro digit = Label(pivot.transform, $"Digit {k}", k.ToString(),
                around * new Vector3(0f, 0f, -(radius + 0.0004f)), new Vector2(width * 0.8f, radius * 1.1f), Color.white);
            digit.transform.localRotation = around;
        }

        InspectPart part = pivot.AddComponent<InspectPart>();
        SetBool(part, "singleUse", false);
        return part;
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

    private static void Rod(Transform parent, string name, Vector3 position, float diameter, float length, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = new Vector3(diameter, length * 0.5f, diameter);
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static void Sphere(Transform parent, string name, Vector3 position, float diameter, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = Vector3.one * diameter;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    /// <summary>Flat 3D text that faces -Z (out of the box), auto-sized to fit its rect.</summary>
    private static TextMeshPro Label(Transform parent, string name, string text, Vector3 position, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.rectTransform.sizeDelta = size;
        tmp.text = text;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 0.001f;
        tmp.fontSizeMax = 50f;
        tmp.margin = Vector4.zero;
        return tmp;
    }

    private static void SetBool(Object target, string property, bool value)
    {
        SerializedObject so = new SerializedObject(target);
        so.FindProperty(property).boolValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetString(Object target, string property, string value)
    {
        SerializedObject so = new SerializedObject(target);
        so.FindProperty(property).stringValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ materials

    private static Mats MakeMaterials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials"))
            AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/Materials", "SwitchBox");

        return new Mats
        {
            paint = Lit("Paint", new Color(0.24f, 0.30f, 0.27f), 0.45f, 0.35f),
            interior = Lit("Interior", new Color(0.78f, 0.77f, 0.72f), 0f, 0.2f),
            steel = Lit("Steel", new Color(0.62f, 0.63f, 0.65f), 0.9f, 0.55f),
            brass = Lit("Brass", new Color(0.78f, 0.60f, 0.26f), 0.85f, 0.5f),
            wheel = Lit("Wheel", new Color(0.10f, 0.10f, 0.11f), 0.6f, 0.4f),
            black = Lit("Black", new Color(0.05f, 0.05f, 0.05f), 0f, 0.3f),
            chrome = Lit("Chrome", new Color(0.85f, 0.86f, 0.88f), 1f, 0.75f),
            dotRed = Unlit("Indicator Red", new Color(0.95f, 0.12f, 0.08f)),
            dotGreen = Unlit("Indicator Green", new Color(0.15f, 0.95f, 0.30f)),
        };
    }

    private static Material Lit(string name, Color color, float metallic, float smoothness)
    {
        Material mat = LoadOrCreate(name, "Universal Render Pipeline/Lit", "Standard");
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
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
}
