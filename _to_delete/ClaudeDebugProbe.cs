using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

// Temporary debug helper (Claude). Safe to delete.
public static class ClaudeDebugProbe
{
    static double due;
    const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;

    [MenuItem("Vigil/Debug/Face Front _F8")]
    private static void Front()
    {
        var insp = ItemInspector.Instance;
        var cam = (Camera)typeof(ItemInspector).GetField("inspectCamera", F).GetValue(insp);
        var pivot = (Transform)typeof(ItemInspector).GetField("pivot", F).GetValue(insp);
        typeof(ItemInspector).GetField("spinVelocity", F).SetValue(insp, Vector2.zero);
        typeof(ItemInspector).GetField("dragging", F).SetValue(insp, false);
        pivot.rotation = Quaternion.LookRotation(cam.transform.forward, cam.transform.up);
        Debug.Log("faced front");
    }

    [MenuItem("Vigil/Debug/Probe In 3s _F9")]
    private static void Probe()
    {
        due = EditorApplication.timeSinceStartup + 3.0;
        EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < due) return;
        EditorApplication.update -= Tick;
        var insp = ItemInspector.Instance;
        var cam = (Camera)typeof(ItemInspector).GetField("inspectCamera", F).GetValue(insp);
        var map = (Dictionary<Collider, InspectPart>)typeof(ItemInspector).GetField("copyPartColliders", F).GetValue(insp);
        var pum = typeof(ItemInspector).GetMethod("PartUnderMouse", F);
        Vector2 mouse = Mouse.current.position.ReadValue();
        var sb = new StringBuilder();
        var p = (InspectPart)pum.Invoke(insp, new object[] { mouse });
        sb.AppendLine($"PROBE Screen {Screen.width}x{Screen.height} mouse {mouse} legacyMouse n/a -> part {(p ? p.name : "NONE")}");
        foreach (var kv in map)
        {
            if (!kv.Key.enabled) continue;
            var r = kv.Key.GetComponentInChildren<Renderer>();
            Bounds b = r.bounds;
            Vector3 c = cam.WorldToScreenPoint(b.center);
            float top = float.MinValue, bot = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                float y = cam.WorldToScreenPoint(corner).y; top = Mathf.Max(top, y); bot = Mathf.Min(bot, y);
            }
            string scan = "";
            for (int dy = -30; dy <= 30; dy += 5)
            {
                var q = (InspectPart)pum.Invoke(insp, new object[] { new Vector2(c.x, c.y + dy) });
                scan += $" {dy}:{(q ? q.name : "-")}";
            }
            if (kv.Value.name == "Switch2") foreach (int dy in new[]{0,-15}) { string hs=""; var ray = cam.ScreenPointToRay(new Vector3(c.x, c.y + dy, 0)); foreach (var h in Physics.RaycastAll(ray, 100f, ~0, QueryTriggerInteraction.Collide)) hs += $" [{h.collider.name} d={h.distance:F4} p={h.point.ToString("F4")}]"; sb.AppendLine($"  Switch2 dy={dy} ray o={ray.origin.ToString("F4")} dir={ray.direction.ToString("F4")} hits:{hs}"); }
            if (kv.Value.name == "Switch2") sb.AppendLine($"  cam pos={cam.transform.position.ToString("F4")} rot={cam.transform.eulerAngles} colBounds={kv.Key.bounds.center.ToString("F4")} size={kv.Key.bounds.size.ToString("F4")} rendBounds={b.center.ToString("F4")} size={b.size.ToString("F4")} physicsRB={kv.Key.attachedRigidbody}");
            sb.AppendLine($"{kv.Value.name} visCenter=({c.x:F0},{c.y:F0}) visY[{bot:F0}..{top:F0}] scan{scan}");
        }
        Debug.Log(sb.ToString());
    }
}
