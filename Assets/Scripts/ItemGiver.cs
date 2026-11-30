using UnityEngine;

public class ItemGiver : MonoBehaviour
{
    [SerializeField] private string itemId = "tire_gauge";
    [SerializeField] private string displayName = "Tire Gauge";

    public void Give()
    {
        PlayerInventory.Add(itemId, displayName);
    }
}