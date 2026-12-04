using UnityEngine;

/// <summary>
/// Makes a light (and optionally its glowing lamp mesh) flicker like a failing tube or bulb:
/// mostly on, with random stutters and short dropouts.
/// </summary>
public class LightFlicker : MonoBehaviour
{
    [SerializeField] private Light target;
    [Tooltip("Optional: the glowing part of the lamp, switched with the light.")]
    [SerializeField] private Renderer glow;
    [Tooltip("Chance per second that a stutter starts.")]
    [SerializeField, Min(0f)] private float stutterChance = 0.35f;
    [SerializeField, Min(0.05f)] private float stutterLength = 0.6f;

    private float baseIntensity;
    private float stutterTimer;
    private float nextToggle;
    private bool on = true;
    private MaterialPropertyBlock block;

    private void Awake()
    {
        if (target == null)
            target = GetComponentInChildren<Light>();
        if (target != null)
            baseIntensity = target.intensity;
        block = new MaterialPropertyBlock();
    }

    private void Update()
    {
        if (target == null)
            return;

        if (stutterTimer <= 0f)
        {
            if (Random.value < stutterChance * Time.deltaTime)
                stutterTimer = stutterLength * Random.Range(0.5f, 1.5f);
            Set(true, 1f);
            return;
        }

        stutterTimer -= Time.deltaTime;
        if (Time.time >= nextToggle)
        {
            on = !on || Random.value < 0.3f;
            nextToggle = Time.time + Random.Range(0.02f, 0.12f);
        }
        Set(on, Random.Range(0.6f, 1f));
    }

    private void Set(bool lit, float amount)
    {
        target.intensity = lit ? baseIntensity * amount : 0f;
        if (glow != null)
        {
            glow.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", lit ? Color.white * (2.5f * amount) * new Color(0.85f, 1f, 0.9f) : Color.black);
            glow.SetPropertyBlock(block);
        }
    }
}
