using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Sectional garage door that rolls open when the garage switch is thrown (SwitchBox.onSwitchedOn,
/// which only fires once the breaker is on). Goes on the door root.
/// Each row of the door rides the side tracks: straight up the doorway, around a curve at the top,
/// then back along the ceiling, like a real roll-up door. Rows are children named in `rows`, bottom first,
/// each with its pivot at the row's center.
/// Built by Vigil > Set Up Garage Door Opener.
/// </summary>
public class GarageDoor : MonoBehaviour
{
    [Header("Trigger")]
    [Tooltip("Opens when this switch box is switched on. Leave empty to find one in the scene.")]
    [SerializeField] private SwitchBox switchBox;
    [Tooltip("Waits for the inspect view to close first, so the player actually sees the door go up.")]
    [SerializeField] private bool waitForInspectorToClose = true;
    [SerializeField, Min(0f)] private float startDelay = 0.8f;

    [Header("Door")]
    [Tooltip("Door rows, bottom first. Each pivot sits at the row's center.")]
    [SerializeField] private Transform[] rows;
    [SerializeField, Min(0.01f)] private float rowHeight = 0.66f;
    [Tooltip("Hidden when the door starts moving (the one-piece backing that only works while closed).")]
    [SerializeField] private Renderer[] hideWhenOpening;
    [Tooltip("Turned off once the door is fully open, so the player can walk out.")]
    [SerializeField] private Collider[] disableWhenOpen;

    [Header("Track (in the door root's local space)")]
    [Tooltip("Height where the vertical track ends and starts curving back.")]
    [SerializeField] private float trackTop = 2.66f;
    [Tooltip("Radius of the curve at the top of the track.")]
    [SerializeField, Min(0.05f)] private float curveRadius = 0.45f;

    [Header("Motion")]
    [SerializeField, Min(0.1f)] private float openTime = 6f;
    [SerializeField] private AudioClip motorSound;
    [SerializeField, Range(0f, 1f)] private float motorVolume = 0.8f;
    [SerializeField, TextArea(1, 3)] private string openedMessage = "";

    public UnityEvent onOpened;

    public bool IsOpening { get; private set; }
    public bool IsOpen { get; private set; }

    private float[] rowBottoms;   // path distance of each row's bottom edge when closed
    private float trackZ;         // local z of the vertical track (the rows' closed z)

    private void Awake()
    {
        if (rows == null || rows.Length == 0)
            return;

        trackZ = rows[0].localPosition.z;
        rowBottoms = new float[rows.Length];
        for (int i = 0; i < rows.Length; i++)
            rowBottoms[i] = rows[i].localPosition.y - rowHeight * 0.5f;

        if (switchBox == null)
            switchBox = FindAnyObjectByType<SwitchBox>();
        if (switchBox != null)
            switchBox.onSwitchedOn.AddListener(Open);
        else
            Debug.LogWarning("GarageDoor: no SwitchBox in the scene, so nothing will open the door.", this);
    }

    // Opened on an earlier visit: start fully open, without the motor.
    private void Start()
    {
        if (rows == null || rows.Length == 0 || !RoomTravel.IsRemembered(RoomTravel.KeyFor(this)))
            return;
        RoomTravel.Remember(SecretEnding.GarageDoorOpen);
        foreach (Renderer r in hideWhenOpening)
            if (r != null)
                r.enabled = false;
        Pose(OpenTravel);
        foreach (Collider c in disableWhenOpen)
            if (c != null)
                c.enabled = false;
        IsOpen = true;
    }

    // Travel until the bottom edge has come all the way round the curve: then the whole door lies flat.
    private float OpenTravel => trackTop + Mathf.PI * curveRadius * 0.5f - rowBottoms[0];

    /// <summary>Starts opening the door (once). Hooked to the switch box; can also be called directly.</summary>
    public void Open()
    {
        if (IsOpening || IsOpen || rows == null || rows.Length == 0)
            return;
        RoomTravel.Remember(RoomTravel.KeyFor(this));
        RoomTravel.Remember(SecretEnding.GarageDoorOpen);
        StartCoroutine(OpenRoutine());
    }

    private IEnumerator OpenRoutine()
    {
        IsOpening = true;

        if (waitForInspectorToClose)
            while (ItemInspector.IsOpen)
                yield return null;
        if (startDelay > 0f)
            yield return new WaitForSeconds(startDelay);

        foreach (Renderer r in hideWhenOpening)
            if (r != null)
                r.enabled = false;

        AudioSource motor = null;
        if (motorSound != null)
        {
            motor = gameObject.AddComponent<AudioSource>();
            motor.clip = motorSound;
            motor.loop = true;
            motor.volume = motorVolume;
            motor.spatialBlend = 1f;
            motor.minDistance = 2f;
            motor.maxDistance = 25f;
            motor.Play();
        }

        float travel = OpenTravel;
        float t = 0f;
        while (t < openTime)
        {
            t += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / openTime));
            Pose(travel * k);
            if (motor != null)
                motor.volume = motorVolume * Mathf.Clamp01(Mathf.Min(t * 3f, (openTime - t) * 3f + 0.3f));
            yield return null;
        }
        Pose(travel);

        if (motor != null)
            Destroy(motor);
        foreach (Collider c in disableWhenOpen)
            if (c != null)
                c.enabled = false;

        IsOpening = false;
        IsOpen = true;
        if (!string.IsNullOrEmpty(openedMessage))
            ItemInspector.ShowMessage(openedMessage);
        onOpened?.Invoke();
    }

    /// <summary>Places every row for the door having moved `distance` along the track.</summary>
    private void Pose(float distance)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            float bottom = rowBottoms[i] + distance;
            Vector3 a = TrackPoint(bottom);
            Vector3 b = TrackPoint(bottom + rowHeight);
            Vector3 up = (b - a).normalized;
            Transform row = rows[i];
            Vector3 p = (a + b) * 0.5f;
            row.localPosition = new Vector3(row.localPosition.x, p.y, p.z);
            row.localRotation = Quaternion.FromToRotation(Vector3.up, up);
        }
    }

    /// <summary>
    /// A point on the track, s meters along it: up the doorway to trackTop, a quarter circle bending
    /// back into the garage (-Z), then flat along the ceiling. Only y and z are used.
    /// </summary>
    private Vector3 TrackPoint(float s)
    {
        if (s <= trackTop)
            return new Vector3(0f, s, trackZ);

        float arc = Mathf.PI * curveRadius * 0.5f;
        float along = s - trackTop;
        if (along <= arc)
        {
            float angle = along / curveRadius;   // 0..90 degrees
            return new Vector3(0f,
                trackTop + curveRadius * Mathf.Sin(angle),
                trackZ - curveRadius + curveRadius * Mathf.Cos(angle));
        }
        return new Vector3(0f, trackTop + curveRadius, trackZ - curveRadius - (along - arc));
    }

#if UNITY_EDITOR
    // Select the door to see its track in the Scene view.
    private void OnDrawGizmosSelected()
    {
        if (rows == null || rows.Length == 0 || rows[0] == null)
            return;
        if (!Application.isPlaying)
            trackZ = rows[0].localPosition.z;
        Gizmos.color = new Color(1f, 0.7f, 0.2f, 0.9f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Vector3 previous = TrackPoint(0f);
        for (float s = 0.1f; s < trackTop + curveRadius * 2f + rows.Length * rowHeight; s += 0.1f)
        {
            Vector3 next = TrackPoint(s);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
        Gizmos.matrix = Matrix4x4.identity;
    }
#endif
}
