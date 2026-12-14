using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the secret ending: Vigil > Build Ending Scene 3.
///  1. Takes the security-camera feeds: opens the Boiler Room, Garage and Living Room in the background (one at a
///     time, everything else hidden), puts a camera up in a top corner looking back across the room at where the
///     player starts, renders it, and turns it into a grainy night-vision CCTV frame. Plus the basement stairs and
///     the front porch. Saved as Assets/Art/Ending3/Feed NN.png. Your scenes aren't changed or saved.
///  2. Makes Assets/Scenes/EndingScene3.unity: a dark room with a 4 x 3 wall of old TVs (9 feeds and 3 dead
///     channels), the camera creeping toward them, and EndingCutscene3 to run it all.
///  3. Puts EndingScene3 in the build, after EndingScene2.
/// Running it again retakes the feeds and rebuilds the scene. Runs by itself once after Unity compiles it.
/// </summary>
[InitializeOnLoad]
public static class VigilEndingScene3Setup
{
    private const string ScenePath = "Assets/Scenes/EndingScene3.unity";
    private const string ArtFolder = "Assets/Art/Ending3";
    private const string BoilerPath = "Assets/Scenes/BoilerRoom.unity";
    private const string GaragePath = "Assets/Scenes/Garage.unity";
    private const string LivingPath = "Assets/Scenes/LivingRoom.unity";
    private const int FeedW = 512, FeedH = 384;

    private enum Shot { Corner, Stairs, Porch }

    private struct Feed
    {
        public string scene, label;
        public Shot shot;
        public float angle;   // for corners: which way from the player the camera sits
        public Feed(string scene, string label, Shot shot, float angle = 0f) { this.scene = scene; this.label = label; this.shot = shot; this.angle = angle; }
    }

    private static readonly Feed[] Feeds =
    {
        new Feed(BoilerPath, "CAM 01  BOILER RM", Shot.Corner, 45f),
        new Feed(GaragePath, "CAM 02  GARAGE", Shot.Corner, 30f),
        new Feed(LivingPath, "CAM 03  LIVING RM", Shot.Corner, 40f),
        new Feed(LivingPath, "CAM 04  BSMT STAIRS", Shot.Stairs),
        new Feed(BoilerPath, "CAM 05  BOILER RM", Shot.Corner, 225f),
        new Feed(LivingPath, "CAM 06  KITCHEN", Shot.Corner, 220f),
        new Feed(GaragePath, "CAM 07  GARAGE", Shot.Corner, 210f),
        new Feed(LivingPath, "CAM 08  FRONT PORCH", Shot.Porch),
        new Feed(LivingPath, "CAM 09  LIVING RM", Shot.Corner, 130f),
    };
    private static readonly string[] DeadFeeds = { "CAM 10  ATTIC", "CAM 11  BEDROOM 2", "CAM 12  ----" };
    // Where each feed goes on the 4 x 3 wall (row-major from the top left); -1..-3 = dead channels.
    private static readonly int[] Layout = { 0, 1, -1, 2, 3, 4, 5, -2, 6, -3, 7, 8 };

