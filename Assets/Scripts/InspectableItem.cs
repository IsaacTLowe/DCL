using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Put this on any object (it needs a collider) that the player can click to pick up and look at.
/// Aim the crosshair at it and left-click. An inventory can also call Inspect() directly.
/// </summary>
public class InspectableItem : MonoBehaviour
{
    [Header("Shown in the inspect view")]
    [SerializeField] private string displayName = "Item";
    [SerializeField, TextArea(2, 4)] private string description = "";

    [Header("Interaction")]
    [SerializeField, Min(0.1f)] private float interactionDistance = 3f;
    [Tooltip("Extra room around the object that still counts as clicking it (meters), for small things that " +
             "are fiddly to aim at. Only affects clicking it in the world, not the inspect view.")]
    [SerializeField, Min(0f)] private float clickPadding = 0f;
    [Tooltip("Hide the object in the world while it's being inspected (looks like you picked it up).")]
    [SerializeField] private bool hideWhileInspecting = true;
    [Tooltip("Keep the object gone after closing. The player took it.")]
    [SerializeField] private bool collectOnInspect = false;

    [Header("Presentation")]
    [Tooltip("Optional: a different model/prefab to show instead of this object.")]
    [SerializeField] private GameObject inspectModel;
    [Tooltip("Off: starts facing you the way you saw it in the world. On: starts at the rotation below.")]
    [SerializeField] private bool useCustomStartRotation = false;
    [SerializeField] private Vector3 customStartRotation = Vector3.zero;

    [Header("Events")]
    public UnityEvent onInspectOpened;
    public UnityEvent onInspectClosed;

    public string DisplayName => displayName;
    public string Description => description;

    public void SetText(string newName, string newDescription)
    {
        displayName = newName;
        description = newDescription;
    }
    public GameObject InspectModel => inspectModel;
    public bool IsCollected { get; private set; }

    private PlayerController playerController;
    private bool hiddenByInspector;

    // Collected on an earlier visit to this room: stay gone.
    private void Awake()
    {
        if (collectOnInspect && RoomTravel.IsRemembered(RoomTravel.KeyFor(this, "collected")))
        {
            IsCollected = true;
            gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        if (ItemInspector.IsOpen)
            return;

        // If the player controller is off, some other UI (like the keypad) has control.
        playerController ??= FindAnyObjectByType<PlayerController>();
        if (playerController != null && !playerController.enabled)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)); // crosshair
        bool hitSomething = Physics.Raycast(ray, out RaycastHit hit, interactionDistance, ~0, QueryTriggerInteraction.Ignore);
        if (hitSomething)
        {
            Transform hitTransform = hit.collider.transform;
            if (hitTransform == transform || hitTransform.IsChildOf(transform))
            {
                Inspect();
                return;
            }
        }

        // Near miss: count it if the crosshair passes through the padded box around the object
        // and nothing else is in the way first.
        if (clickPadding > 0f && TryGetWorldBounds(out Bounds bounds))
        {
            bounds.Expand(clickPadding * 2f);
            if (bounds.IntersectRay(ray, out float distance) && distance <= interactionDistance &&
                (!hitSomething || distance <= hit.distance + 0.01f))
                Inspect();
        }
    }

    private bool TryGetWorldBounds(out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled)
                continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        return any;
    }

    /// <summary>Opens the inspect view for this item. Works even if the item is hidden/collected.</summary>
    public void Inspect()
    {
        ItemInspector.GetOrCreate().Open(this);
    }

    /// <summary>Rotation the inspected copy starts at (relative to the inspect camera).</summary>
    public Quaternion GetStartRotation(Transform viewer)
    {
        if (useCustomStartRotation)
            return Quaternion.Euler(customStartRotation);

        if (viewer == null)
            return Quaternion.identity;

        // Same orientation relative to the view as it had in the world, so opening feels continuous.
        return Quaternion.Inverse(viewer.rotation) * transform.rotation;
    }

    internal void NotifyOpened()
    {
        if ((hideWhileInspecting || collectOnInspect) && gameObject.activeSelf)
        {
            hiddenByInspector = true;
            gameObject.SetActive(false);
        }
        onInspectOpened?.Invoke();
    }

    internal void NotifyClosed()
    {
        if (collectOnInspect)
        {
            IsCollected = true;
            RoomTravel.Remember(RoomTravel.KeyFor(this, "collected"));
        }
        else if (hiddenByInspector)
            gameObject.SetActive(true);

        hiddenByInspector = false;
        onInspectClosed?.Invoke();
    }
}