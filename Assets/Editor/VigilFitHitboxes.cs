using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Vigil > Fit Hitboxes To Moved Models.
/// The living room props are built as an empty holder with a box collider, and the model as its child. Clicking a prop
/// in the Scene view selects the model, so moving it leaves the hitbox behind on the holder. This refits each box around
/// its model where the model is now (and to its current size, if it was scaled). Models stay exactly where you put them.
///
/// Runs by itself once after Unity compiles it, on the LivingRoom scene. If LivingRoom is open, the fix is applied there
/// (it can be undone with Ctrl+Z) and you save the scene; if it isn't open, it is opened, fixed and saved for you.
/// The menu item does the same for every open scene. Each fixed object is listed in the Console.
/// </summary>
[InitializeOnLoad]
public static class VigilFitHitboxes
{
    private const string ScenePath = "Assets/Scenes/LivingRoom.unity";
    private const float Tolerance = 0.03f;   // metres; smaller differences are left alone

    static VigilFitHitboxes()
    {
        string flag = "Vigil.FitHitboxes.v2." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !System.IO.File.Exists(ScenePath))
                return;
            EditorPrefs.SetBool(flag, true);

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            if (scene.IsValid() && scene.isLoaded)
            {
                int n = FixScene(scene);
                Debug.Log("Vigil: refitted " + n + " hitbox(es) in LivingRoom. Save the scene (Ctrl+S) to keep them.");
                return;
            }
            Scene previous = SceneManager.GetActiveScene();
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            int count = FixScene(scene);
            if (count > 0)
                EditorSceneManager.SaveScene(scene);
            if (previous.IsValid())
                SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);
            Debug.Log("Vigil: refitted " + count + " hitbox(es) in LivingRoom (saved).");
        };
    }

    [MenuItem("Vigil/Fit Hitboxes To Moved Models")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        int total = 0;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s.isLoaded)
                total += FixScene(s);
        }
        Debug.Log("Vigil: refitted " + total + " hitbox(es) in the open scene(s). Save to keep them.");
    }

    private static int FixScene(Scene scene)
    {
        int fixedCount = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (BoxCollider box in root.GetComponentsInChildren<BoxCollider>(true))
            {
                if (box.isTrigger)
                    continue;
                Transform holder = box.transform;
                if (holder.GetComponent<Renderer>() != null)
                    continue;   // the box and its mesh are the same object, so they already move together

                // Something inside it has its own hitbox (e.g. the key hanging on the lamp). Growing this box around
                // the whole thing would cover that item and stop it being clicked, so leave this one alone.
                bool nested = false;
                foreach (Collider inner in holder.GetComponentsInChildren<Collider>(true))
                    if (inner.transform != holder && !inner.isTrigger)
                        nested = true;
                if (nested)
                    continue;

                List<Renderer> renderers = new List<Renderer>();
                foreach (Renderer r in holder.GetComponentsInChildren<Renderer>(true))
                    if (r.transform != holder && r.enabled && !(r is ParticleSystemRenderer))
                        renderers.Add(r);
                if (renderers.Count == 0)
                    continue;   // invisible blockers etc.

                if (!BoundsIn(holder, renderers, out Bounds b))
                    continue;
                Vector3 hs = holder.lossyScale;
                Vector3 boxSize = Vector3.Scale(box.size, Abs(hs));
                Vector3 meshSize = Vector3.Scale(b.size, Abs(hs));
                Vector3 offset = holder.TransformVector(b.center - box.center);
                if (offset.magnitude < Tolerance && (boxSize - meshSize).magnitude < Tolerance)
                    continue;   // already lined up

                // Refit the box around the model where it is now. The holder itself stays put, so door hinges,
                // scripts and anything else attached to it keep working.
                Undo.RecordObject(box, "Fit hitboxes");
                box.center = b.center;
                box.size = b.size;

                EditorUtility.SetDirty(holder);
                EditorUtility.SetDirty(box);
                fixedCount++;
                Debug.Log("Vigil: hitbox moved to its model: " + Path(holder) + " (moved " +
                          offset.magnitude.ToString("0.00") + " m)", holder);
            }
        }
        if (fixedCount > 0)
            EditorSceneManager.MarkSceneDirty(scene);
        return fixedCount;
    }

    /// <summary>Box around the renderers' meshes in the holder's local space (handles rotated or scaled children).</summary>
    private static bool BoundsIn(Transform holder, List<Renderer> renderers, out Bounds result)
    {
        result = default;
        bool any = false;
        Matrix4x4 toHolder = holder.worldToLocalMatrix;
        foreach (Renderer r in renderers)
        {
            Bounds local;
            if (r is SkinnedMeshRenderer smr)
                local = smr.localBounds;
            else if (r.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                local = mf.sharedMesh.bounds;
            else
                continue;
            Matrix4x4 m = toHolder * r.transform.localToWorldMatrix;
            Vector3 c = local.center, e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any) { result = new Bounds(p, Vector3.zero); any = true; }
                else result.Encapsulate(p);
            }
        }
        return any;
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private static string Path(Transform t)
    {
        string p = t.name;
        while (t.parent != null) { t = t.parent; p = t.name + "/" + p; }
        return p;
    }
}
