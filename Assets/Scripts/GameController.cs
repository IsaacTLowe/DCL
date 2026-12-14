using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// Run timer. One 25-minute countdown shared by every gameplay scene: it carries on from scene to scene
/// and starts fresh when the main menu loads. Scenes without a GameController get one automatically
/// (except the menus and the ending, see NoClockScenes). Win() stops the clock and shows the win message:
/// ExitDoor calls it when the player opens the unlocked exit door.
/// (Optionally, closing the inspect view on a Win Item can also win; leave Win Item empty to turn that off.)
/// At zero, shows a message and ends the run on the final score screen. It builds its own UI.
/// The result (LastRunWon, LastRunTimeLeft) is kept for the final score screen.
/// </summary>
public class GameController : MonoBehaviour
{
    private const float RunSeconds = 25f * 60f;
    private const string FirstRoom = "BoilerRoom";
    private const string FinalScoreScene = "FinalScore";
    private static readonly string[] NoClockScenes = { "MainMenu", "EndingScene1", "EndingScene2", "EndingScene3", "FinalScore", "Credits" };

    // Time left in the current run, carried across scene loads. Negative = the next clock starts a new run.
    private static float runRemaining = -1f;

    public static bool LastRunWon { get; private set; }
    public static float LastRunTimeLeft { get; private set; }

    [Header("Timer")]
    [Tooltip("Below this many seconds the clock turns red.")]
    [SerializeField, Min(0f)] private float warningTime = 60f;
    [Header("Win condition")]
    [Tooltip("Optional. Inspecting this item and closing the view (Esc / X) also wins. Leave empty when the exit door is the win.")]
    [SerializeField] private InspectableItem winItem;
    [Tooltip("Optional. Leave empty and the first LockboxDoor in the scene is used.")]
    [SerializeField] private LockboxDoor lockboxDoor;
    [Tooltip("Only count the win if the lockbox door is fully open, so the book can't be reached some other way.")]
    [SerializeField] private bool requireDoorOpen = true;

    [Header("Win")]
    [Tooltip("{0} is replaced with the time left, e.g. 0:23.")]
    [SerializeField] private string winMessage = "You escaped!\n<size=50%>{0} left</size>";
    [Tooltip("How long the win message stays up. 0 = stays until the scene changes.")]
    [SerializeField, Min(0f)] private float winMessageDuration = 4f;
    [SerializeField] private Color winColor = new Color(1f, 0.8f, 0.3f, 1f);

    [Header("Out of time")]
    [SerializeField] private string timeUpMessage = "Out of time";
    [Tooltip("How long the out-of-time message shows before the final score screen.")]
    [SerializeField, FormerlySerializedAs("restartDelay"), Min(0f)] private float endDelay = 3f;
    [Tooltip("Off: only fire onTimeUp, e.g. to play a scare instead of ending the run.")]
    [SerializeField, FormerlySerializedAs("restartOnTimeUp")] private bool endRunOnTimeUp = true;

