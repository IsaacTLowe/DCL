using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The ending cutscene in EndingScene2 (escaping through the front door). The camera cuts between:
///  0. Flat against the wall beside the front door: a pause, then the door bursts open toward the camera.
///  1. First person: running out the open front door, down the walk, glancing back once, and into the trees.
///  2. Security camera footage from inside the forest: night-vision grey, lens static, a camera GUI. It starts out of
///     focus, hunts, then locks onto the dark figure running between the trees (the player) and zooms in.
///     The signal breaks up and drops to black.
/// Then the closing text, and the next scene (FinalScore) loads.
/// The door, runner and security camera are built by Vigil > Set Up Ending Scene 2. Everything else is made here.
/// </summary>
public class EndingCutscene2 : MonoBehaviour
{
    [Header("Front door")]
    [Tooltip("The door's hinge. The door panel is its child, so turning this swings the door.")]
    public Transform doorHinge;
    [Tooltip("Degrees around Y when fully open. Negative swings it out toward the yard.")]
    public float doorOpenAngle = -108f;
    [Tooltip("Warm light from the hallway behind the open door.")]
    public Light doorSpill;
    public float doorSpillIntensity = 2.6f;

    [Header("Door burst (camera flat against the wall beside the door)")]
    public Vector3 doorShotPosition = new Vector3(-4.6f, 1.5f, -15.45f);
    public Vector3 doorShotLookAt = new Vector3(-3.2f, 1.15f, -15.8f);
    public float doorShotFov = 60f;
    [Tooltip("Near clip during the door shot, small so the camera can sit right up against the wall without seeing into it.")]
    public float doorShotNearClip = 0.03f;
    [Tooltip("Seconds of stillness before the door bursts open.")]
    public float doorWait = 2.2f;
    public float doorOpenDuration = 0.32f;
    [Tooltip("Seconds after the door hits before cutting to the run.")]
    public float doorHoldAfter = 0.22f;

    [Header("First-person run")]
    [Tooltip("The run on the ground (y = 0), from just outside the front door into the trees.")]
    public Vector3[] runPath =
    {
        new Vector3(-3.2f, 0f, -14.5f),
        new Vector3(-3.2f, 0f, -12.4f),
        new Vector3(-3.5f, 0f, -9.6f),
        new Vector3(-5.4f, 0f, -6.6f),
        new Vector3(-8.1f, 0f, -3.1f),
        new Vector3(-10.7f, 0f, 0.4f),
        new Vector3(-12.8f, 0f, 3.8f),
    };
    public float eyeHeight = 1.62f;
    public float runSpeed = 6.3f;
    public float runAcceleration = 10f;
    public float runFov = 68f;
    public float bobAmount = 0.065f;
    [Tooltip("Meters per footstep.")]
    public float stepLength = 1.4f;
    [Tooltip("Where along the run (0 to 1) the player glances back at the house, and for how much of the run.")]
    public float glanceBackAt = 0.4f;
    public float glanceBackLength = 0.24f;
    public float glanceBackYaw = -140f;
    [Tooltip("Footsteps sound like grass instead of concrete past this z.")]
    public float grassFromZ = -9.8f;

    [Header("Security camera in the trees")]
    public Transform runner;
    public Transform[] runnerArms;
    public Transform[] runnerLegs;
    public Transform[] runnerElbows;
    public Transform[] runnerKnees;
    public Transform runnerTorso;
    public Vector3[] runnerPath =
    {
        new Vector3(-10.5f, 0f, -1f),
        new Vector3(-13f, 0f, 6f),
        new Vector3(-16f, 0f, 13f),
        new Vector3(-18.5f, 0f, 21f),
        new Vector3(-21f, 0f, 29f),
        new Vector3(-25f, 0f, 39f),
    };
    public float runnerSpeed = 5.4f;
    public float runnerStride = 1.3f;
    [Tooltip("Where the security camera sits and where it points at the start.")]
    public Transform securityCamera;
    [Tooltip("The camera's infrared lamp. Follows where the camera points, on only during this shot.")]
    public Light infrared;
    public float shot3Duration = 7.6f;
    [Tooltip("Seconds fully out of focus before the autofocus starts hunting.")]
    public float blurryFor = 1.7f;
    public float focusHuntDuration = 1.4f;
    public float camFovStart = 54f;
    public float camFovEnd = 36f;
    [Tooltip("How quickly the camera's motor pans after the runner (low = laggy).")]
    public float panSharpness = 1.3f;
    public float motionDetectedAt = 0.9f;
    public float signalLossAt = 6.7f;
    public string cameraLabel = "CAM 07   N. TREELINE";
    public string dateLabel = "11-13";
    public int clockStartSeconds = 3 * 3600 + 14 * 60 + 7;

