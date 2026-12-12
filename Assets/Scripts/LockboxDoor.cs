using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Put this on the lockbox door's HINGE (an empty object placed on the hinge edge, with the
/// door mesh + collider as a child). Unlock() swings it open by itself: hook it to the keypad's On Unlocked.
/// </summary>
public class LockboxDoor : MonoBehaviour
{
    [Header("Hinge")]
    [Tooltip("Local axis the door rotates around. Y = side-hinged door, X = top lid.")]
    [SerializeField] private Vector3 hingeAxis = Vector3.up;
    [Tooltip("How far it opens, in degrees. Flip the sign if it swings into the box.")]
    [SerializeField] private float openAngle = 110f;
    [SerializeField, Min(0.05f)] private float openDuration = 0.9f;

    [Header("Events")]
    public UnityEvent onFullyOpened;

    public bool IsFullyOpen { get; private set; }

    private bool opening;

    // Awake, so it's already open before the keypad's Start calls Unlock() again.
    private void Awake()
    {
        if (!RoomTravel.IsRemembered(RoomTravel.KeyFor(this)))
            return;
        opening = true;
        IsFullyOpen = true;
        transform.localRotation *= Quaternion.AngleAxis(openAngle, hingeAxis.normalized);
    }

    /// <summary>Hook this to LockboxKeypadController's On Unlocked event.</summary>
    public void Unlock()
    {
        if (opening)
            return;
        opening = true;
        RoomTravel.Remember(RoomTravel.KeyFor(this));
        StartCoroutine(Open());
    }

    private IEnumerator Open()
    {
        Quaternion closed = transform.localRotation;
        Vector3 axis = hingeAxis.normalized;
        for (float elapsed = 0f; elapsed < openDuration; elapsed += Time.deltaTime)
        {
            float angle = openAngle * Mathf.SmoothStep(0f, 1f, elapsed / openDuration);
            transform.localRotation = closed * Quaternion.AngleAxis(angle, axis);
            yield return null;
        }

        transform.localRotation = closed * Quaternion.AngleAxis(openAngle, axis);
        IsFullyOpen = true;
        onFullyOpened?.Invoke();
    }
}
