using UnityEngine;

/// <summary>
/// Takes the player to another room (see RoomTravel / SpawnPoint).
/// Either walk into the box around this object (Use Trigger Box on),
/// or call Go() from an event, e.g. a door's On Opened.
/// </summary>
public class RoomExit : MonoBehaviour
{
    [SerializeField] private string sceneToLoad = "BoilerRoom";
    [Tooltip("Id of the SpawnPoint to arrive at in that scene.")]
    [SerializeField] private string arriveAt = "BoilerRoomStairs";
    [SerializeField] private bool useTriggerBox = true;
    [Tooltip("Size of the box (world axes) centered on this object.")]
    [SerializeField] private Vector3 size = new Vector3(0.9f, 3f, 1.2f);
    [SerializeField, Min(0f)] private float fadeDuration = 1f;

    private Transform player;
    private bool leaving;

    private void Start()
    {
        PlayerController controller = FindAnyObjectByType<PlayerController>();
        if (controller != null)
            player = controller.transform;
    }

    private void Update()
    {
        if (!useTriggerBox || leaving || player == null)
            return;
        if (new Bounds(transform.position, size).Contains(player.position))
            Go();
    }

    public void Go()
    {
        if (leaving)
            return;
        leaving = true;
        RoomTravel.GoVia("", sceneToLoad, arriveAt, fadeDuration);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!useTriggerBox)
            return;
        Gizmos.color = new Color(0.3f, 1f, 0.5f, 0.6f);
        Gizmos.DrawWireCube(transform.position, size);
    }
#endif
}