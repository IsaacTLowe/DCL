using UnityEngine;

public class RevealOnUse : MonoBehaviour
{
    [SerializeField] private GameObject[] show;
    [SerializeField] private GameObject[] hide;
    [SerializeField] private Light[] lights;

    public void Reveal()
    {
        foreach (GameObject target in show)
            ItemInspector.SetActiveMirrored(target.transform, true);
        foreach (GameObject target in hide)
            ItemInspector.SetActiveMirrored(target.transform, false);
        foreach (Light lamp in lights)
            lamp.enabled = true;
    }
}