using UnityEngine;

public class KeyDoor : MonoBehaviour
{
    [SerializeField] private ExitDoor door;
    [SerializeField] private string keyItemId = "front_door_key";

    public void TryKey()
    {
        if (!PlayerInventory.Has(keyItemId))
            return;
        PlayerInventory.Remove(keyItemId);
        door.Unlock();
        Invoke(nameof(OpenDoor), 0.5f);
    }

    private void OpenDoor()
    {
        door.Open();
    }
}