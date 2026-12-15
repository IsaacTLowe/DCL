using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// The Controls screen: the main controls and a Back button. The main menu's Controls button and the pause menu call Show.
/// </summary>
public class ControlsPanel : MonoBehaviour
{
    private const string ControlsText =
        "<b>Move</b><pos=45%>W  A  S  D\n" +
        "<b>Look</b><pos=45%>Mouse\n" +
        "<b>Interact</b><pos=45%>Left click\n" +
        "<b>Pause</b><pos=45%>Esc  or  P";

    public bool IsOpen => canvasObject != null && canvasObject.activeSelf;

    private GameObject canvasObject;
    private GameObject backButton;
    private GameObject selectedBefore;

    public void Show()
    {
        if (canvasObject == null)
            Build();
        canvasObject.SetActive(true);

        if (EventSystem.current == null)
            return;
        selectedBefore = EventSystem.current.currentSelectedGameObject;
        EventSystem.current.SetSelectedGameObject(backButton);   // Enter / arrow keys work too
    }

    public void Hide()
    {
        if (!IsOpen)
            return;
        canvasObject.SetActive(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(selectedBefore);
    }

    // Down the left side, clear of the pause menu and main menu buttons in the middle and the title at the top.
    private void Build()
    {
        canvasObject = MenuUI.CreateOverlay(transform, "ControlsCanvas", 960);   // above the pause menu (950)

        TMPro.TextMeshProUGUI title = MenuUI.CreateLabel(canvasObject.transform, "<b>Controls</b>", 64f);
        title.alignment = TMPro.TextAlignmentOptions.Left;
        PlaceLeft(title.rectTransform, 60f, new Vector2(600f, 90f));

        TMPro.TextMeshProUGUI list = MenuUI.CreateLabel(canvasObject.transform, ControlsText, 38f);
        list.alignment = TMPro.TextAlignmentOptions.TopLeft;
        list.lineSpacing = 30f;
        PlaceLeft(list.rectTransform, -130f, new Vector2(560f, 260f));

        backButton = MenuUI.CreateButton(canvasObject.transform, "Back", 0f, Hide);
        PlaceLeft((RectTransform)backButton.transform, -320f, new Vector2(320f, 76f));
    }

    private static void PlaceLeft(RectTransform rect, float y, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = new Vector2(140f, y);
        rect.sizeDelta = size;
    }
}
