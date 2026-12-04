using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The VentScene, between the Boiler Room and the Garage. Whichever vent the player crawled into, Continue()
/// carries them on to the other room and puts them at that room's vent (RoomTravel.GoVia / TakeOnward).
/// Until the vent level is built it shows a placeholder screen: Enter keeps crawling.
/// When you build the real crawl, turn off Show Placeholder and call Continue() from the end of it
/// (e.g. a trigger's UnityEvent).
/// </summary>
public class VentPassage : MonoBehaviour
{
    [Tooltip("Where to go if the scene was started directly (not by crawling into a vent).")]
    [SerializeField] private string fallbackScene = "Garage";
    [SerializeField] private string fallbackArrival = "GarageVent";
    [SerializeField, Min(0f)] private float fadeDuration = 0.8f;

    [Header("Placeholder")]
    [SerializeField] private bool showPlaceholder = true;
    [SerializeField] private string title = "The Vent";
    [SerializeField, TextArea(2, 5)] private string message =
        "You squeeze into the vent and crawl through the dark, dust and cold metal under your hands...\n" +
        "<size=70%>(Placeholder: the vent level goes here.)</size>";

    private string destination;
    private string arrival;
    private bool leaving;

    private void Awake()
    {
        if (!RoomTravel.TakeOnward(out destination, out arrival))
        {
            destination = fallbackScene;
            arrival = fallbackArrival;
        }
    }

    private void Start()
    {
        if (showPlaceholder)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            BuildUi();
        }
    }

    private void Update()
    {
        if (!showPlaceholder || leaving)
            return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame
            || keyboard.spaceKey.wasPressedThisFrame))
            Continue();
    }

    /// <summary>Fade out and come out of the vent in the room the player was heading to.</summary>
    public void Continue()
    {
        if (leaving)
            return;
        leaving = true;
        RoomTravel.SetArrival(arrival);
        ScreenFader.FadeAndLoad(destination, fadeDuration);
    }

    private void BuildUi()
    {
        GameObject canvasObject = new GameObject("VentCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = (RectTransform)canvasObject.transform;
        string where = destination == "BoilerRoom" ? "the boiler room" : destination == "Garage" ? "the garage" : destination;
        CreateText(root, title, 64f, FontStyles.Bold, new Vector2(0.1f, 0.55f), new Vector2(0.9f, 0.75f), 1f);
        CreateText(root, message, 32f, FontStyles.Normal, new Vector2(0.15f, 0.3f), new Vector2(0.85f, 0.55f), 0.85f);
        CreateText(root, $"Press Enter to keep crawling toward {where}", 22f, FontStyles.Normal,
            new Vector2(0.1f, 0.05f), new Vector2(0.9f, 0.12f), 0.45f);
    }

    private static void CreateText(RectTransform parent, string text, float size, FontStyles style,
        Vector2 anchorMin, Vector2 anchorMax, float alpha)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = new Color(1f, 1f, 1f, alpha);
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;
    }
}
