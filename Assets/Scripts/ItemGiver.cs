using UnityEngine;

public class ItemGiver : MonoBehaviour
{
    [SerializeField] private string itemId = "tire_gauge";
    [SerializeField] private string displayName = "Tire Gauge";

    // Coming back to the room: it was already picked up (and maybe used up since), so don't leave another one here.
    private void Start()
    {
        if (RoomTravel.IsRemembered(RoomTravel.KeyFor(this)) || PlayerInventory.Has(itemId))
            gameObject.SetActive(false);
    }

    public void Give()
    {
        RoomTravel.Remember(RoomTravel.KeyFor(this));
        PlayerInventory.Add(itemId, displayName);
    }
}
