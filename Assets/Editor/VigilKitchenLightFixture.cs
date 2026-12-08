using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Add Kitchen Light Fixture.
/// The light over the kitchen sink used to glow out of nowhere. This hangs a pendant ceiling light over the sink with a
/// small glowing bulb inside it, and moves the light so it shines from that bulb.
/// Runs by itself the first time Unity compiles it. Safe to run again (it replaces the fixture it made before).
/// LivingRoom is saved for you. Build Living Room also calls Build() so a rebuilt room keeps the fixture.
/// </summary>
[InitializeOnLoad]
public static class VigilKitchenLightFixture
{
    private const string ScenePath = "Assets/Scenes/LivingRoom.unity";
    private const string ModelPath = "Assets/LivingRoom/Household/Ceiling Light.fbx";
    private const string BulbMaterialPath = "Assets/LivingRoom/Materials/Kitchen Bulb.mat";
    private const string FixtureName = "Kitchen ceiling light";
    private const string LightName = "Light over the sink";

    private const float D = 7f;               // room depth (north wall), matches VigilLivingRoomSetup
    private const float H = 2.6f;             // ceiling height, matches VigilLivingRoomSetup
    private const float PendantHeight = 0.45f;
    private static readonly Color BulbColor = new Color(1f, 0.82f, 0.62f);

    static VigilKitchenLightFixture()
    {
        string flag = "Vigil.KitchenLightFixture.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !System.IO.File.Exists(ScenePath))
                return;
            Scene active = SceneManager.GetActiveScene();
            if (active.path == ScenePath && active.isDirty)
                return;   // don't touch unsaved work; use the menu item instead
            EditorPrefs.SetBool(flag, true);
            Apply();
        };
    }

    [MenuItem("Vigil/Add Kitchen Light Fixture")]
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
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            openedHere = true;
        }

        bool ok = Build(scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        if (openedHere)
        {
            if (previous.IsValid())
                SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
        }
        if (ok)
            Debug.Log("Vigil kitchen light now hangs from a pendant over the sink (LivingRoom saved).");
    }

    /// <summary>Hangs the pendant and moves the sink light into it. Returns false if the sink light isn't in the scene.</summary>
    public static bool Build(Scene scene)
    {
        Light light = null;
        Transform sink = null;
        var old = new System.Collections.Generic.List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == FixtureName)
                    old.Add(t.gameObject);
            }
        }
        foreach (GameObject go in old)
        {
            if (go != null)
                Object.DestroyImmediate(go);   // replace an older one
        }
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (light == null && t.name == LightName)
                    light = t.GetComponent<Light>();
                if (sink == null && t.name == "Sink")
                    sink = t;
            }
        }
        if (light == null)
        {
            Debug.LogWarning("Vigil: couldn't find '" + LightName + "' in LivingRoom; no fixture added.");
            return false;
        }

        float x = sink != null ? sink.position.x : light.transform.position.x;
        float z = D - 0.45f;

        GameObject fixture = new GameObject(FixtureName);
        fixture.transform.SetParent(light.transform.parent, false);

        // The pendant shade, fitted to PendantHeight and hung from the ceiling.
        float shadeBottom = H - PendantHeight;
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (asset != null)
        {
            GameObject shade = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            shade.name = "Pendant shade";
            shade.transform.SetParent(fixture.transform, false);
            Bounds b = WorldBounds(shade);
            float s = PendantHeight / Mathf.Max(1e-4f, b.size.y);
            shade.transform.localScale *= s;
            b = WorldBounds(shade);
            shade.transform.position += new Vector3(x - b.center.x, H - b.max.y, z - b.center.z);
            foreach (Collider c in shade.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);
            foreach (Renderer r in shade.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = ShadowCastingMode.Off;   // so the bulb's light isn't swallowed by its own shade
            shadeBottom = WorldBounds(shade).min.y;
        }
        else
        {
            Debug.LogWarning("Vigil: " + ModelPath + " not found; adding just a cord and bulb.");
            GameObject cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cord.name = "Cord";
            Object.DestroyImmediate(cord.GetComponent<Collider>());
            cord.transform.SetParent(fixture.transform, false);
            cord.transform.position = new Vector3(x, H - PendantHeight * 0.5f, z);
            cord.transform.localScale = new Vector3(0.012f, PendantHeight * 0.5f, 0.012f);
            cord.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        // A small glowing bulb peeking out of the bottom of the shade.
        GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = "Bulb (glowing)";
        Object.DestroyImmediate(bulb.GetComponent<Collider>());
        bulb.transform.SetParent(fixture.transform, false);
        bulb.transform.position = new Vector3(x, shadeBottom + 0.02f, z);
        bulb.transform.localScale = Vector3.one * 0.09f;
        Renderer bulbRenderer = bulb.GetComponent<Renderer>();
        bulbRenderer.sharedMaterial = BulbMaterial();
        bulbRenderer.shadowCastingMode = ShadowCastingMode.Off;

        // The light now shines from just under the bulb.
        light.transform.position = new Vector3(x, shadeBottom - 0.06f, z);
        EditorUtility.SetDirty(light);
        return true;
    }

    private static Material BulbMaterial()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(BulbMaterialPath);
        if (m == null)
        {
            string folder = System.IO.Path.GetDirectoryName(BulbMaterialPath).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/LivingRoom", "Materials");
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, BulbMaterialPath);
        }
        m.SetColor("_BaseColor", BulbColor);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", BulbColor * 2.2f);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0)
            return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++)
            b.Encapsulate(rs[i].bounds);
        return b;
    }
}
