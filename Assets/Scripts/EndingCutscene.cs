using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The ending cutscene in EndingScene1. Drives the car out of the garage and down the road while the camera cuts between:
///  1. A high shot from above the house as the car pulls out and speeds off.
///  2. A low shot beside the bus stop: the shelter in the foreground, the camera turning to follow the car as it passes.
///  3. Straight down from above the car, following it, centered, fading to black.
/// Then the closing text, and the next scene (FinalScore) loads.
/// </summary>
public class EndingCutscene : MonoBehaviour
{
    [Header("Car")]
    public Transform car;
    public Transform[] wheels;
    public float wheelRadius = 0.34f;
    public AudioSource engine;
    [Tooltip("Where the car drives, on the ground (y = 0). Starts inside the garage.")]
    public Vector3[] path =
    {
        new Vector3(3.75f, 0f, -21.6f),
        new Vector3(3.75f, 0f, -16f),
        new Vector3(3.55f, 0f, -11f),
        new Vector3(2.6f, 0f, -6f),
        new Vector3(1.9f, 0f, -1f),
        new Vector3(1.75f, 0f, 8f),
        new Vector3(1.75f, 0f, 330f),
    };
    public float idleBeforeDriving = 1.5f;
    [Tooltip("The car creeps out of the garage until it reaches this z, then floors it.")]
    public float creepUntilZ = -6f;
    public float creepSpeed = 4f;
    public float creepAcceleration = 1.8f;
    public float topSpeed = 22f;
    public float acceleration = 3f;

    [Header("Shot 1: above the house")]
    public Vector3 shot1Position = new Vector3(-3f, 14f, -24f);
    public float shot1EndsAtCarZ = 8f;

    [Header("Shot 2: beside the bus stop")]
    public Vector3 shot2Position = new Vector3(4.3f, 1.25f, 54f);
    public float shot2EndsAtCarZ = 110f;
    [Tooltip("How quickly the camera turns to keep up with the car (higher = snappier).")]
    public float shot2TurnSpeed = 5f;

    [Header("Shot 3: overhead")]
    public float overheadHeightStart = 13f;
    public float overheadHeightEnd = 22f;
    public float shot3Duration = 6f;
    public float fadeStartsAfter = 2.5f;
    public float fadeDuration = 3f;

    [Header("Closing text")]
    [TextArea(3, 6)]
    public string closingText =
        "You drive off into the rain and never look back.\n\n" +
        "Behind you, the house sinks into the dark, and in time it becomes a story, the kind people will still be telling for years.";
    public float textFadeIn = 1.5f;
    public float textHold = 5.5f;
    public float textFadeOut = 1.5f;
    public string nextScene = "FinalScore";

    private Camera cam;
    private readonly List<Vector3> samples = new List<Vector3>();
    private readonly List<float> distances = new List<float>();
    private float travelled;
    private float speed;
    private bool driving;
    private float wheelAngle;
    private Image black;
    private TMP_Text text;

    private void Awake()
    {
        BuildPath();
        PlaceCar();
    }

    private void Start()
    {
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        BuildUi();
        if (engine != null)
        {
            engine.loop = true;
            engine.pitch = 0.7f;
            if (!engine.isPlaying)
                engine.Play();
        }
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        // ---- Shot 1: high above the house, looking down at the garage as the car pulls out and speeds off.
        cam.transform.position = shot1Position;
        cam.transform.rotation = Quaternion.LookRotation(CarPoint() - shot1Position);
        float t = 0f;
        while (CarZ() < shot1EndsAtCarZ)
        {
            t += Time.deltaTime;
            if (t >= idleBeforeDriving)
                driving = true;
            // Drift slowly forward over the roof while tracking the car.
            cam.transform.position = shot1Position + new Vector3(0.25f, -0.15f, 0.6f) * t;
            Look(CarPoint() + car.forward * 2f, 3f);
            yield return null;
        }
        driving = true;

        // ---- Shot 2: by the bus stop. The car comes up the road, roars past, and the camera turns after it.
        cam.transform.position = shot2Position;
        cam.transform.rotation = Quaternion.LookRotation(CarPoint() - shot2Position);
        while (CarZ() < shot2EndsAtCarZ)
        {
            Look(CarPoint(), shot2TurnSpeed);
            yield return null;
        }

        // ---- Shot 3: straight down from above the car, keeping it centered. Fade to black.
        for (t = 0f; t < shot3Duration; t += Time.deltaTime)
        {
            float k = t / shot3Duration;
            float height = Mathf.Lerp(overheadHeightStart, overheadHeightEnd, k * k * (3f - 2f * k));
            Vector3 c = car.position;
            cam.transform.SetPositionAndRotation(new Vector3(c.x, c.y + height, c.z),
                Quaternion.LookRotation(Vector3.down, car.forward));
            SetBlack(Mathf.Clamp01((t - fadeStartsAfter) / fadeDuration));
            if (engine != null)
                engine.volume = 1f - Mathf.Clamp01((t - fadeStartsAfter) / fadeDuration) * 0.9f;
            yield return null;
        }
        SetBlack(1f);

        // ---- Closing text over black.
        yield return FadeText(0f, 1f, textFadeIn);
        yield return new WaitForSeconds(textHold);
        yield return FadeText(1f, 0f, textFadeOut);
        yield return new WaitForSeconds(0.5f);

        if (Application.CanStreamedLevelBeLoaded(nextScene))
            SceneManager.LoadScene(nextScene);
        else
            Debug.LogError($"EndingCutscene: scene \"{nextScene}\" isn't in the build. Add it in File > Build Profiles.");
    }

