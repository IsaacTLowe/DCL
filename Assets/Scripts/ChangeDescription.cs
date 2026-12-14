using UnityEngine;

public class ChangeDescription : MonoBehaviour
{
    [SerializeField] private InspectableItem item;
    [SerializeField, TextArea(2, 4)] private string newDescription = "";

    // Changed on an earlier visit to this room: keep the new text.
    private void Start()
    {
        if (RoomTravel.IsRemembered(RoomTravel.KeyFor(this)))
            item.SetText(item.DisplayName, newDescription);
    }

    public void Apply()
    {
        RoomTravel.Remember(RoomTravel.KeyFor(this));
        item.SetText(item.DisplayName, newDescription);
    }
}