    [Header("Closing text")]
    [TextArea(3, 8)]
    public string firstLine = "You thought you finally escaped.";
    [TextArea(1, 3)]
    public string middleLine = "But it only let you leave.";
    [TextArea(1, 3)]
    public string lastLine = "You didn't make it far.";
    public float textFadeIn = 1.6f;
    public float textHold = 4.5f;
    public float finalLineHold = 3f;
    public float textFadeOut = 1.6f;
    public string nextScene = "FinalScore";

    private Camera cam;
    private Quaternion doorClosed;
    private Spline run;
    private Spline runnerSpline;
    private Volume runVolume;
    private Volume camVolume;
    private DepthOfField dof;
    private AudioSource sfx, steps, staticHiss;
    private AudioClip stepClip, staticClip, beepClip, bangClip;

    // UI
    private Image black;
    private TMP_Text text, finalText;
    private TMP_Text middleText;
    private GameObject camGui;
    private RawImage noise, scanlines;
    private Texture2D noiseTex;
    private Color32[] noisePixels;
    private float noiseAlpha;
    private TMP_Text recText, clockText, focusText, zoomText, motionText, noSignalText;
    private Image recDot;
    private RectTransform reticle;
    private Image[] reticleParts;
    private TMP_Text boxLabel;
    private float boxNextUpdate;
    private Vector2 boxPos, boxSize;
    private bool boxGlitch;
    private Image[] signalBars;

    private void Awake()
    {
        run = new Spline(runPath);
        runnerSpline = new Spline(runnerPath);
        if (doorHinge != null)
            doorClosed = doorHinge.localRotation;
        if (runner != null)
            runner.gameObject.SetActive(false);
        if (doorSpill != null)
            doorSpill.intensity = 0f;
        if (infrared != null)
            infrared.enabled = false;
    }

    private void Start()
    {
        cam = Camera.main != null ? Camera.main : FindAnyObjectByType<Camera>();
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        BuildAudio();
        BuildVolumes();
        BuildUi();
        StartCoroutine(Play());
    }

    private IEnumerator Play()
    {
        // ---- Door burst: against the wall beside the front door. Stillness, then it slams open toward the camera.
        cam.fieldOfView = doorShotFov;
        float normalNear = cam.nearClipPlane;
        cam.nearClipPlane = doorShotNearClip;
        cam.transform.SetPositionAndRotation(doorShotPosition, Quaternion.LookRotation(doorShotLookAt - doorShotPosition));
        SetDoor(0f);
        SetSpill(0f);
        yield return new WaitForSeconds(doorWait);
        sfx.PlayOneShot(bangClip, 1f);
        for (float d = 0f; d < doorOpenDuration; d += Time.deltaTime)
        {
            float k = d / doorOpenDuration;
            SetDoor(doorOpenAngle * (1f - (1f - k) * (1f - k) * (1f - k)));
            SetSpill(k);
            yield return null;
        }
        SetDoor(doorOpenAngle);
        SetSpill(1f);
        for (float d = 0f; d < doorHoldAfter; d += Time.deltaTime)
        {
            // The camera jolts from the bang.
            float shake = 0.04f * (1f - d / doorHoldAfter);
            cam.transform.position = doorShotPosition + new Vector3(0f, Noise(d * 40f, 0f), Noise(d * 40f, 9f)) * shake;
            yield return null;
        }

        cam.nearClipPlane = normalNear;

        // ---- Shot 1: first person, running out of the house and into the trees.
        cam.fieldOfView = runFov;
        runVolume.weight = 1f;
        float travelled = 0f, speed = runSpeed, nextStep = stepLength * 0.5f;   // already at full sprint, a step out the door
        bool first = true;
        while (travelled < run.Length - 0.05f)
        {
            float dt = Time.deltaTime;
            speed = Mathf.MoveTowards(speed, runSpeed, runAcceleration * dt);
            travelled = Mathf.Min(travelled + speed * dt, run.Length);
            float p = travelled / run.Length;

            Vector3 ground = run.PointAt(travelled);
            Vector3 ahead = run.PointAt(travelled + 3.5f);
            Vector3 dir = ahead - ground;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f)
                dir = cam.transform.forward;

            float phase = travelled / stepLength * Mathf.PI;
            float bob = Mathf.Abs(Mathf.Sin(phase)) * bobAmount * 2f - bobAmount;
            float sway = Mathf.Sin(phase) * bobAmount * 0.7f;
            float roll = Mathf.Sin(phase) * 1.5f;

            float g = Mathf.InverseLerp(glanceBackAt, glanceBackAt + glanceBackLength, p);
            float glance = g > 0f && g < 1f ? Mathf.Pow(Mathf.Sin(g * Mathf.PI), 0.6f) : 0f;

            Quaternion look = Quaternion.LookRotation(dir.normalized) *
                              Quaternion.Euler(Mathf.Lerp(5f, 1f, glance), glanceBackYaw * glance, roll);
            Vector3 right = Quaternion.LookRotation(dir.normalized) * Vector3.right;
            Vector3 pos = ground + Vector3.up * (eyeHeight + bob) + right * sway;
            cam.transform.position = pos;
            cam.transform.rotation = first ? look : Quaternion.Slerp(cam.transform.rotation, look, 1f - Mathf.Exp(-14f * dt));
            first = false;

            if (travelled >= nextStep)
            {
                bool grass = ground.z > grassFromZ;
                steps.pitch = Random.Range(0.88f, 1.12f) * (grass ? 0.8f : 1f);
                steps.PlayOneShot(stepClip, grass ? 0.55f : 0.9f);
                nextStep += stepLength;
            }
            yield return null;
        }
        runVolume.weight = 0f;