    [Header("Look")]
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.9f);
    [SerializeField] private Color warningColor = new Color(0.9f, 0.15f, 0.1f, 1f);

    [Header("Events")]
    public UnityEvent onWin;
    public UnityEvent onTimeUp;
    public UnityEvent onStopped;

    public float TimeRemaining { get; private set; }
    public bool IsRunning { get; private set; }

    private TMP_Text clockText;
    private TMP_Text messageText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        runRemaining = -1f;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single)
            return;
        if (scene.buildIndex == 0)
        {
            runRemaining = -1f;
            RoomTravel.Reset();
        }
        if (System.Array.IndexOf(NoClockScenes, scene.name) >= 0)
            return;
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.GetComponentInChildren<GameController>(true) != null)
                return;
        GameObject clock = new GameObject("Game Controller");
        SceneManager.MoveGameObjectToScene(clock, scene);
        clock.AddComponent<GameController>();
    }

    private void Start()
    {
        BuildUi();

        if (lockboxDoor == null)
            lockboxDoor = FindAnyObjectByType<LockboxDoor>();

        if (winItem != null)
            winItem.onInspectClosed.AddListener(OnWinItemClosed);

        if (runRemaining < 0f && SceneManager.GetActiveScene().name == FirstRoom)
            IntroSequence.Play();

        TimeRemaining = runRemaining >= 0f ? runRemaining : RunSeconds;
        IsRunning = true;
        RefreshClock();
    }

    private void OnDestroy()
    {
        if (winItem != null)
            winItem.onInspectClosed.RemoveListener(OnWinItemClosed);
    }

    /// <summary>Runs when the player closes the inspect view on the win item.</summary>
    private void OnWinItemClosed()
    {
        if (requireDoorOpen && lockboxDoor != null && !lockboxDoor.IsFullyOpen)
            return;

        Win();
    }

    private void Update()
    {
        if (!IsRunning)
            return;

        // Scaled time on purpose: the clock keeps ticking while inspecting items, using the
        // keypad, or solving the letter, because none of those pause the game.
        TimeRemaining = Mathf.Max(TimeRemaining - Time.deltaTime, 0f);
        runRemaining = TimeRemaining;
        RefreshClock();

        if (TimeRemaining <= 0f)
            TimeUp();
    }

    /// <summary>Stops the clock and shows the win message. Called by ExitDoor when it opens.</summary>
    public void Win()
    {
        if (!IsRunning)
            return;   // already won, or time already ran out

        Stop();

        messageText.text = string.Format(winMessage, FormatTime(TimeRemaining));
        messageText.color = winColor;
        messageText.gameObject.SetActive(true);
        onWin?.Invoke();

        if (winMessageDuration > 0f)
            StartCoroutine(HideMessageAfter(winMessageDuration));
    }

    private IEnumerator HideMessageAfter(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        messageText.gameObject.SetActive(false);
    }

    /// <summary>Stops the clock where it is and records the run as won, with no message. Call from any UnityEvent.</summary>
    public void Stop()
    {
        if (!IsRunning)
            return;

        IsRunning = false;
        LastRunWon = true;
        LastRunTimeLeft = TimeRemaining;
        clockText.color = normalColor;
        onStopped?.Invoke();
    }

    private void TimeUp()
    {
        IsRunning = false;
        LastRunWon = false;
        LastRunTimeLeft = 0f;
        messageText.text = timeUpMessage;
        messageText.color = warningColor;
        messageText.gameObject.SetActive(true);
        onTimeUp?.Invoke();

        if (endRunOnTimeUp)
            StartCoroutine(EndRunAfterDelay());
    }

    private IEnumerator EndRunAfterDelay()
    {
        yield return new WaitForSecondsRealtime(endDelay);
        ScreenFader.FadeAndLoad(FinalScoreScene);
    }

    private void RefreshClock()
    {
        clockText.text = FormatTime(TimeRemaining);
        clockText.color = TimeRemaining <= warningTime ? warningColor : normalColor;
    }

    /// <summary>m:ss, rounded up so the clock shows 0:01 until the very last moment, not 0:00 for a second.</summary>
    public static string FormatTime(float timeLeft)
    {
        int seconds = Mathf.CeilToInt(timeLeft);
        return $"{seconds / 60}:{seconds % 60:00}";
    }

    // ------------------------------------------------------------------ UI

    private void BuildUi()
    {
        GameObject canvasObject = new GameObject("GameControllerCanvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;   // under the letter hint (400) and ItemInspector (500)

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = (RectTransform)canvasObject.transform;

        // Clock: top-right corner.
        clockText = CreateText("Clock", root, 56f, FontStyles.Bold, TextAlignmentOptions.TopRight);
        RectTransform clockRect = clockText.rectTransform;
        clockRect.anchorMin = clockRect.anchorMax = clockRect.pivot = new Vector2(1f, 1f);
        clockRect.anchoredPosition = new Vector2(-40f, -30f);
        clockRect.sizeDelta = new Vector2(300f, 80f);

        // Time-up message: center of the screen, hidden until needed.
        messageText = CreateText("Message", root, 90f, FontStyles.Bold, TextAlignmentOptions.Center);
        messageText.color = warningColor;
        RectTransform messageRect = messageText.rectTransform;
        messageRect.anchorMin = Vector2.zero;
        messageRect.anchorMax = Vector2.one;
        messageRect.offsetMin = messageRect.offsetMax = Vector2.zero;
        messageText.gameObject.SetActive(false);
    }

    private static TMP_Text CreateText(string name, RectTransform parent, float size, FontStyles style,
        TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = alignment;
        text.raycastTarget = false;   // never blocks clicks
        return text;
    }
}