    static VigilEndingScene3Setup()
    {
        string flag = "Vigil.EndingScene3.v4." + Application.dataPath.GetHashCode();
        if (EditorPrefs.GetBool(flag, false))
            return;
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;
            EditorPrefs.SetBool(flag, true);
            Build();
        };
    }

    [MenuItem("Vigil/Build Ending Scene 3")]
    private static void Run()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Vigil setup", "Stop Play mode first.", "OK");
            return;
        }
        Build();
    }

    private static void Build()
    {
        EnsureFolder(ArtFolder);
        Scene previousActive = SceneManager.GetActiveScene();
        var textures = new Texture2D[Feeds.Length];
        try
        {
            foreach (string path in Feeds.Select(f => f.scene).Distinct())
                CaptureScene(path, textures);
        }
        finally
        {
            if (previousActive.IsValid() && previousActive.isLoaded)
                SceneManager.SetActiveScene(previousActive);
        }
        BuildScene(textures);
        AddToBuild();
        if (previousActive.IsValid() && previousActive.isLoaded)
            SceneManager.SetActiveScene(previousActive);
        Debug.Log($"Ending scene 3 built ({textures.Count(t => t != null)} camera feeds) and saved to {ScenePath}.");
    }

    // ------------------------------------------------------------------ camera feeds

    private static void CaptureScene(string path, Texture2D[] textures)
    {
        Scene scene = SceneManager.GetSceneByPath(path);
        bool openedHere = !scene.IsValid() || !scene.isLoaded;
        if (openedHere)
        {
            if (!System.IO.File.Exists(path))
                return;
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        // Hide every other open scene so only this room renders and gets hit by raycasts.
        var hidden = new List<GameObject>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene s = SceneManager.GetSceneAt(i);
            if (s == scene || !s.isLoaded)
                continue;
            foreach (GameObject root in s.GetRootGameObjects())
                if (root.activeSelf)
                {
                    root.SetActive(false);
                    hidden.Add(root);
                }
        }
        SceneManager.SetActiveScene(scene);   // its fog and ambient light
        Physics.SyncTransforms();

        try
        {
            PlayerController player = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlayerController>(true)).FirstOrDefault();
            for (int i = 0; i < Feeds.Length; i++)
            {
                if (Feeds[i].scene != path)
                    continue;
                if (!Pose(scene, Feeds[i], player, out Vector3 pos, out Quaternion rot))
                {
                    Debug.LogWarning($"Ending 3: couldn't place {Feeds[i].label}.");
                    continue;
                }
                textures[i] = Capture(scene, pos, rot, $"Feed {i + 1:00}");
            }
        }
        finally
        {
            foreach (GameObject go in hidden)
                if (go != null)
                    go.SetActive(true);
            if (openedHere)
                EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static bool Pose(Scene scene, Feed feed, PlayerController player, out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero;
        rot = Quaternion.identity;
        switch (feed.shot)
        {
            case Shot.Stairs:
            {
                Transform origin = FindDeep(scene, "Origin");   // VigilLinkBasementStairs marks the top of the stairs
                if (origin == null)
                    return false;
                Vector3 down = origin.forward;
                pos = origin.position - down * 0.1f + Vector3.up * 2.35f;
                rot = Quaternion.LookRotation(down * 2.2f + Vector3.down * 1.9f, Vector3.up);
                return true;
            }
            case Shot.Porch:
            {
                Transform door = FindDeep(scene, "Front door (locked)");
                if (door == null)
                    return false;
                Vector3 c = door.GetComponentsInChildren<Renderer>().Aggregate(new Bounds(door.position, Vector3.zero), (b, r) => { b.Encapsulate(r.bounds); return b; }).center;
                Vector3 outward = Vector3.back;   // the Living Room's front wall faces -Z
                pos = new Vector3(c.x + 1.3f, 2.6f, c.z) + outward * 2.2f;
                rot = Quaternion.LookRotation(new Vector3(c.x, 0.9f, c.z) - pos, Vector3.up);
                return true;
            }
            default:
            {
                if (player == null)
                    return false;
                Vector3 p = player.transform.position;
                float floor = Hit(scene, p + Vector3.up * 0.2f, Vector3.down, 10f, out RaycastHit fh) ? fh.point.y : p.y - 0.9f;
                Vector3 eye = new Vector3(p.x, floor + 1.2f, p.z);
                Vector3 dir = Quaternion.Euler(0f, feed.angle, 0f) * Vector3.forward;
                float d = Hit(scene, eye, dir, 20f, out RaycastHit wh) ? wh.distance : 5f;
                pos = eye + dir * Mathf.Max(0.5f, d - 0.35f);
                float ceiling = Hit(scene, pos, Vector3.up, 6f, out RaycastHit ch) ? ch.point.y - 0.18f : floor + 2.6f;
                pos.y = Mathf.Min(ceiling, floor + 2.8f);
                // Look back across the room, past where the player stands.
                Vector3 target = new Vector3(p.x - dir.x * 1.5f, floor + 0.7f, p.z - dir.z * 1.5f);
                rot = Quaternion.LookRotation(target - pos, Vector3.up);
                return true;
            }
        }
    }

    private static bool Hit(Scene scene, Vector3 from, Vector3 dir, float max, out RaycastHit best)
    {
        best = default;
        float nearest = float.MaxValue;
        foreach (RaycastHit h in Physics.RaycastAll(from, dir, max, ~0, QueryTriggerInteraction.Ignore))
        {
            if (h.collider.gameObject.scene != scene || h.collider.GetComponentInParent<PlayerController>() != null)
                continue;
            if (h.distance < nearest)
            {
                nearest = h.distance;
                best = h;
            }
        }
        return nearest < float.MaxValue;
    }

    private static Texture2D Capture(Scene scene, Vector3 pos, Quaternion rot, string name)
    {
        GameObject go = new GameObject("Ending 3 feed camera");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.transform.SetPositionAndRotation(pos, rot);
        Camera c = go.AddComponent<Camera>();
        c.fieldOfView = 78f;
        c.nearClipPlane = 0.05f;
        c.farClipPlane = 80f;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = Color.black;
        var rt = new RenderTexture(FeedW, FeedH, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt;
        try
        {
            var request = new RenderPipeline.StandardRequest();
            if (RenderPipeline.SupportsRenderRequest(c, request))
            {
                request.destination = rt;
                RenderPipeline.SubmitRenderRequest(c, request);
            }
            else
            {
                c.Render();
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            var raw = new Texture2D(FeedW, FeedH, TextureFormat.RGB24, false);
            raw.ReadPixels(new Rect(0, 0, FeedW, FeedH), 0, 0);
            raw.Apply();
            RenderTexture.active = previous;

            Texture2D cctv = ToCctv(raw);
            Object.DestroyImmediate(raw);
            string path = $"{ArtFolder}/{name}.png";
            System.IO.File.WriteAllBytes(path, cctv.EncodeToPNG());
            Object.DestroyImmediate(cctv);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        finally
        {
            c.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
    }

    /// <summary>Grainy green-grey night-vision CCTV: brightened to a fixed exposure, desaturated, vignetted.</summary>
    private static Texture2D ToCctv(Texture2D src)
    {
        Color[] px = src.GetPixels();
        float mean = 0f;
        foreach (Color p in px)
            mean += p.r * 0.3f + p.g * 0.59f + p.b * 0.11f;
        mean /= px.Length;
        float gain = Mathf.Clamp(0.32f / Mathf.Max(0.005f, mean), 1f, 9f);
        var rng = new System.Random(src.GetHashCode());
        int w = src.width, h = src.height;
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            int i = y * w + x;
            Color p = px[i];
            float l = (p.r * 0.3f + p.g * 0.59f + p.b * 0.11f) * gain;
            l = Mathf.Pow(Mathf.Clamp01(l), 0.85f);
            float u = x / (float)w - 0.5f, v = y / (float)h - 0.5f;
            l *= Mathf.Clamp01(1.15f - (u * u + v * v) * 1.6f);        // vignette
            l += ((float)rng.NextDouble() - 0.5f) * 0.07f;               // baked grain
            l = Mathf.Clamp01(l);
            px[i] = new Color(l * 0.82f, l, l * 0.86f);
        }
        var dst = new Texture2D(w, h, TextureFormat.RGB24, false);
        dst.SetPixels(px);
        dst.Apply();
        return dst;
    }

    // ------------------------------------------------------------------ the scene

    private static void BuildScene(Texture2D[] feeds)
    {
        Scene scene;
        bool exists = System.IO.File.Exists(ScenePath);
        Scene loaded = SceneManager.GetSceneByPath(ScenePath);
        bool openedHere = !(loaded.IsValid() && loaded.isLoaded);
        if (!openedHere)
            scene = loaded;
        else if (exists)
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
        else
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        SceneManager.SetActiveScene(scene);
        foreach (GameObject root in scene.GetRootGameObjects())
            Object.DestroyImmediate(root);

        // Pitch black: the screens are the only light. Each throws a shaft of light and a soft spot into the dark,
        // and black fog eats whatever they don't reach.
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Color.black;
        RenderSettings.fogDensity = 0.12f;   // the screens dim a little from the doorway and sharpen as the camera creeps in
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;

        Material body = Lit("TV plastic", new Color(0.025f, 0.025f, 0.025f), 0.35f);
        Material bezel = Lit("TV bezel", new Color(0.01f, 0.01f, 0.01f), 0.5f);
        Material room = Unlit("Void (black)", Color.black, null);   // unlit pure black: no wall, floor or corner ever shows
        Material shelf = room;
        Material staticMat = StaticMaterial();
        Material dead = Unlit("Feed dead", Color.black, null);
        Material beamMat = BeamMaterial();
        Mesh beamMesh = BeamMesh(new Vector2(0.74f, 0.555f), 2.0f, 1.7f);

        // Room.
        Transform env = new GameObject("Room").transform;
        Box(env, "Floor", new Vector3(0f, -0.05f, 2f), new Vector3(10f, 0.1f, 10f), room);
        Box(env, "Back wall", new Vector3(0f, 2f, 4.6f), new Vector3(10f, 4f, 0.1f), room);
        Box(env, "Ceiling", new Vector3(0f, 3.2f, 2f), new Vector3(10f, 0.1f, 10f), room);

        // The wall of TVs, a little uneven, like they were stacked by hand.
        Transform wall = new GameObject("Monitor wall").transform;
        var rng = new System.Random(1114);
        var monitors = new List<EndingCutscene3.Monitor>();
        const int cols = 4, rows = 3;
        for (int r = 0; r < rows; r++)
        {
            float y = 0.5f + (rows - 1 - r) * 0.8f;
            Box(wall, $"Shelf {r + 1}", new Vector3(0f, y - 0.34f, 4.05f), new Vector3(4.3f, 0.04f, 0.8f), shelf);
            for (int c = 0; c < cols; c++)
            {
                int slot = r * cols + c;
                int feedIndex = Layout[slot];
                float jitter(float s) => ((float)rng.NextDouble() * 2f - 1f) * s;
                Transform tv = new GameObject($"TV {slot + 1}").transform;
                tv.SetParent(wall, false);
                // Set down by hand: a little off-line, turned and leaning, never quite square.
                tv.localPosition = new Vector3((c - 1.5f) * 1.04f + jitter(0.07f), y + jitter(0.015f), 4f + jitter(0.11f));
                tv.localRotation = Quaternion.Euler(jitter(2.5f), jitter(8f), jitter(2.5f));
                float scale = 0.92f + (float)rng.NextDouble() * 0.12f;
                tv.localScale = Vector3.one * scale;

                Box(tv, "Body", new Vector3(0f, 0f, 0.28f), new Vector3(0.92f, 0.66f, 0.62f), body);
                Box(tv, "Bezel", new Vector3(0f, 0f, -0.035f), new Vector3(0.9f, 0.64f, 0.02f), bezel);

                bool deadFeed = feedIndex < 0 || feeds[feedIndex] == null;
                string label = feedIndex < 0 ? DeadFeeds[-feedIndex - 1] : Feeds[feedIndex].label;
                Material picture = deadFeed ? dead : Unlit($"Feed {feedIndex + 1:00}", Color.white, feeds[feedIndex]);
                Renderer screen = Quad(tv, "Screen", new Vector3(0f, 0.01f, -0.05f), new Vector2(0.74f, 0.555f), picture);
                Renderer overlay = Quad(tv, "Static", new Vector3(0f, 0.01f, -0.052f), new Vector2(0.74f, 0.555f), staticMat);
                TMP_Text name = Text(tv, "Label", label, new Vector3(-0.355f, 0.255f, -0.054f), TextAlignmentOptions.TopLeft);
                TMP_Text stamp = Text(tv, "Stamp", "", new Vector3(-0.355f, -0.235f, -0.054f), TextAlignmentOptions.BottomLeft);

                // The shaft of light off the screen, and a soft spot that actually lights what's in front.
                GameObject beam = new GameObject("Light beam");
                beam.transform.SetParent(tv, false);
                beam.transform.localPosition = new Vector3(0f, 0.01f, -0.055f);
                beam.AddComponent<MeshFilter>().sharedMesh = beamMesh;
                MeshRenderer beamR = beam.AddComponent<MeshRenderer>();
                beamR.sharedMaterial = beamMat;
                beamR.shadowCastingMode = ShadowCastingMode.Off;
                beamR.receiveShadows = false;

                GameObject lightGo = new GameObject("Screen light");
                lightGo.transform.SetParent(tv, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.01f, -0.08f);
                lightGo.transform.localRotation = Quaternion.LookRotation(Vector3.back);
                Light spot = lightGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = new Color(0.7f, 0.86f, 0.76f);
                spot.spotAngle = 60f;
                spot.innerSpotAngle = 25f;
                spot.range = 1.4f;   // only grazes its own TV and its neighbours; never reaches a wall
                spot.intensity = deadFeed ? 0.1f : 0.25f;
                spot.shadows = LightShadows.None;

                monitors.Add(new EndingCutscene3.Monitor
                {
                    screen = screen, overlay = overlay, label = name, stamp = stamp,
                    camName = label, deadFeed = deadFeed, beam = beamR, light = spot,
                });
            }
        }


        // Camera.
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.05f;
        camGo.AddComponent<AudioListener>();
        Transform start = new GameObject("Camera start").transform;
        start.SetPositionAndRotation(new Vector3(0.15f, 1.3f, -1.6f), Quaternion.Euler(2f, -1.5f, 0f));
        Transform end = new GameObject("Camera end").transform;
        end.SetPositionAndRotation(new Vector3(-0.05f, 1.32f, 1.1f), Quaternion.Euler(1f, 1f, -0.6f));
        camGo.transform.SetPositionAndRotation(start.position, start.rotation);

        // Director.
        GameObject director = new GameObject("Ending 3");
        EndingCutscene3 cut = director.AddComponent<EndingCutscene3>();
        cut.monitors = monitors.ToArray();
        cut.staticMaterial = staticMat;
        cut.cameraStart = start;
        cut.cameraEnd = end;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        if (openedHere)
            EditorSceneManager.CloseScene(scene, true);
    }

    private static void AddToBuild()
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == ScenePath))
            return;
        int after = scenes.FindIndex(s => s.path == "Assets/Scenes/EndingScene2.unity");
        if (after < 0)
            after = scenes.FindIndex(s => s.path == "Assets/Scenes/EndingScene1.unity");
        scenes.Insert(after >= 0 ? after + 1 : scenes.Count, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ------------------------------------------------------------------ helpers

    private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    private static Renderer Quad(Transform parent, string name, Vector3 localPos, Vector2 size, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(size.x, size.y, 1f);
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return r;
    }

    private static TMP_Text Text(Transform parent, string name, string value, Vector3 localPos, TextAlignmentOptions align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.rectTransform.pivot = align == TextAlignmentOptions.TopLeft ? new Vector2(0f, 1f) : new Vector2(0f, 0f);
        t.rectTransform.sizeDelta = new Vector2(0.72f, 0.12f);
        t.text = value;
        t.fontSize = 0.38f;
        t.alignment = align;
        t.color = new Color(0.9f, 0.95f, 0.9f, 0.85f);
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static Material Lit(string name, Color color, float smoothness)
    {
        Material m = LoadOrCreate(name, "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Unlit(string name, Color color, Texture tex)
    {
        Material m = LoadOrCreate(name, "Universal Render Pipeline/Unlit");
        m.SetColor("_BaseColor", color);
        m.SetTexture("_BaseMap", tex);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material StaticMaterial()
    {
        Material m = LoadOrCreate("Screen static", "Universal Render Pipeline/Unlit");
        m.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.2f));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Soft additive light: strongest where it leaves the screen, fading out to nothing; double-sided.</summary>
    private static Material BeamMaterial()
    {
        Material m = LoadOrCreate("Screen beam", "Universal Render Pipeline/Unlit");
        m.SetTexture("_BaseMap", BeamTexture());
        m.SetColor("_BaseColor", new Color(0.55f, 0.68f, 0.6f, 0.05f));
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);   // additive
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
        m.doubleSidedGI = true;
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent + 10;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Alpha falls off along the beam (v) and softens toward each side's edges (u).</summary>
    private static Texture2D BeamTexture()
    {
        string path = $"{ArtFolder}/Screen beam.png";
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
            // A haze, not a cone: eases in off the glass, dies away well before the far end, no hard edge anywhere.
            float along = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v / 0.12f)) * Mathf.Pow(1f - v, 2.6f);
            float edge = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 2.2f);
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, along * edge));
        }
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>
    /// An open, four-sided frustum from the screen rectangle (z 0) out toward the viewer (-Z), `spread` times bigger
    /// at `length` meters. v runs 0 at the screen to 1 at the far end, u across each side.
    /// </summary>
    private static Mesh BeamMesh(Vector2 screen, float spread, float length)
    {
        string path = $"{ArtFolder}/Screen beam.asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = "Screen beam" };
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        float hx = screen.x * 0.5f, hy = screen.y * 0.5f;
        Vector3[] near = { new Vector3(-hx, -hy, 0f), new Vector3(hx, -hy, 0f), new Vector3(hx, hy, 0f), new Vector3(-hx, hy, 0f) };
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = near[i], b = near[(i + 1) % 4];
            Vector3 fa = new Vector3(a.x * spread, a.y * spread, -length), fb = new Vector3(b.x * spread, b.y * spread, -length);
            int s = verts.Count;
            verts.AddRange(new[] { a, b, fb, fa });
            uvs.AddRange(new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) });
            tris.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
        }
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    private static Material LoadOrCreate(string name, string shader)
    {
        string path = $"{ArtFolder}/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    private static Transform FindDeep(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name)
                    return t;
        return null;
    }

    private static void EnsureFolder(string folder)
    {
        string[] parts = folder.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
