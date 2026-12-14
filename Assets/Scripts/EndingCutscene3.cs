using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The secret ending in EndingScene3 (escaping with every puzzle done). A dark room, a wall of old TVs, each one
/// a security-camera feed from somewhere in the house: rolling static, flicker, a timestamp and REC. The camera
/// creeps in. Then every screen dies at once, a beat of silence, and two lines type out on black.
/// Built by Vigil > Build Ending Scene 3. Everything (static, sounds, text) is made here at runtime: no extra files.
/// </summary>
public class EndingCutscene3 : MonoBehaviour
{
    [System.Serializable]
    public class Monitor
    {
        public Renderer screen;        // the picture (unlit, the feed's still)
        public Renderer overlay;       // static on top (unlit, transparent)
        public TMP_Text label;         // "CAM 03  GARAGE" etc.
        public TMP_Text stamp;         // REC + clock
        public string camName = "CAM 01";
        public bool deadFeed;          // shows only snow and NO SIGNAL
        public Renderer beam;          // the shaft of light the screen throws into the dark room
        public Light light;            // what actually lights the room in front of it
        [HideInInspector] public float lightBase;
    }

    [Header("Monitors")]
    public Monitor[] monitors = new Monitor[0];
    public Material staticMaterial;    // shared by every overlay; its texture is replaced with live noise

    [Header("Camera")]
    public Transform cameraStart;
    public Transform cameraEnd;
    public float monitorsDuration = 9f;

    [Header("Closing text")]
    [TextArea(1, 3)] public string firstLine = "this one is special.";
    [TextArea(1, 3)] public string secondLine = "we liked watching you play.";
    public float silenceBeforeText = 1.4f;
    public float typeInterval = 0.085f;
    public float pauseBetweenLines = 1.6f;
    public float finalHold = 4f;
    public float textFadeOut = 1.6f;
    public string nextScene = "FinalScore";

    [Header("Clock on the feeds")]
    public int clockStartSeconds = 3 * 3600 + 33 * 60 + 12;
    public string dateLabel = "11-14";

    private Camera cam;
    private Texture2D noiseTex;
    private Color32[] noisePixels;
    private MaterialPropertyBlock block;
    private float[] flickerSeed, dropUntil, snowUntil;
    private bool screensOn = true;
    private AudioSource hum, hiss, sfx;
    private AudioClip keyClip, offClip;
    private Image black;
    private TMP_Text text;

    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int BaseMapST = Shader.PropertyToID("_BaseMap_ST");

    private void Awake()
    {
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        block = new MaterialPropertyBlock();
        int n = monitors.Length;
        flickerSeed = new float[n];
        dropUntil = new float[n];
        snowUntil = new float[n];
        for (int i = 0; i < n; i++)
        {
            flickerSeed[i] = Random.Range(0f, 100f);
            if (monitors[i].light != null)
                monitors[i].lightBase = monitors[i].light.intensity;
        }

        noiseTex = new Texture2D(160, 120, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        noisePixels = new Color32[noiseTex.width * noiseTex.height];
        if (staticMaterial != null)
        {
            staticMaterial = new Material(staticMaterial);   // don't touch the asset
            staticMaterial.SetTexture("_BaseMap", noiseTex);
            foreach (Monitor m in monitors)
                if (m.overlay != null)
                    m.overlay.sharedMaterial = staticMaterial;
        }

        BuildAudio();
        BuildUi();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        StartCoroutine(Play());
    }

    private IEnumerator Play()
    {
        hum.Play();
        hiss.Play();

        // Fade up from black onto the wall of screens, creeping in.
        for (float t = 0f; t < monitorsDuration; t += Time.deltaTime)
        {
            SetBlack(1f - Mathf.Clamp01(t / 1.2f));
            if (cam != null && cameraStart != null && cameraEnd != null)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / monitorsDuration);
                cam.transform.SetPositionAndRotation(
                    Vector3.Lerp(cameraStart.position, cameraEnd.position, k),
                    Quaternion.Slerp(cameraStart.rotation, cameraEnd.rotation, k));
            }
            // It gets worse toward the end: more drop-outs, more snow.
            float unrest = Mathf.Clamp01((t - monitorsDuration * 0.55f) / (monitorsDuration * 0.45f));
            hiss.volume = Mathf.Lerp(0.18f, 0.45f, unrest);
            Disturb(unrest);
            yield return null;
        }

        // Everything dies at once.
        screensOn = false;
        foreach (Monitor m in monitors)
        {
            SetScreen(m, Color.black, Vector2.zero);
            if (m.overlay != null) m.overlay.enabled = false;
            if (m.label != null) m.label.enabled = false;
            if (m.stamp != null) m.stamp.enabled = false;
            if (m.beam != null) m.beam.enabled = false;
            if (m.light != null) m.light.enabled = false;
        }
        hum.Stop();
        hiss.Stop();
        sfx.PlayOneShot(offClip, 0.9f);
        SetBlack(1f);