        // ---- Shot 2: the security camera in the trees.
        camVolume.weight = 1f;
        camGui.SetActive(true);
        noise.gameObject.SetActive(true);
        scanlines.gameObject.SetActive(true);
        if (runner != null)
            runner.gameObject.SetActive(true);
        if (infrared != null)
            infrared.enabled = true;
        cam.fieldOfView = camFovStart;
        cam.transform.SetPositionAndRotation(securityCamera.position, securityCamera.rotation);
        staticHiss.volume = 0.12f;
        staticHiss.Play();

        float runnerTravel = 0f;
        float lockedAt = blurryFor + focusHuntDuration;
        bool beeped = false;
        for (float t = 0f; t < shot3Duration; t += Time.deltaTime)
        {
            float dt = Time.deltaTime;
            runnerTravel = Mathf.Min(runnerTravel + runnerSpeed * dt, runnerSpline.Length);
            PlaceRunner(runnerTravel);
            Vector3 target = runner != null ? runner.position + Vector3.up * 1.1f : securityCamera.position + securityCamera.forward;

            // The motor pans after the runner once it notices movement, a little behind.
            if (t > motionDetectedAt)
                Look(target, panSharpness);
            if (infrared != null)
                infrared.transform.rotation = cam.transform.rotation;

            // Out of focus, then the autofocus hunts back and forth, then holds on the runner.
            float dist = Vector3.Distance(cam.transform.position, target);
            float focus;
            if (t < blurryFor)
                focus = 0.35f + 0.05f * Mathf.Sin(t * 3f);
            else if (t < lockedAt)
                focus = Hunt((t - blurryFor) / focusHuntDuration, dist);
            else
                focus = dist;
            dof.focusDistance.value = focus;
            if (t >= lockedAt && !beeped)
            {
                sfx.PlayOneShot(beepClip, 0.35f);
                beeped = true;
            }

            // Digital zoom in once focused.
            float z = Mathf.Clamp01((t - lockedAt) / 2.2f);
            z = z * z * (3f - 2f * z);
            cam.fieldOfView = Mathf.Lerp(camFovStart, camFovEnd, z);

            // Static: a burst on the cut, a steady crawl, and then the signal breaking up.
            float loss = Mathf.Clamp01((t - signalLossAt) / (shot3Duration - signalLossAt));
            noiseAlpha = Mathf.Max(0.09f + 0.04f * Mathf.PerlinNoise(t * 2f, 3f), 0.85f * (1f - t / 0.35f), loss * loss * 0.95f);
            staticHiss.volume = Mathf.Lerp(0.12f, 0.7f, loss);
            UpdateGui(t, lockedAt, z, loss);
            yield return null;
        }

        // ---- Cut to black, then the closing text.
        SetBlack(1f);
        camGui.SetActive(false);
        noise.gameObject.SetActive(false);
        scanlines.gameObject.SetActive(false);
        camVolume.weight = 0f;
        staticHiss.Stop();
        if (runner != null)
            runner.gameObject.SetActive(false);
        yield return new WaitForSeconds(1.2f);

        yield return Fade(text, 0f, 1f, textFadeIn);
        yield return new WaitForSeconds(textHold);
        yield return Fade(middleText, 0f, 1f, textFadeIn);
        yield return new WaitForSeconds(textHold * 0.7f);
        yield return Fade(finalText, 0f, 1f, textFadeIn);
        yield return new WaitForSeconds(finalLineHold);
        StartCoroutine(Fade(text, 1f, 0f, textFadeOut));
        StartCoroutine(Fade(middleText, 1f, 0f, textFadeOut));
        yield return Fade(finalText, 1f, 0f, textFadeOut);
        yield return new WaitForSeconds(0.6f);

