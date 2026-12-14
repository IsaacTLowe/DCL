using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// The stairs between the Boiler Room (basement) and the Living Room. When the player walks into the box
/// (this object's position and `size`, world axes), the screen quickly fades out, sceneToLoad loads, and the player
/// appears at the SpawnPoint whose id is arriveAt (see RoomTravel).
/// If Door is set, the stairs only work once that door is open. Once the player has used the stairs either way,
/// rememberKey is remembered, and coming back to a room with a Door shows that door already standing open
/// (swung away from roomSide).
/// Built by Vigil > Link Basement Stairs (Boiler Room and Living Room).
/// </summary>
public class StairTravel : MonoBehaviour
{
    [SerializeField] private string sceneToLoad = "LivingRoom";
    [SerializeField] private string arriveAt = "LivingRoomBasement";
    [Tooltip("Size of the box (world axes) centered on this object.")]
    [SerializeField] private Vector3 size = new Vector3(1.6f, 3f, 2f);
    [SerializeField, Min(0f)] private float fadeDuration = 0.35f;

    [Header("Door (optional)")]
    [Tooltip("The stairs only work once this door is open. Leave empty for open stairs.")]
    [SerializeField] private ExitDoor door;
    [Tooltip("A point on the room side of the door: when the door shows as already open, it's swung away from here.")]
    [SerializeField] private Vector3 roomSide;
    [SerializeField] private string rememberKey = "BoilerRoom.StairDoorOpen";

    public UnityEvent onUsed;

    private Transform player;
    private bool leaving;

    private void Start()
    {
        PlayerController controller = FindAnyObjectByType<PlayerController>();
        if (controller != null)
            player = controller.transform;

        if (door != null && RoomTravel.IsRemembered(rememberKey))
            door.ShowOpen(roomSide);
    }

    private void Update()
    {
        if (leaving || player == null)
            return;
        if (door != null && !door.IsOpen)
            return;
        if (!new Bounds(transform.position, size).Contains(player.position))
            return;

        leaving = true;
        RoomTravel.Remember(rememberKey);
        onUsed?.Invoke();
        RoomTravel.SetArrival(arriveAt);
        ScreenFader.FadeAndLoad(sceneToLoad, fadeDuration);
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.6f);
        Gizmos.DrawWireCube(transform.position, size);
    }
#endif
}
