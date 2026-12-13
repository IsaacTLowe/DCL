using UnityEngine;

public class RevealOnUse : MonoBehaviour
{
    [SerializeField] private GameObject[] show;
    [SerializeField] private Light[] lights;

    public void Reveal()
    {
        foreach (GameObject target in show)
            ItemInspector.SetActiveMirrored(target.transform, true);
        foreach (Light lamp in lights)
            lamp.enabled = true;
    }
}