        if (Application.CanStreamedLevelBeLoaded(nextScene))
            SceneManager.LoadScene(nextScene);
        else
            Debug.LogError($"EndingCutscene2: scene \"{nextScene}\" isn't in the build. Add it in File > Build Profiles.");
    }

    private void Update()
    {
        if (noise != null && noise.gameObject.activeSelf)
            UpdateNoise();
    }

    // ------------------------------------------------------------------ door, runner, camera

    private void SetDoor(float angle)
    {
        if (doorHinge != null)
            doorHinge.localRotation = doorClosed * Quaternion.Euler(0f, angle, 0f);
    }

    private void SetSpill(float k)
    {
        if (doorSpill != null)
            doorSpill.intensity = doorSpillIntensity * k;
    }

    private void PlaceRunner(float d)
    {
        if (runner == null)
            return;
        Vector3 here = runnerSpline.PointAt(d);
        Vector3 dir = runnerSpline.PointAt(d + 1f) - runnerSpline.PointAt(d - 1f);
        dir.y = 0f;
        // One footstep per half cycle. Index 0 is the left side, 1 the right (half a cycle apart).
        float phase = d / runnerStride * Mathf.PI;
        runner.position = here + Vector3.up * (Mathf.Abs(Mathf.Sin(phase)) * 0.06f - 0.02f);
        if (dir.sqrMagnitude > 1e-6f)
            runner.rotation = Quaternion.LookRotation(dir.normalized);
        if (runnerTorso != null)
            runnerTorso.localRotation = Quaternion.Euler(13f + Mathf.Abs(Mathf.Sin(phase)) * 3f, Mathf.Sin(phase) * 9f, 0f);

        for (int i = 0; i < 2; i++)
        {
            float p = phase + i * Mathf.PI;
            float s = Mathf.Sin(p), c = Mathf.Cos(p);
            // Legs: thigh swings forward and back; the knee folds most while the leg comes through.
            if (runnerLegs != null && i < runnerLegs.Length && runnerLegs[i] != null)
                runnerLegs[i].localRotation = Quaternion.Euler(-s * 46f - 8f, 0f, 0f);
            if (runnerKnees != null && i < runnerKnees.Length && runnerKnees[i] != null)
                runnerKnees[i].localRotation = Quaternion.Euler(12f + 95f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(p + 0.5f)), 1.4f), 0f, 0f);
            // Arms: opposite the legs, elbows bent and pumping.
            if (runnerArms != null && i < runnerArms.Length && runnerArms[i] != null)
                runnerArms[i].localRotation = Quaternion.Euler(s * 52f, 0f, (i == 0 ? -1f : 1f) * 8f);
            if (runnerElbows != null && i < runnerElbows.Length && runnerElbows[i] != null)
                runnerElbows[i].localRotation = Quaternion.Euler(-85f - c * 15f, 0f, 0f);
        }
    }

    private void Look(Vector3 target, float sharpness)
    {
        Vector3 d = target - cam.transform.position;
        if (d.sqrMagnitude < 1e-4f)
            return;
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-sharpness * Time.deltaTime));
    }

    /// <summary>The autofocus overshooting and undershooting before it settles on the right distance.</summary>
    private static float Hunt(float u, float dist)
    {
        float[] at = { 0f, 0.3f, 0.55f, 0.8f, 1f };
        float[] val = { 0.35f, dist * 2.6f, dist * 0.5f, dist * 1.2f, dist };
        for (int i = 1; i < at.Length; i++)
            if (u <= at[i])
            {
                float k = Mathf.InverseLerp(at[i - 1], at[i], u);
                return Mathf.Lerp(val[i - 1], val[i], k * k * (3f - 2f * k));
            }
        return dist;
    }

    private static float Noise(float x, float seed) => Mathf.PerlinNoise(x, seed) * 2f - 1f;

    // ------------------------------------------------------------------ post-processing

    private void BuildVolumes()
    {
        VolumeProfile runProfile = MakeVolume("Run look", out runVolume);
        Vignette rv = runProfile.Add<Vignette>(true);
        rv.intensity.value = 0.32f;
        rv.smoothness.value = 0.5f;
        rv.color.value = Color.black;
        ChromaticAberration rc = runProfile.Add<ChromaticAberration>(true);
        rc.intensity.value = 0.25f;
        MotionBlur mb = runProfile.Add<MotionBlur>(true);
        mb.intensity.value = 0.35f;
        mb.quality.value = MotionBlurQuality.Medium;

        VolumeProfile camProfile = MakeVolume("Security camera look", out camVolume);
        dof = camProfile.Add<DepthOfField>(true);
        dof.mode.value = DepthOfFieldMode.Bokeh;
        dof.focusDistance.value = 0.35f;
        dof.focalLength.value = 110f;
        dof.aperture.value = 2f;
        ColorAdjustments ca = camProfile.Add<ColorAdjustments>(true);
        ca.saturation.value = -88f;
        ca.postExposure.value = 1.7f;
        ca.contrast.value = 22f;
        ca.colorFilter.value = new Color(0.86f, 1f, 0.9f);
        FilmGrain fg = camProfile.Add<FilmGrain>(true);
        fg.type.value = FilmGrainLookup.Medium3;
        fg.intensity.value = 0.8f;
        fg.response.value = 0.6f;
        Vignette cv = camProfile.Add<Vignette>(true);
        cv.intensity.value = 0.45f;
        cv.smoothness.value = 0.45f;
        cv.color.value = Color.black;
        ChromaticAberration cc = camProfile.Add<ChromaticAberration>(true);
        cc.intensity.value = 0.4f;
        LensDistortion ld = camProfile.Add<LensDistortion>(true);
        ld.intensity.value = -0.3f;
        ld.scale.value = 1.05f;
        Bloom bl = camProfile.Add<Bloom>(true);
        bl.intensity.value = 0.7f;
        bl.threshold.value = 0.8f;
    }

    private VolumeProfile MakeVolume(string name, out Volume volume)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50f;
        volume.weight = 0f;
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        volume.sharedProfile = profile;
        return profile;
    }

    // ------------------------------------------------------------------ audio (made here, no extra files)

    private void BuildAudio()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        steps = gameObject.AddComponent<AudioSource>();
        steps.playOnAwake = false;
        staticHiss = gameObject.AddComponent<AudioSource>();
        staticHiss.playOnAwake = false;
        staticHiss.loop = true;

        bangClip = MakeClip("Door bang", 0.7f, (t, r) =>
            (Mathf.Sin(2f * Mathf.PI * 62f * t) * 0.9f + (float)(r.NextDouble() * 2 - 1) * 0.6f * Mathf.Exp(-t * 40f)) * Mathf.Exp(-t * 8f));
        float lp = 0f;
        stepClip = MakeClip("Footstep", 0.16f, (t, r) =>
        {
            lp += ((float)(r.NextDouble() * 2 - 1) - lp) * 0.18f;
            return (lp * 2.2f + Mathf.Sin(2f * Mathf.PI * 85f * t) * 0.4f) * Mathf.Exp(-t * 32f);
        });
        float a = 0f, b = 0f;
        staticClip = MakeClip("Static", 2f, (t, r) =>
        {
            float n = (float)(r.NextDouble() * 2 - 1);
            a += (n - a) * 0.6f;
            b += (n - b) * 0.05f;
            float crackle = r.NextDouble() < 0.0008 ? (float)(r.NextDouble() * 2 - 1) * 2f : 0f;
            return (a - b) * 0.5f + crackle;
        });
        beepClip = MakeClip("Focus beep", 0.07f, (t, r) => Mathf.Sin(2f * Mathf.PI * 2300f * t) * 0.5f * Mathf.Clamp01(1f - t / 0.07f));
        staticHiss.clip = staticClip;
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
        GameObject root = new GameObject("Ending 2 overlay");
        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // Lens static and scanlines, under the GUI.
        noiseTex = new Texture2D(240, 136, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        noisePixels = new Color32[noiseTex.width * noiseTex.height];
        noise = NewRaw(root.transform, "Lens static", noiseTex);
        noise.gameObject.SetActive(false);

        var lines = new Texture2D(1, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        lines.SetPixels32(new[] { new Color32(0, 0, 0, 90), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 0), new Color32(0, 0, 0, 30) });
        lines.Apply();
        scanlines = NewRaw(root.transform, "Scanlines", lines);
        scanlines.uvRect = new Rect(0f, 0f, 1f, 1080f / 4f);
        scanlines.gameObject.SetActive(false);

        BuildCameraGui(root.transform);

        GameObject b = new GameObject("Black", typeof(RectTransform), typeof(Image));
        b.transform.SetParent(root.transform, false);
        Stretch((RectTransform)b.transform, 0f);
        black = b.GetComponent<Image>();
        black.raycastTarget = false;
        SetBlack(0f);

        text = Label(root.transform, "Closing text", firstLine, new Vector2(0.5f, 0.5f), new Vector2(0f, 110f), new Vector2(1300f, 100f), 46f,
            TextAlignmentOptions.Center, new Color(0.82f, 0.82f, 0.82f, 0f));
        finalText = Label(root.transform, "Final line", lastLine, new Vector2(0.5f, 0.5f), new Vector2(0f, -110f), new Vector2(1300f, 100f), 42f,
            TextAlignmentOptions.Center, new Color(0.62f, 0.1f, 0.1f, 0f));
        finalText.fontStyle = FontStyles.Italic;
        middleText = Label(root.transform, "Middle line", middleLine, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 100f), 40f,
            TextAlignmentOptions.Center, new Color(0.72f, 0.72f, 0.72f, 0f));
    }

    private void BuildCameraGui(Transform parent)
    {
        camGui = new GameObject("Security camera GUI", typeof(RectTransform));
        camGui.transform.SetParent(parent, false);
        Stretch((RectTransform)camGui.transform, 0f);
        Transform g = camGui.transform;
        Color white = new Color(0.92f, 0.95f, 0.92f, 0.92f);

        // Corner brackets.
        foreach (Vector2 c in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
        {
            Vector2 inward = new Vector2(c.x < 0.5f ? 1f : -1f, c.y < 0.5f ? 1f : -1f);
            Bar(g, "Bracket", c, inward * 60f + new Vector2(inward.x * 45f, 0f), new Vector2(90f, 4f), white);
            Bar(g, "Bracket", c, inward * 60f + new Vector2(0f, inward.y * 45f), new Vector2(4f, 90f), white);
        }

        // Top left: REC and the camera's name.
        GameObject dot = new GameObject("REC dot", typeof(RectTransform), typeof(Image));
        dot.transform.SetParent(g, false);
        Place((RectTransform)dot.transform, new Vector2(0f, 1f), new Vector2(110f, -105f), new Vector2(26f, 26f));
        recDot = dot.GetComponent<Image>();
        recDot.sprite = CircleSprite();
        recDot.color = new Color(0.95f, 0.1f, 0.08f);
        recDot.raycastTarget = false;
        recText = Label(g, "REC", "REC", new Vector2(0f, 1f), new Vector2(205f, -105f), new Vector2(140f, 50f), 38f, TextAlignmentOptions.Left, white);
        Label(g, "Camera name", cameraLabel, new Vector2(0f, 1f), new Vector2(347f, -150f), new Vector2(500f, 40f), 28f, TextAlignmentOptions.Left, white);

        // Top right: date and time.
        clockText = Label(g, "Clock", "", new Vector2(1f, 1f), new Vector2(-270f, -105f), new Vector2(420f, 50f), 36f, TextAlignmentOptions.Right, white);

        // Bottom: infrared, focus, zoom, signal.
        Label(g, "IR", "IR  ON", new Vector2(0f, 0f), new Vector2(190f, 110f), new Vector2(200f, 40f), 28f, TextAlignmentOptions.Left, white);
        focusText = Label(g, "Focus", "AF  ---", new Vector2(0f, 0f), new Vector2(240f, 150f), new Vector2(300f, 40f), 28f, TextAlignmentOptions.Left, white);
        zoomText = Label(g, "Zoom", "x1.0", new Vector2(1f, 0f), new Vector2(-300f, 110f), new Vector2(160f, 40f), 28f, TextAlignmentOptions.Right, white);
        signalBars = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            float h = 12f + i * 9f;
            signalBars[i] = Bar(g, "Signal bar", new Vector2(1f, 0f), new Vector2(-190f + i * 16f, 92f + h * 0.5f), new Vector2(10f, h), white);
        }

        // Center: the focus box and motion warning.
        GameObject r = new GameObject("Focus box", typeof(RectTransform));
        r.transform.SetParent(g, false);
        reticle = (RectTransform)r.transform;
        Place(reticle, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 220f));
        var parts = new List<Image>();
        foreach (Vector2 c in new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) })
        {
            Vector2 inward = new Vector2(c.x < 0.5f ? 1f : -1f, c.y < 0.5f ? 1f : -1f);
            parts.Add(Bar(reticle, "Corner", c, new Vector2(inward.x * 15f, 1f * inward.y), new Vector2(30f, 3f), white));
            parts.Add(Bar(reticle, "Corner", c, new Vector2(inward.x * 1f, inward.y * 15f), new Vector2(3f, 30f), white));
        }
        reticleParts = parts.ToArray();
        boxLabel = Label(reticle, "Box label", "", new Vector2(0f, 1f), new Vector2(110f, 22f), new Vector2(220f, 34f), 22f,
            TextAlignmentOptions.Left, new Color(1f, 0.82f, 0.3f, 0.95f));
        reticle.gameObject.SetActive(false);
        motionText = Label(g, "Motion", "MOTION DETECTED", new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(600f, 50f), 32f,
            TextAlignmentOptions.Center, new Color(1f, 0.82f, 0.3f, 0.95f));
        motionText.characterSpacing = 8f;
        noSignalText = Label(g, "No signal", "NO SIGNAL", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 120f), 72f,
            TextAlignmentOptions.Center, white);
        noSignalText.characterSpacing = 14f;
        noSignalText.gameObject.SetActive(false);

        camGui.SetActive(false);
    }

    private void UpdateGui(float t, float lockedAt, float zoom, float loss)
    {
        bool blink = Mathf.Repeat(t, 1f) < 0.6f;
        recDot.enabled = blink;

        int secs = clockStartSeconds + Mathf.FloorToInt(t);
        int frame = Mathf.FloorToInt(Mathf.Repeat(t, 1f) * 30f);
        clockText.text = $"{dateLabel}   {secs / 3600 % 24:00}:{secs / 60 % 60:00}:{secs % 60:00}:{frame:00}";

        if (t < blurryFor)
            focusText.text = "AF  ---";
        else if (t < lockedAt)
            focusText.text = Mathf.Repeat(t, 0.4f) < 0.2f ? "AF  FOCUSING" : "AF";
        else
            focusText.text = "AF  LOCK";
        zoomText.text = $"x{Mathf.Lerp(1f, camFovStart / camFovEnd, zoom):0.0}";

        UpdateMotionBox(t, lockedAt, loss);

        motionText.gameObject.SetActive(t > motionDetectedAt && Mathf.Repeat(t, 0.8f) < 0.5f && loss < 0.3f);

        // Losing signal: bars drop out, then NO SIGNAL.
        int bars = loss <= 0f ? 4 : Mathf.Clamp(3 - Mathf.FloorToInt(loss * 4f), 0, 4);
        for (int i = 0; i < signalBars.Length; i++)
            signalBars[i].enabled = i < bars;
        noSignalText.gameObject.SetActive(loss > 0.55f);
    }

    /// <summary>
    /// The motion-detection box. Like a cheap tracker, it follows the runner in steps a few times a second, never quite
    /// agreeing on its shape: it jumps, stretches, splits wide, drops out for a frame or two, and flickers.
    /// </summary>
    private void UpdateMotionBox(float t, float lockedAt, float loss)
    {
        if (runner == null || t < motionDetectedAt || loss > 0.6f)
        {
            reticle.gameObject.SetActive(false);
            return;
        }

        RectTransform area = (RectTransform)camGui.transform;
        Vector3 feet = cam.WorldToScreenPoint(runner.position);
        Vector3 head = cam.WorldToScreenPoint(runner.position + Vector3.up * 1.85f);
        if (feet.z <= 0f || head.z <= 0f)
        {
            reticle.gameObject.SetActive(false);
            return;
        }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, feet, null, out Vector2 f);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, head, null, out Vector2 h);
        float height = Mathf.Max(Mathf.Abs(h.y - f.y), 40f);
        Vector2 center = (f + h) * 0.5f;
        bool locked = t >= lockedAt;
        float messy = locked ? 0.12f : 0.3f;   // it gets steadier once focused, but never steady

        if (t >= boxNextUpdate)
        {
            boxNextUpdate = t + Random.Range(0.05f, locked ? 0.14f : 0.2f);
            boxGlitch = Random.value < (locked ? 0.1f : 0.22f);
            Vector2 size = new Vector2(height * 0.55f, height * 1.1f);
            size.x *= Random.Range(1f - messy, 1f + messy * 1.6f);
            size.y *= Random.Range(1f - messy, 1f + messy * 1.2f);
            Vector2 pos = center + new Vector2(Random.Range(-1f, 1f) * size.x, Random.Range(-1f, 1f) * size.y) * messy * 0.6f;
            if (boxGlitch)
            {
                // A bad frame: the box lurches, goes wide, or grabs the wrong patch of trees.
                switch (Random.Range(0, 3))
                {
                    case 0: size.x *= Random.Range(1.8f, 2.8f); break;
                    case 1: size.y *= Random.Range(0.4f, 0.6f); pos.y += size.y * 0.6f; break;
                    default: pos += new Vector2(Random.Range(-1f, 1f), Random.Range(-0.5f, 0.5f)) * height * 0.8f; break;
                }
            }
            boxPos = pos;
            boxSize = new Vector2(Mathf.Max(size.x, 36f), Mathf.Max(size.y, 36f));
            boxLabel.text = $"OBJ 01  {(boxGlitch ? Random.Range(12, 40) : Random.Range(locked ? 78 : 41, locked ? 97 : 74))}%";
        }

        // Flicker: whole frames dropped, more often before it locks and when the signal goes.
        bool visible = Random.value > (locked ? 0.08f : 0.2f) + loss * 0.6f;
        reticle.gameObject.SetActive(visible);
        if (!visible)
            return;
        reticle.anchoredPosition = boxPos + new Vector2(Random.Range(-2f, 2f), 0f);
        reticle.sizeDelta = boxSize;

        Color c = locked ? new Color(1f, 0.78f, 0.22f, 1f) : new Color(1f, 0.9f, 0.45f, 1f);
        c.a = Random.Range(0.55f, 1f) * (boxGlitch ? 0.6f : 1f);
        foreach (Image p in reticleParts)
            p.color = c;
        boxLabel.color = c;
        boxLabel.enabled = Random.value > 0.15f;
    }

    private void UpdateNoise()
    {
        int w = noiseTex.width, h = noiseTex.height;
        // A bright band of interference crawls up the picture now and then.
        float bandCenter = Mathf.Repeat(Time.time * 0.35f, 1.6f) * h;
        bool tear = Random.value < 0.06f;
        int tearRow = Random.Range(0, h), tearHeight = Random.Range(2, 10);
        for (int y = 0; y < h; y++)
        {
            float band = Mathf.Clamp01(1f - Mathf.Abs(y - bandCenter) / 6f);
            bool torn = tear && y >= tearRow && y < tearRow + tearHeight;
            int row = y * w;
            for (int x = 0; x < w; x++)
            {
                byte v = (byte)Random.Range(0, 256);
                byte a = (byte)Mathf.Clamp(v * (0.55f + band * 0.8f + (torn ? 1.2f : 0f)), 0f, 255f);
                noisePixels[row + x] = new Color32(v, v, v, a);
            }
        }
        noiseTex.SetPixels32(noisePixels);
        noiseTex.Apply(false);
        noise.uvRect = new Rect(tear ? Random.Range(-0.02f, 0.02f) : 0f, 0f, 1f, 1f);
        noise.color = new Color(1f, 1f, 1f, noiseAlpha);
    }

    private static RawImage NewRaw(Transform parent, string name, Texture tex)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform, 0f);
        RawImage img = go.GetComponent<RawImage>();
        img.texture = tex;
        img.raycastTarget = false;
        return img;
    }

    private static Image Bar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, anchor, position, size);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text Label(Transform parent, string name, string value, Vector2 anchor, Vector2 position, Vector2 size, float fontSize,
        TextAlignmentOptions align, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, anchor, position, size);
        TMP_Text tx = go.GetComponent<TextMeshProUGUI>();
        tx.text = value;
        tx.fontSize = fontSize;
        tx.alignment = align;
        tx.color = color;
        tx.raycastTarget = false;
        return tx;
    }

    private static void Place(RectTransform r, Vector2 anchor, Vector2 position, Vector2 size)
    {
        r.anchorMin = r.anchorMax = anchor;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = position;
        r.sizeDelta = size;
    }

    private static void Stretch(RectTransform r, float margin)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(margin, 0f);
        r.offsetMax = new Vector2(-margin, 0f);
    }

    private static Sprite CircleSprite()
    {
        const int s = 32;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        for (int y = 0; y < s; y++)
        for (int x = 0; x < s; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s * 0.5f, s * 0.5f));
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(s * 0.5f - d)));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, s, s), new Vector2(0.5f, 0.5f));
    }

    private void SetBlack(float a)
    {
        if (black != null)
            black.color = new Color(0f, 0f, 0f, a);
    }

    private static IEnumerator Fade(TMP_Text tx, float from, float to, float duration)
    {
        Color c = tx.color;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            c.a = Mathf.Lerp(from, to, t / duration);
            tx.color = c;
            yield return null;
        }
        c.a = to;
        tx.color = c;
    }

    // ------------------------------------------------------------------ path

    /// <summary>A Catmull-Rom curve through the points, sampled so positions can be looked up by distance.</summary>
    private class Spline
    {
        private readonly List<Vector3> samples = new List<Vector3>();
        private readonly List<float> distances = new List<float>();
        public float Length { get; }

        public Spline(Vector3[] path)
        {
            var pts = new List<Vector3>(path);
            float total = 0f;
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Count - 1)];
                for (int s = 0; s < 12; s++)
                {
                    float t = s / 12f, t2 = t * t, t3 = t2 * t;
                    Vector3 q = 0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3);
                    if (samples.Count > 0)
                        total += Vector3.Distance(samples[samples.Count - 1], q);
                    samples.Add(q);
                    distances.Add(total);
                }
            }
            Vector3 last = pts[pts.Count - 1];
            if (samples.Count > 0)
                total += Vector3.Distance(samples[samples.Count - 1], last);
            samples.Add(last);
            distances.Add(total);
            Length = total;
        }

        public Vector3 PointAt(float d)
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
    }
}
