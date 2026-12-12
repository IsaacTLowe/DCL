using UnityEngine;

public class ItemGiver : MonoBehaviour
{
    [SerializeField] private string itemId = "tire_gauge";
    [SerializeField] private string displayName = "Tire Gauge";

    // Coming back to the room: it's already being carried, so don't leave a second one lying here.
    private void Start()
    {
        if (PlayerInventory.Has(itemId))
            gameObject.SetActive(false);
    }

    public void Give()
    {
        PlayerInventory.Add(itemId, displayName);
    }
}