        yield return new WaitForSeconds(silenceBeforeText);

        // Typewriter, on black.
        text.text = "";
        text.color = new Color(0.86f, 0.86f, 0.82f, 1f);
        yield return Type(firstLine, "");
        yield return new WaitForSeconds(pauseBetweenLines);
        yield return Type(secondLine, firstLine + "\n\n");
        yield return new WaitForSeconds(finalHold);

        Color c = text.color;
        for (float t = 0f; t < textFadeOut; t += Time.deltaTime)
        {
            c.a = 1f - t / textFadeOut;
            text.color = c;
            yield return null;
        }
        text.color = new Color(c.r, c.g, c.b, 0f);
        yield return new WaitForSeconds(0.6f);

        if (Application.CanStreamedLevelBeLoaded(nextScene))
            SceneManager.LoadScene(nextScene);
        else
            Debug.LogError($"EndingCutscene3: scene \"{nextScene}\" isn't in the build. Add it in File > Build Profiles.");
    }

    private IEnumerator Type(string line, string before)
    {
        for (int i = 1; i <= line.Length; i++)
        {
            char ch = line[i - 1];
            // A blinking-free cursor block after the last letter, like an old terminal.
            text.text = before + line.Substring(0, i) + (i < line.Length ? "_" : "");
            if (!char.IsWhiteSpace(ch))
                sfx.PlayOneShot(keyClip, Random.Range(0.35f, 0.55f));
            float wait = typeInterval * Random.Range(0.7f, 1.4f);
            if (ch == '.' || ch == ',')
                wait += 0.25f;
            yield return new WaitForSeconds(wait);
        }
        text.text = before + line;
    }

    // ------------------------------------------------------------------ the screens

    private void Update()
    {
        if (!screensOn)
            return;
        UpdateNoise();

        float now = Time.time;
        int secs = clockStartSeconds + Mathf.FloorToInt(Time.timeSinceLevelLoad);
        string clock = $"{dateLabel}  {secs / 3600 % 24:00}:{secs / 60 % 60:00}:{secs % 60:00}";
        bool recOn = Mathf.Repeat(now, 1f) < 0.6f;

        for (int i = 0; i < monitors.Length; i++)
        {
            Monitor m = monitors[i];
            bool snow = m.deadFeed || now < snowUntil[i];
            bool dropped = now < dropUntil[i];

            // Brightness: an uneven CRT flicker, sometimes a hard dip.
            float f = 0.82f + 0.18f * Mathf.PerlinNoise(now * 9f, flickerSeed[i]) + (Random.value < 0.03f ? -0.35f : 0f);
            float roll = Mathf.Repeat(now * 0.07f + flickerSeed[i], 1f);   // the picture slowly slipping
            Vector2 offset = new Vector2(Random.value < 0.04f ? Random.Range(-0.02f, 0.02f) : 0f, Random.value < 0.02f ? roll : 0f);
            if (snow || dropped)
                SetScreen(m, dropped && !snow ? Color.black : new Color(0.05f, 0.05f, 0.05f), Vector2.zero);
            else
                SetScreen(m, new Color(f, f, f), offset);

            if (m.overlay != null)
            {
                m.overlay.GetPropertyBlock(block);
                float a = snow ? 0.95f : dropped ? 0f : 0.16f + 0.12f * Mathf.PerlinNoise(now * 3f, flickerSeed[i] + 7f);
                block.SetColor(BaseColor, new Color(1f, 1f, 1f, a));
                block.SetVector(BaseMapST, new Vector4(1f, 1f, Random.value, Random.value));
                m.overlay.SetPropertyBlock(block);
            }
            if (m.label != null)
                m.label.text = snow ? $"{m.camName}\nNO SIGNAL" : m.camName;
            if (m.stamp != null)
                m.stamp.text = snow || dropped ? "" : $"{(recOn ? "<color=#E02020>●</color>" : " ")} REC   {clock}";
        }
    }

    /// <summary>Random drop-outs and bursts of snow; more of them as `unrest` goes from 0 to 1.</summary>
    private void Disturb(float unrest)
    {
        float now = Time.time;
        for (int i = 0; i < monitors.Length; i++)
        {
            if (now < dropUntil[i] || now < snowUntil[i])
                continue;
            float chance = Time.deltaTime * (0.08f + unrest * 1.2f);
            if (Random.value < chance)
                snowUntil[i] = now + Random.Range(0.15f, 0.6f + unrest);
            else if (Random.value < chance * 0.5f)
                dropUntil[i] = now + Random.Range(0.05f, 0.25f);
        }
    }

    private void SetScreen(Monitor m, Color color, Vector2 offset)
    {
        if (m.screen == null)
            return;
        m.screen.GetPropertyBlock(block);
        block.SetColor(BaseColor, color);
        block.SetVector(BaseMapST, new Vector4(1f, 1f, offset.x, offset.y));
        m.screen.SetPropertyBlock(block);

        // The beam and the light follow the picture: brighter screen, brighter shaft; snow is a dim grey glow.
        float lum = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
        if (m.overlay != null && m.overlay.enabled && lum < 0.1f && color != Color.black)
            lum = 0.35f;
        if (m.beam != null)
        {
            m.beam.GetPropertyBlock(block);
            block.SetColor(BaseColor, new Color(0.55f, 0.68f, 0.6f, 0.05f * lum));
            m.beam.SetPropertyBlock(block);
        }
        if (m.light != null)
            m.light.intensity = m.lightBase * lum;
    }

    private void UpdateNoise()
    {
        int w = noiseTex.width, h = noiseTex.height;
        float bandCenter = Mathf.Repeat(Time.time * 0.3f, 1.5f) * h;   // a brighter band crawling up
        for (int y = 0; y < h; y++)
        {
            float band = Mathf.Clamp01(1f - Mathf.Abs(y - bandCenter) / 7f);
            bool scan = (y & 1) == 0;
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                byte v = (byte)Random.Range(0, 256);
                byte a = (byte)Mathf.Clamp(v * (0.6f + band * 0.9f) * (scan ? 1f : 0.55f), 0f, 255f);
                noisePixels[row + x] = new Color32(v, v, v, a);
            }
        }
        noiseTex.SetPixels32(noisePixels);
        noiseTex.Apply(false);
    }

    // ------------------------------------------------------------------ audio (made here, no extra files)

    private void BuildAudio()
    {
        hum = gameObject.AddComponent<AudioSource>();
        hum.loop = true;
        hum.playOnAwake = false;
        hum.volume = 0.25f;
        hiss = gameObject.AddComponent<AudioSource>();
        hiss.loop = true;
        hiss.playOnAwake = false;
        hiss.volume = 0.18f;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;

        // Mains hum plus the high CRT whine, looping cleanly over 1 s.
        hum.clip = MakeClip("Monitor hum", 1f, (t, r) =>
            Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.25f +
            Mathf.Sin(2f * Mathf.PI * 180f * t) * 0.1f + Mathf.Sin(2f * Mathf.PI * 15734f * t) * 0.03f);
        float a = 0f, b = 0f;
        hiss.clip = MakeClip("Static", 2f, (t, r) =>
        {
            float n = (float)(r.NextDouble() * 2 - 1);
            a += (n - a) * 0.6f;
            b += (n - b) * 0.05f;
            float crackle = r.NextDouble() < 0.001 ? (float)(r.NextDouble() * 2 - 1) * 2f : 0f;
            return (a - b) * 0.5f + crackle;
        });
        // A dry typewriter key: a click and a short thunk.
        keyClip = MakeClip("Key", 0.09f, (t, r) =>
            ((float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-t * 180f) * 0.9f + Mathf.Sin(2f * Mathf.PI * 140f * t) * Mathf.Exp(-t * 60f) * 0.5f));
        // Every screen cutting out: a low thump and the whine dropping away.
        offClip = MakeClip("Power off", 1.2f, (t, r) =>
            Mathf.Sin(2f * Mathf.PI * 48f * t) * Mathf.Exp(-t * 9f) * 0.9f +
            (float)(r.NextDouble() * 2 - 1) * Mathf.Exp(-t * 30f) * 0.5f +
            Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(15734f, 9000f, t) * t) * 0.05f * Mathf.Exp(-t * 4f));
    }

    private static AudioClip MakeClip(string name, float seconds, System.Func<float, System.Random, float> sample)
    {
        const int rate = 44100;
        int n = Mathf.CeilToInt(seconds * rate);
        var data = new float[n];
        var r = new System.Random(name.GetHashCode());
        for (int i = 0; i < n; i++)
            data[i] = Mathf.Clamp(sample(i / (float)rate, r), -1f, 1f);
        AudioClip clip = AudioClip.Create(name, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // ------------------------------------------------------------------ UI

    private void BuildUi()
    {
        GameObject root = new GameObject("Ending 3 overlay");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject b = new GameObject("Black", typeof(RectTransform), typeof(Image));
        b.transform.SetParent(root.transform, false);
        Stretch((RectTransform)b.transform);
        black = b.GetComponent<Image>();
        black.raycastTarget = false;
        SetBlack(1f);

        GameObject tg = new GameObject("Typewriter", typeof(RectTransform), typeof(TextMeshProUGUI));
        tg.transform.SetParent(root.transform, false);
        RectTransform tr = (RectTransform)tg.transform;
        tr.anchorMin = new Vector2(0.2f, 0.3f);
        tr.anchorMax = new Vector2(0.8f, 0.7f);
        tr.offsetMin = tr.offsetMax = Vector2.zero;
        text = tg.GetComponent<TextMeshProUGUI>();
        text.text = "";
        text.fontSize = 46f;
        text.characterSpacing = 6f;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
    }

    private static void Stretch(RectTransform r)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    private void SetBlack(float a)
    {
        if (black != null)
            black.color = new Color(0f, 0f, 0f, a);
    }
}
