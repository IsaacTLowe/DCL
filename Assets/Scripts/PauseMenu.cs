using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Esc or P while exploring pauses the game behind a gray overlay with Resume, Controls and Quit (back to the main menu).
/// Esc, P or Resume carries on. P is there because Esc also leaves fullscreen in the browser. Runtime-created and kept across scenes, like InventoryUI.
/// </summary>
public class PauseMenu : MonoBehaviour
{
    private const string MainMenuScene = "MainMenu";

    public static bool IsPaused { get; private set; }

    private static PauseMenu instance;

    private GameObject canvasObject;
    private GameObject resumeButton;
    private GameObject quitPrompt;
    private ControlsPanel controls;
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
        Keyboard keyboard = Keyboard.current;
        bool pressed = keyboard != null && (keyboard.escapeKey.wasPressedThisFrame || keyboard.pKey.wasPressedThisFrame);
        if (!pressed)
            return;
        if (!IsPaused)
        {
            if (couldPauseLastFrame)
                Pause();
        }
        else if (controls.IsOpen)
        {
            controls.Hide();
        }
        else
        {
            Resume();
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
        controls.Hide();
    }

    private void BuildIfNeeded()
    {
        if (canvasObject != null)
            return;

        // Above the inventory (350), inspect view (500) and intro (900), under the scene fader (1000).
        canvasObject = MenuUI.CreateOverlay(transform, "PauseCanvas", 950);
        controls = gameObject.AddComponent<ControlsPanel>();

        resumeButton = MenuUI.CreateButton(canvasObject.transform, "Resume", 100f, Resume);
        MenuUI.CreateButton(canvasObject.transform, "Controls", 0f, controls.Show);
        MenuUI.CreateButton(canvasObject.transform, "Quit", -100f, Quit);

        // Under the Quit button, shown after the first click.
        quitPrompt = MenuUI.CreateLabel(canvasObject.transform, "Are you sure?\n<size=75%>(click Quit again to confirm)</size>", 30f).gameObject;
        MenuUI.Place((RectTransform)quitPrompt.transform, -185f, new Vector2(500f, 90f));
        quitPrompt.SetActive(false);
    }
}
