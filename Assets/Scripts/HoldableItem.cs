using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// An item the player carries in hand (UV flashlight, screwdriver). Clicking it, or a script calling Hold(),
/// adds it to PlayerInventory and selects it; from then on it follows the camera across scene loads,
/// shown only while it's the selected inventory item. It's dropped for good when the inventory is cleared (new run).
/// </summary>
public class HoldableItem : MonoBehaviour
{
    [SerializeField] private string itemId = "uv_lamp";
    [SerializeField] private string displayName = "UV Flashlight";
    [SerializeField] private float interactionDistance = 3f;
    [SerializeField] private Vector3 holdPosition = new Vector3(0.25f, -0.22f, 0.45f);
    [Tooltip("Rotation in hand, relative to the camera (degrees).")]
    [SerializeField] private Vector3 holdRotation = Vector3.zero;

    public bool IsHeld { get; private set; }
    public bool IsShown => IsHeld && !hidden;

    private PlayerController playerController;
    private Renderer[] renderers;
    private Vector3 heldScale;
    private bool hidden;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
    }

    // Start, not Awake, so Hold() on a just-added component gets to set itemId first.
    private void Start()
    {
        // Already carried in from an earlier visit to this scene: the carried one is the real one.
        if (!IsHeld && PlayerInventory.Has(itemId))
            Destroy(gameObject);
    }

    /// <summary>Puts this in the player's hand as a new inventory item, e.g. a tool taken out of a box.</summary>
    public void Hold(string id, string name, Vector3 position, Vector3 rotation)
    {
        itemId = id;
        displayName = name;
        holdPosition = position;
        holdRotation = rotation;
        PickUp();
    }

    private void Update()
    {
        if (IsHeld || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;
        if (ItemInspector.IsOpen || LetterPuzzle.IsFocused)
            return;

        if (playerController == null)
            playerController = FindAnyObjectByType<PlayerController>();
        if (playerController != null && !playerController.enabled)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance, ~0, QueryTriggerInteraction.Ignore)
            && hit.collider.transform.IsChildOf(transform))
            PickUp();
    }

    private void PickUp()
    {
        IsHeld = true;

        foreach (Collider col in GetComponentsInChildren<Collider>(true))
            col.enabled = false;

        heldScale = transform.lossyScale;
        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);
        PlayerInventory.Add(itemId, displayName);
        PlayerInventory.Select(itemId);
    }

    // Follows the camera instead of being parented to it, so it isn't destroyed with the scene's camera.
    private void LateUpdate()
    {
        if (!IsHeld)
            return;

        if (!PlayerInventory.Has(itemId))
        {
            Destroy(gameObject);
            return;
        }

        if (playerController == null)
            playerController = FindAnyObjectByType<PlayerController>();
        Camera cam = Camera.main;

        SetHidden(cam == null || playerController == null
            || PlayerInventory.SelectedId != itemId
            || LetterPuzzle.IsFocused || ItemInspector.IsOpen || LockboxKeypadController.Active != null);
        if (cam == null)
            return;

        Transform view = cam.transform;
        transform.SetPositionAndRotation(view.TransformPoint(holdPosition), view.rotation * Quaternion.Euler(holdRotation));
        transform.localScale = Vector3.Scale(view.lossyScale, heldScale);
    }

    private void SetHidden(bool hide)
    {
        if (hidden == hide)
            return;
        hidden = hide;
        foreach (Renderer r in renderers)
            r.enabled = !hide;
    }
}
