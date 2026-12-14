using UnityEngine;

public class ChangeDescription : MonoBehaviour
{
    [SerializeField] private InspectableItem item;
    [SerializeField, TextArea(2, 4)] private string newDescription = "";

    public void Apply()
    {
        item.SetText(item.DisplayName, newDescription);
    }
}