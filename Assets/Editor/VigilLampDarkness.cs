using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time setup: Vigil > Darken Lamp Shade (Living Room).
/// The front door key hides inside the shade of the floor lamp with no bulb. Until the lamp is fixed (the new bulb
/// goes in and RevealOnUse fires), the inside of the shade is pitch black and the key can't be seen or clicked:
///  - Two black unlit discs close off the shade's bottom and top openings ("Shade darkness"), so looking into the
///    shade from any angle shows only black. RevealOnUse hides them when the lamp comes on.
///  - The key starts hidden (it was already in RevealOnUse's Show list, so it appears when the lamp comes on).
///  - A warm point light inside the shade ("Lamp glow") switches on with the lamp, so the key is lit when it appears.
/// The shade is measured from the Lamp A mesh, so this follows the lamp if it's moved or rescaled. Safe to run again.
/// Runs by itself once after Unity compiles it. If the Living Room is open, the change goes into the open scene
/// (save it with Ctrl+S); otherwise the scene is opened, changed and saved.
/// </summary>
[InitializeOnLoad]
public static class VigilLampDarkness
{
    private const string ScenePath = "Assets/Scenes/LivingRoom.unity";
    private const string LampName = "Floor lamp Without Bulb";
    private const string KeyName = "FrontDoorKey";
    private const string DarkName = "Shade darkness";
    private const string GlowName = "Lamp glow";
    private const string MaterialPath = "Assets/Materials/LivingRoom/Lamp shade darkness.mat";

