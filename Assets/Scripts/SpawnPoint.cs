using UnityEngine;

/// <summary>
/// Where the player appears when they come into this scene from another room (see RoomTravel).
/// Place it where the player's root should stand, facing the way they should look.
/// When the scene is started normally (not by travelling here), it does nothing and the Player stays put.
/// </summary>
public class SpawnPoint : MonoBehaviour
{
    [Tooltip("Matches the arrival id the other room's exit sets, e.g. \"GarageVent\".")]
    [SerializeField] private string id = "";

    public string Id => id;

    private void Start()
    {
        if (!RoomTravel.ConsumeArrival(id))
            return;

        PlayerController player = FindAnyObjectByType<PlayerController>();
        if (player == null)
            return;

        // A CharacterController overrides transform moves while it's enabled.
        CharacterController controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (controller != null)
            controller.enabled = false;
        player.transform.SetPositionAndRotation(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        if (controller != null)
            controller.enabled = wasEnabled;
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, 0.3f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.8f);
    }
#endif
}
