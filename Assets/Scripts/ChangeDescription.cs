using UnityEngine;

public class ChangeDescription : MonoBehaviour
{
    [SerializeField] private InspectableItem item;
    [SerializeField, TextArea(2, 4)] private string newDescription = "";

    private void Start()
    {
        if (RoomTravel.IsRemembered(RoomTravel.KeyFor(this)))
            Apply();
    }

    public void Apply()
    {
        RoomTravel.Remember(RoomTravel.KeyFor(this));
        item.SetText(item.DisplayName, newDescription);
    }
}
