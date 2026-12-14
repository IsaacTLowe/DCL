using System;
using UnityEngine;
using UnityEngine.Events;

public class BreakerPanel : MonoBehaviour
{
    [SerializeField] private InspectPart[] switches;
    [SerializeField] private bool[] correctOn;
    [SerializeField] private InspectPart mainSwitch;
    [SerializeField] private float onAngle = 25f;
    [SerializeField] private float offAngle = -25f;
    [SerializeField] private float flipTime = 0.15f;
    [SerializeField] private AudioClip clickSound;

    [Header("Click areas")]
    [Tooltip("Each switch gets one box collider on its pivot that wraps the whole handle plus this much " +
             "extra on each side (meters): X = sideways, Y = up/down, Z = toward the player and back to the panel. " +
             "It turns with the handle, so it always sits on the switch. Keep Y under ~0.02 or neighbours overlap.")]
    [SerializeField] private Vector3 hitboxPadding = new Vector3(0.012f, 0.015f, 0.008f);

    public UnityEvent onPowered;

    private bool[] isOn;
    private bool powered;
    private bool busy;

    private void Awake()
    {
        // Runs before anything is inspected, so the inspect view's copy picks these colliders up too.
        foreach (InspectPart part in switches)
            FitHitbox(part, hitboxPadding);
        FitHitbox(mainSwitch, hitboxPadding);

        isOn = new bool[switches.Length];
        for (int i = 0; i < switches.Length; i++)
        {
            int index = i;
            SetAngle(switches[i].transform, offAngle);
            switches[i].onUsed.AddListener(() => Flip(index));
        }
        SetAngle(mainSwitch.transform, offAngle);
        mainSwitch.onUsed.AddListener(FlipMain);
    }

    // Back in this room: switches sit as they were left. If it was powered, show the right pattern and main on, and tell listeners.
    private void Start()
    {
        bool wasPowered = RoomTravel.IsRemembered(RoomTravel.KeyFor(this));
        for (int i = 0; i < switches.Length; i++)
        {
            isOn[i] = wasPowered ? correctOn[i] : RoomTravel.RecallNumber(SwitchKey(i)) == 1;
            SetAngle(switches[i].transform, isOn[i] ? onAngle : offAngle);
        }
        if (!wasPowered)
            return;
        SetAngle(mainSwitch.transform, onAngle);
        powered = true;
        onPowered?.Invoke();
    }

    private void Flip(int index)
    {
        if (busy || powered)
            return;
        isOn[index] = !isOn[index];
        RoomTravel.RememberNumber(SwitchKey(index), isOn[index] ? 1 : 0);
        float from = isOn[index] ? offAngle : onAngle;
        float to = isOn[index] ? onAngle : offAngle;
        Turn(switches[index].transform, from, to, null);
    }

    private void FlipMain()
    {
        if (busy || powered)
            return;
        Turn(mainSwitch.transform, offAngle, onAngle, () =>
        {
            if (PatternCorrect())
            {
                powered = true;
                RoomTravel.Remember(RoomTravel.KeyFor(this));
                ItemInspector.ShowMessage("The lights hum on. Power is back.");
                onPowered?.Invoke();
            }
            else
            {
                ItemInspector.ShowMessage("CLUNK. The main trips back off.");
                Turn(mainSwitch.transform, onAngle, offAngle, null);
            }
        });
    }

    private string SwitchKey(int index) => RoomTravel.KeyFor(switches[index], "on");

    private bool PatternCorrect()
    {
        for (int i = 0; i < switches.Length; i++)
            if (isOn[i] != correctOn[i])
                return false;
        return true;
    }

    private void Turn(Transform part, float from, float to, Action done)
    {
        busy = true;
        ItemInspector.PlaySound(clickSound, 1f);
        ItemInspector.AnimateMirrored(part, flipTime,
            (t, k) => SetAngle(t, Mathf.Lerp(from, to, k)),
            () =>
            {
                busy = false;
                done?.Invoke();
            });
    }

    private static void SetAngle(Transform part, float angle)
    {
        part.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }

    // ------------------------------------------------------------------ click areas

    /// <summary>
    /// Replaces the thin collider on a switch's handle with one roomier box on the switch's pivot
    /// (the InspectPart), sized to the handle's mesh plus padding. The box lives in the pivot's
    /// frame, so it tilts with the handle and stays centred on it in both the on and off positions.
    /// </summary>
    private static void FitHitbox(InspectPart part, Vector3 padding)
    {
        if (part == null || !TryGetLocalMeshBounds(part.transform, out Bounds bounds))
            return;

        foreach (Collider old in part.GetComponentsInChildren<Collider>(true))
            if (old.gameObject != part.gameObject)
                old.enabled = false;

        BoxCollider box = part.GetComponent<BoxCollider>();
        if (box == null)
            box = part.gameObject.AddComponent<BoxCollider>();
        box.center = bounds.center;
        box.size = bounds.size + padding * 2f;
    }

    /// <summary>Bounds of every mesh under root, in root's local space.</summary>
    private static bool TryGetLocalMeshBounds(Transform root, out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        Matrix4x4 toRoot = root.worldToLocalMatrix;
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null)
                continue;
            Matrix4x4 m = toRoot * filter.transform.localToWorldMatrix;
            Bounds mb = filter.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents,
                    new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!any)
                {
                    bounds = new Bounds(p, Vector3.zero);
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(p);
                }
            }
        }
        return any;
    }

#if UNITY_EDITOR
    // Select the BreakerPanel to see the click areas in the Scene view.
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.8f);
        DrawHitboxGizmo(mainSwitch);
        if (switches != null)
            foreach (InspectPart part in switches)
                DrawHitboxGizmo(part);
    }

    private void DrawHitboxGizmo(InspectPart part)
    {
        if (part == null || !TryGetLocalMeshBounds(part.transform, out Bounds bounds))
            return;
        Gizmos.matrix = part.transform.localToWorldMatrix;
        Gizmos.DrawWireCube(bounds.center, bounds.size + hitboxPadding * 2f);
        Gizmos.matrix = Matrix4x4.identity;
    }
#endif
}
