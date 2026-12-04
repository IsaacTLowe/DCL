using UnityEngine;

/// <summary>
/// Keeps a rain emitter centered over the camera (horizontally), so a modest box of rain
/// covers wherever the camera is. The particles simulate in world space, so drops already
/// falling stay put while the emitter moves. When the camera cuts somewhere far away,
/// the rain is re-simulated there at once so it doesn't start from nothing.
/// </summary>
[DisallowMultipleComponent]
public class RainFollow : MonoBehaviour
{
    [Tooltip("Keep the emitter at a fixed height above the ground (so drops land on it) instead of a height above the camera.")]
    public bool fixedHeight = true;
    [Tooltip("World height of the emitter when Fixed Height is on. Drops fall about 12 m.")]
    public float worldHeight = 12.3f;
    [Tooltip("Height of the emitter above the camera when Fixed Height is off.")]
    public float heightAboveCamera = 12f;
    [Tooltip("A camera jump longer than this counts as a cut.")]
    public float cutDistance = 15f;

    private Transform target;
    private ParticleSystem ps;

    private void Awake()
    {
        ps = GetComponent<ParticleSystem>();
    }

    private void LateUpdate()
    {
        if (target == null || !target.gameObject.activeInHierarchy)
        {
            Camera cam = Camera.main;
            if (cam == null)
                cam = FindAnyObjectByType<Camera>();
            if (cam == null)
                return;
            target = cam.transform;
        }
        Vector3 p = target.position;
        Vector3 next = new Vector3(p.x, fixedHeight ? worldHeight : p.y + heightAboveCamera, p.z);
        Vector3 flatMove = next - transform.position;
        flatMove.y = 0f;
        transform.position = next;

        if (ps != null && flatMove.magnitude > cutDistance)
        {
            ps.Clear(true);
            ps.Simulate(ps.main.startLifetime.constantMax, true, false, false);
            ps.Play(true);
        }
    }
}
