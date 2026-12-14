using UnityEngine;

public class RevealOnUse : MonoBehaviour
{
    [SerializeField] private GameObject[] show;
    [SerializeField] private GameObject[] hide;
    [SerializeField] private Light[] lights;

    // Used on an earlier visit to this room: put things back the way they were.
    private void Start()
    {
        if (RoomTravel.IsRemembered(RoomTravel.KeyFor(this)))
            Apply();
    }

    public void Reveal()
    {
        RoomTravel.Remember(RoomTravel.KeyFor(this));
        Apply();
    }

    private void Apply()
    {
        foreach (GameObject target in show)
            ItemInspector.SetActiveMirrored(target.transform, true);
        foreach (GameObject target in hide)
            ItemInspector.SetActiveMirrored(target.transform, false);
        foreach (Light lamp in lights)
            lamp.enabled = true;
    }
}