    private void Update()
    {
        if (car == null)
            return;
        if (driving)
        {
            bool creeping = CarZ() < creepUntilZ;
            float target = creeping ? creepSpeed : topSpeed;
            float accel = creeping ? creepAcceleration : acceleration;
            speed = Mathf.MoveTowards(speed, target, accel * Time.deltaTime);
            travelled = Mathf.Min(travelled + speed * Time.deltaTime, distances[distances.Count - 1]);
        }
        PlaceCar();

        wheelAngle += speed * Time.deltaTime / wheelRadius * Mathf.Rad2Deg;
        if (wheels != null)
            foreach (Transform w in wheels)
                if (w != null)
                    w.localRotation = Quaternion.Euler(wheelAngle, 0f, 0f);

        if (engine != null)
            engine.pitch = Mathf.Lerp(0.7f, 1.9f, speed / topSpeed);
    }

    // ------------------------------------------------------------------ path

    private void BuildPath()
    {
        // Subdivide long straight runs first so the spline doesn't overshoot, then sample a Catmull-Rom curve.
        var pts = new List<Vector3>();
        for (int i = 0; i < path.Length; i++)
        {
            if (i > 0)
            {
                float len = Vector3.Distance(path[i - 1], path[i]);
                int pieces = Mathf.Max(1, Mathf.CeilToInt(len / 6f));
                for (int p = 1; p < pieces; p++)
                    pts.Add(Vector3.Lerp(path[i - 1], path[i], p / (float)pieces));
            }
            pts.Add(path[i]);
        }

        samples.Clear();
        distances.Clear();
        float total = 0f;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Count - 1)];
            for (int s = 0; s < 12; s++)
            {
                Vector3 q = CatmullRom(p0, p1, p2, p3, s / 12f);
                if (samples.Count > 0)
                    total += Vector3.Distance(samples[samples.Count - 1], q);
                samples.Add(q);
                distances.Add(total);
            }
        }
        Vector3 last = pts[pts.Count - 1];
        total += Vector3.Distance(samples[samples.Count - 1], last);
        samples.Add(last);
        distances.Add(total);
    }

    private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
    }

    private Vector3 PointAt(float d)
    {
        int hi = distances.BinarySearch(d);
        if (hi >= 0)
            return samples[hi];
        hi = ~hi;
        if (hi <= 0)
            return samples[0];
        if (hi >= samples.Count)
            return samples[samples.Count - 1];
        float k = Mathf.InverseLerp(distances[hi - 1], distances[hi], d);
        return Vector3.Lerp(samples[hi - 1], samples[hi], k);
    }

    private void PlaceCar()
    {
        if (car == null || samples.Count < 2)
            return;
        Vector3 here = PointAt(travelled);
        Vector3 ahead = PointAt(travelled + 1.2f);
        Vector3 behind = PointAt(travelled - 1.2f);
        Vector3 dir = ahead - behind;
        dir.y = 0f;
        car.position = here;
        if (dir.sqrMagnitude > 1e-6f)
            car.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    private float CarZ() => car != null ? car.position.z : 0f;

    private Vector3 CarPoint() => car.position + Vector3.up * 0.7f;

    private void Look(Vector3 target, float sharpness)
    {
        Vector3 d = target - cam.transform.position;
        if (d.sqrMagnitude < 1e-4f)
            return;
        Quaternion want = Quaternion.LookRotation(d);
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, want, 1f - Mathf.Exp(-sharpness * Time.deltaTime));
    }

    // ------------------------------------------------------------------ UI

    private void BuildUi()
    {
        GameObject root = new GameObject("Ending overlay");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject b = new GameObject("Black", typeof(RectTransform), typeof(Image));
        b.transform.SetParent(root.transform, false);
        Stretch((RectTransform)b.transform, 0f);
        black = b.GetComponent<Image>();
        black.raycastTarget = false;
        SetBlack(0f);

        GameObject tx = new GameObject("Closing text", typeof(RectTransform), typeof(TextMeshProUGUI));
        tx.transform.SetParent(root.transform, false);
        Stretch((RectTransform)tx.transform, 320f);
        text = tx.GetComponent<TextMeshProUGUI>();
        text.text = closingText;
        text.fontSize = 44f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.85f, 0.85f, 0.85f, 0f);
        text.raycastTarget = false;
    }

    private static void Stretch(RectTransform r, float margin)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(margin, 0f);
        r.offsetMax = new Vector2(-margin, 0f);
    }

    private void SetBlack(float a)
    {
        if (black != null)
            black.color = new Color(0f, 0f, 0f, a);
    }

    private IEnumerator FadeText(float from, float to, float duration)
    {
        Color c = text.color;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            c.a = Mathf.Lerp(from, to, t / duration);
            text.color = c;
            yield return null;
        }
        c.a = to;
        text.color = c;
    }
}
