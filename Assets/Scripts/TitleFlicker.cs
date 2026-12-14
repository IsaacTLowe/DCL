using System.Collections;
using TMPro;
using UnityEngine;

// Stutters the title on like a failing bulb (same steps as the Boiler Room intro),
// then every few seconds it dips briefly. Never more than ~3 flashes a second.
public class TitleFlicker : MonoBehaviour
{
    [SerializeField] private float minWait = 3f;
    [SerializeField] private float maxWait = 7f;

    private TMP_Text title;

    private void Awake()
    {
        title = GetComponent<TMP_Text>();
        title.alpha = 0f;
    }

    private void Start()
    {
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(0.5f);
        foreach (float alpha in new[] { 0.4f, 0.05f, 0.7f, 0.15f, 1f })
        {
            title.alpha = alpha;
            yield return new WaitForSecondsRealtime(0.35f);
        }

        while (true)
        {
            yield return new WaitForSecondsRealtime(Random.Range(minWait, maxWait));
            title.alpha = 0.25f;
            yield return new WaitForSecondsRealtime(0.35f);
            title.alpha = 1f;
        }
    }
}