    static VigilLampDarkness()
    {
        string flag = "Vigil.LampDarkness.v1." + Application.dataPath.GetHashCode();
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

    [MenuItem("Vigil/Darken Lamp Shade (Living Room)")]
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

        bool ok = Darken(scene, out string report);
        if (ok)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasOpen)
                EditorSceneManager.SaveScene(scene);
        }
        if (!wasOpen)
            EditorSceneManager.CloseScene(scene, true);
        Debug.Log("Vigil lamp: " + report + (ok && wasOpen ? " Save the Living Room (Ctrl+S) to keep it." : ""));
    }

    private static bool Darken(Scene scene, out string report)
    {
        Transform lamp = FindDeep(scene, LampName);
        if (lamp == null)
        {
            report = $"no \"{LampName}\" in the Living Room.";
            return false;
        }
        RevealOnUse reveal = lamp.GetComponent<RevealOnUse>();
        Transform key = FindDeepUnder(lamp, KeyName);

        // Rebuild cleanly.
        foreach (Transform t in lamp.Cast<Transform>().Where(c => c.name == DarkName || c.name == GlowName).ToList())
            Object.DestroyImmediate(t.gameObject);

        // Measure the shade from the lamp model's own meshes (not the key, socket or bulb), in the lamp's space.
        var verts = new List<Vector3>();
        foreach (MeshFilter mf in lamp.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<Renderer>() == null)
                continue;
            if (key != null && mf.transform.IsChildOf(key))
                continue;
            if (mf.transform.parent != lamp && !mf.transform.IsChildOf(lamp.Cast<Transform>().FirstOrDefault(c => c.name.StartsWith("Lamp")) ?? lamp))
                continue;
            Matrix4x4 m = lamp.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            foreach (Vector3 v in mf.sharedMesh.vertices)
                verts.Add(m.MultiplyPoint3x4(v));
        }
        if (verts.Count == 0)
        {
            report = "couldn't find the lamp's mesh.";
            return false;
        }

        float top = verts.Max(v => v.y);
        float poleR = 0.12f;
        // Axis: middle of everything in the top half (the shade is round about the pole).
        var upper = verts.Where(v => v.y > top * 0.5f).ToList();
        Vector2 axis = new Vector2((upper.Min(v => v.x) + upper.Max(v => v.x)) * 0.5f, (upper.Min(v => v.z) + upper.Max(v => v.z)) * 0.5f);
        float R(Vector3 v) => new Vector2(v.x - axis.x, v.z - axis.y).magnitude;
        var shade = verts.Where(v => v.y > top - 0.8f && R(v) > poleR).ToList();
        if (shade.Count == 0)
        {
            report = "couldn't make out the lamp's shade.";
            return false;
        }
        float shadeBottom = shade.Min(v => v.y);
        float shadeTop = shade.Max(v => v.y);
        float bottomR = shade.Where(v => v.y < shadeBottom + 0.03f).Max(v => R(v));
        float topR = shade.Where(v => v.y > shadeTop - 0.03f).Max(v => R(v));

        Material black = BlackMaterial();
        var darkParts = new List<GameObject>();
        darkParts.Add(Disc(lamp, "bottom", new Vector3(axis.x, shadeBottom + 0.006f, axis.y), bottomR * 0.96f, black));
        if (topR > 0.05f)
            darkParts.Add(Disc(lamp, "top", new Vector3(axis.x, shadeTop - 0.006f, axis.y), topR * 0.96f, black));

        // The light that comes on with the lamp.
        GameObject glow = new GameObject(GlowName);
        glow.transform.SetParent(lamp, false);
        glow.transform.localPosition = new Vector3(axis.x, (shadeBottom + shadeTop) * 0.5f, axis.y);
        Light light = glow.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.82f, 0.6f);
        light.intensity = 1.5f;
        light.range = 3f;
        light.shadows = LightShadows.None;
        light.enabled = false;

        // The key waits in the dark; RevealOnUse already shows it when the lamp comes on.
        if (key != null)
            key.gameObject.SetActive(false);

        if (reveal != null)
        {
            var so = new SerializedObject(reveal);
            AddRefs(so.FindProperty("hide"), darkParts.Cast<Object>());
            AddRefs(so.FindProperty("lights"), new Object[] { light });
            if (key != null)
                AddRefs(so.FindProperty("show"), new Object[] { key.gameObject });
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        string where = key != null
            ? (lamp.InverseTransformPoint(key.position).y >= shadeBottom && lamp.InverseTransformPoint(key.position).y <= shadeTop
                ? "the key sits inside it" : $"note: the key (at height {lamp.InverseTransformPoint(key.position).y:0.00} m) is outside the shade")
            : "no key found under the lamp";
        report = $"shade {shadeBottom:0.00}-{shadeTop:0.00} m, openings {bottomR * 2f:0.00}/{topR * 2f:0.00} m wide, blacked out until the lamp is on; {where}." +
                 (reveal == null ? " (No RevealOnUse on the lamp, so nothing will clear the darkness.)" : "");
        return true;
    }

    private static GameObject Disc(Transform lamp, string which, Vector3 localCenter, float radius, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = DarkName;
        Object.DestroyImmediate(go.GetComponent<Collider>());   // it mustn't catch clicks meant for the lamp
        go.transform.SetParent(lamp, false);
        go.transform.localPosition = localCenter;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = new Vector3(radius * 2f, 0.004f, radius * 2f);   // cylinder is 2 units tall
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    private static void AddRefs(SerializedProperty array, IEnumerable<Object> items)
    {
        if (array == null || !array.isArray)
            return;
        // Drop empty slots left by objects this script destroyed on an earlier run.
        for (int i = array.arraySize - 1; i >= 0; i--)
            if (array.GetArrayElementAtIndex(i).objectReferenceValue == null)
                array.DeleteArrayElementAtIndex(i);
        foreach (Object item in items)
        {
            bool has = false;
            for (int i = 0; i < array.arraySize; i++)
                if (array.GetArrayElementAtIndex(i).objectReferenceValue == item)
                    has = true;
            if (has)
                continue;
            array.arraySize++;
            array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = item;
        }
    }

    private static Material BlackMaterial()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (m != null)
            return m;
        string folder = System.IO.Path.GetDirectoryName(MaterialPath).Replace('\\', '/');
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Materials", "LivingRoom");
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        m = new Material(unlit);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.black);
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.black);
        AssetDatabase.CreateAsset(m, MaterialPath);
        return m;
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
}
