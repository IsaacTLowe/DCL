using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// An open vent the player can climb back into. Click it with the crosshair and the screen fades out
/// and loads sceneToLoad. Goes on the vent's root, next to a collider covering the opening; only clicks on
/// that collider count (not on loose pieces under the vent, like the grille on the floor).
/// Built by Vigil > Set Up Garage Vent Exit.
/// </summary>
[RequireComponent(typeof(Collider))]
public class VentExit : MonoBehaviour
{
    [Tooltip("Scene to load. Must be in File > Build Profiles.")]
    [SerializeField] private string sceneToLoad = "BoilerRoom";
    [Tooltip("Pass through this scene on the way (the crawl through the vent). Empty = go straight to Scene To Load.")]
    [SerializeField] private string viaScene = "VentScene";
    [Tooltip("The vent is up near the ceiling, so it needs a longer reach than a normal item.")]
    [SerializeField, Min(0.1f)] private float interactionDistance = 4f;
    [SerializeField, Min(0f)] private float fadeDuration = 0.8f;
    [Tooltip("SpawnPoint id in sceneToLoad where the player comes out. Empty = that scene's normal start.")]
    [SerializeField] private string arriveAt = "BoilerRoomVent";

    public UnityEvent onEntered;

    private Collider opening;
    private PlayerController playerController;
    private bool entering;

    private void Awake()
    {
        opening = GetComponent<Collider>();
    }

    private void Update()
    {
        if (entering)
            return;

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
            return;

        // Another UI owns the mouse.
        if (ItemInspector.IsOpen)
            return;
        playerController ??= FindAnyObjectByType<PlayerController>();
        if (playerController != null && !playerController.enabled)
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));   // crosshair
        if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance, ~0, QueryTriggerInteraction.Ignore))
            return;
        if (hit.collider != opening)
            return;

        Enter();
    }

    /// <summary>Fades out and loads sceneToLoad. Also callable from a UnityEvent.</summary>
    public void Enter()
    {
        if (entering)
            return;
        entering = true;
        onEntered?.Invoke();
        RoomTravel.GoVia(viaScene, sceneToLoad, arriveAt, fadeDuration);
    }
}
