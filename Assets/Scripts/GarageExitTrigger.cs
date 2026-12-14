using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Ends the level when the player walks out of the garage through the open garage door.
/// Watches a box (this object's position and `size`, axis-aligned) in front of the door; once the
/// GarageDoor is open and the player steps into the box, the screen fades out and sceneToLoad loads.
/// Built by Vigil > Set Up Garage Ending Exit.
/// </summary>
public class GarageExitTrigger : MonoBehaviour
{
    [SerializeField] private string sceneToLoad = "EndingScene1";
    [Tooltip("Leave empty to find the one in the scene.")]
    [SerializeField] private GarageDoor garageDoor;
    [Tooltip("Size of the box (world axes) centered on this object that counts as 'outside'.")]
    [SerializeField] private Vector3 size = new Vector3(22f, 5f, 8f);
    [SerializeField, Min(0f)] private float fadeDuration = 1.5f;

    public UnityEvent onLeft;

    private Transform player;
    private bool leaving;

    private void Start()
    {
        if (garageDoor == null)
            garageDoor = FindAnyObjectByType<GarageDoor>();
        PlayerController controller = FindAnyObjectByType<PlayerController>();
        if (controller != null)
            player = controller.transform;
    }

    private void Update()
    {
        if (leaving || player == null || garageDoor == null || !garageDoor.IsOpen)
            return;
        if (!new Bounds(transform.position, size).Contains(player.position))
            return;

        leaving = true;
        // Stop the room clock so it can't run out during the fade.
        GameController clock = FindAnyObjectByType<GameController>();
        if (clock != null)
            clock.Stop();
        onLeft?.Invoke();
        ScreenFader.FadeAndLoad(SecretEnding.Pick(sceneToLoad), fadeDuration);   // EndingScene3 if the front door is open too
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.6f, 0.6f);
        Gizmos.DrawWireCube(transform.position, size);
    }
#endif
}
