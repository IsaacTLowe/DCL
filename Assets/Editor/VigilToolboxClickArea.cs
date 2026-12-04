using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-time tweak for the Boiler Room: Vigil > Enlarge Toolbox Click Area (Boiler Room).
/// Gives the toolbox's InspectableItem some click padding, so clicking near it counts, not just on its thin walls.
/// If the Boiler Room isn't open, it's opened in the background, changed and saved.
/// The first time Unity compiles this, it runs by itself. Safe to run again.
/// </summary>
[InitializeOnLoad]
public static class VigilToolboxClickArea
{
    private const string BoilerPath = "Assets/Scenes/BoilerRoom.unity";
    private const string ToolboxName = "Toolbox";
    private const float Padding = 0.15f;

    static VigilToolboxClickArea()
    {
        string flag = "Vigil.ToolboxClickArea.v1." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            EditorPrefs.SetBool(flag, true);
            Apply();
        };
    }

    [MenuItem("Vigil/Enlarge Toolbox Click Area (Boiler Room)")]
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
        Scene boiler = SceneManager.GetSceneByPath(BoilerPath);
        bool openedHere = !boiler.isLoaded;
        if (openedHere)
            boiler = EditorSceneManager.OpenScene(BoilerPath, OpenSceneMode.Additive);

        InspectableItem item = null;
        foreach (GameObject root in boiler.GetRootGameObjects())
        {
            Transform t = root.name == ToolboxName ? root.transform : FindDeep(root.transform, ToolboxName);
            if (t != null && t.TryGetComponent(out item))
                break;
        }

        if (item == null)
        {
            Debug.LogWarning("Toolbox click area: no Toolbox with an InspectableItem in the Boiler Room.");
        }
        else
        {
            SerializedObject so = new SerializedObject(item);
            so.FindProperty("clickPadding").floatValue = Padding;
            so.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(boiler);
            if (openedHere)
                EditorSceneManager.SaveScene(boiler);
            Debug.Log($"Toolbox click area padded by {Padding} m in the Boiler Room." + (openedHere ? " (Saved.)" : " Save the Boiler Room (Ctrl+S)."));
        }

        if (openedHere)
            EditorSceneManager.CloseScene(boiler, true);
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name)
                return child;
            Transform found = FindDeep(child, name);
            if (found != null)
                return found;
        }
        return null;
    }
}
