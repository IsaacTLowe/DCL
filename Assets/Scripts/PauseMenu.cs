using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Esc while exploring pauses the game behind a gray overlay with Resume and Quit (back to the main menu).
/// Esc or Resume carries on. Runtime-created and kept across scenes, like InventoryUI.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    private const string MainMenuScene = "MainMenu";

    public static bool IsPaused { get; private set; }

    private static PauseMenu instance;

    private GameObject canvasObject;
    private GameObject resumeButton;
    private GameObject quitPrompt;
    private PlayerController player;
    private float timeScaleBefore = 1f;
    // Esc also closes the inspect view, inventory, keypad and puzzles; only pause if none of them was open last frame.
    private bool couldPauseLastFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateAtRuntime()
    {
        if (instance != null)
            return;
        GameObject pauseObject = new GameObject("PauseMenu");
        instance = pauseObject.AddComponent<PauseMenu>();
        DontDestroyOnLoad(pauseObject);
    }

    private void Awake()
    {
        player = FindAnyObjectByType<PlayerController>();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    // A scene fade can still finish while paused (it runs on unscaled time): never carry the pause into the next room.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IsPaused)
            Unpause();
        player = FindAnyObjectByType<PlayerController>();
    }

    private void Update()
    {
        bool escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        if (IsPaused)
        {
            if (escape)
                Resume();
        }
        else if (escape && couldPauseLastFrame)
        {
            Pause();
        }
    }

    private void LateUpdate()
    {
        couldPauseLastFrame = !IsPaused && player != null && player.isActiveAndEnabled
            && !ItemInspector.IsOpen && !LetterPuzzle.IsFocused && !InventoryUI.IsOpen
            && LockboxKeypadController.Active == null;
    }

    private void Pause()
    {
        BuildIfNeeded();
        ItemInspector.EnsureEventSystem();

        IsPaused = true;
        player.enabled = false;
        timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        canvasObject.SetActive(true);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(resumeButton);   // Enter / arrow keys work too
    }

    private void Resume()
    {
        Unpause();
        if (player != null)
            player.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // First click asks "Are you sure?", the second one quits.
    private void Quit()
    {
        if (!quitPrompt.activeSelf)
        {
            quitPrompt.SetActive(true);
            return;
        }
        Unpause();
        ScreenFader.FadeAndLoad(MainMenuScene);
    }

    private void Unpause()
    {
        IsPaused = false;
        Time.timeScale = timeScaleBefore;
        AudioListener.pause = false;
        canvasObject.SetActive(false);
        quitPrompt.SetActive(false);
    }

    private void BuildIfNeeded()
    {
        if (canvasObject != null)
            return;

        canvasObject = new GameObject("PauseCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 950;   // above the inventory (350), inspect view (500) and intro (900), under the scene fader (1000)

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(canvasObject.transform, false);
        RectTransform dimRect = (RectTransform)dim.transform;
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;
        dim.GetComponent<Image>().color = new Color(0.12f, 0.12f, 0.12f, 0.65f);

        resumeButton = CreateButton("Resume", 50f, Resume);
        GameObject quitButton = CreateButton("Quit", -50f, Quit);

        // Under the Quit button, shown after the first click.
        quitPrompt = CreateLabel(canvasObject.transform, "Are you sure?", 30f).gameObject;
        RectTransform promptRect = (RectTransform)quitPrompt.transform;
        promptRect.anchorMin = promptRect.anchorMax = new Vector2(0.5f, 0.5f);
        promptRect.anchoredPosition = ((RectTransform)quitButton.transform).anchoredPosition + new Vector2(0f, -70f);
        promptRect.sizeDelta = new Vector2(400f, 50f);
        quitPrompt.SetActive(false);
    }

    private GameObject CreateButton(string label, float y, UnityEngine.Events.UnityAction onClick)
    {
        GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(canvasObject.transform, false);
        RectTransform rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = new Vector2(320f, 76f);

        Image background = buttonObject.GetComponent<Image>();
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0f, 0f, 0f, 0.6f);
        colors.highlightedColor = colors.selectedColor = new Color(0.3f, 0.3f, 0.3f, 0.85f);
        colors.pressedColor = new Color(0.45f, 0.45f, 0.45f, 0.95f);
        button.colors = colors;
        button.onClick.AddListener(onClick);

        CreateLabel(rect, label, 38f);
        return buttonObject;
    }

    private static TextMeshProUGUI CreateLabel(Transform parent, string value, float size)
    {
        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform textRect = (RectTransform)textObject.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }
}
