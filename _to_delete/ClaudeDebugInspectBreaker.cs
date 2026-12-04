using System.Reflection;
using UnityEditor;
using UnityEngine;

// Temporary debug helper (Claude). Safe to delete.
public static class ClaudeDebugInspectBreaker
{
    [MenuItem("Vigil/Debug/Inspect Breaker Panel")]
    private static void Run()
    {
        if (!EditorApplication.isPlaying) { Debug.Log("Enter Play mode first."); return; }
        var panel = Object.FindAnyObjectByType<BreakerPanel>(FindObjectsInactive.Include);
        var item = panel.GetComponent<InspectableItem>();
        var f = BindingFlags.NonPublic | BindingFlags.Instance;
        typeof(InspectableItem).GetField("useCustomStartRotation", f).SetValue(item, true);
        typeof(InspectableItem).GetField("customStartRotation", f).SetValue(item, Vector3.zero);
        item.Inspect();
    }
}
