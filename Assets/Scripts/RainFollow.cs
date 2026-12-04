using UnityEngine;

/// <summary>
/// Keeps a rain emitter centered over the camera (horizontally), so a modest box of rain
/// covers wherever the player is. The particles simulate in world space, so drops already
/// falling stay put while the emitter moves.
/// </summary>
[DisallowMultipleComponent]
public class RainFollow : MonoBehaviour
{
    [Tooltip("Height of the emitter above the camera.")]
    public float heightAboveCamera = 12f;

    private Transform target;

    private void LateUpdate()
    {
        if (target == null)
        {
            Camera cam = Camera.main;
            if (cam == null)
                cam = FindAnyObjectByType<Camera>();
            if (cam == null)
                return;
            target = cam.transform;
        }
        Vector3 p = target.position;
        transform.position = new Vector3(p.x, p.y + heightAboveCamera, p.z);
    }
}
