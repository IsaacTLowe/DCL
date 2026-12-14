using UnityEngine;

// Put this on the root of the copied room in the main menu.
// It strips the gameplay scripts (inspectables, doors, keypad...) so clicking the menu
// can't trigger them, but keeps lights, flicker, text and Unity's own components.
[DefaultExecutionOrder(-10000)]
public class MenuBackdrop : MonoBehaviour
{
    private void Awake()
    {
        foreach (MonoBehaviour script in GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (script == this || script is LightFlicker)
                continue;
            if (script.GetType().Namespace != null)
                continue;   // Unity / URP / TextMeshPro components
            DestroyImmediate(script);
        }
    }
}