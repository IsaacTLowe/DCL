using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>Builds the runtime menu screens (pause, controls): a dimmed full-screen canvas, buttons and text.</summary>
public static class MenuUI
{
    /// <summary>A full-screen overlay canvas, dimmed gray, under parent. Starts active.</summary>
    public static GameObject CreateOverlay(Transform parent, string name, int sortingOrder)
    {
        GameObject canvasObject = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(parent, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
        dim.transform.SetParent(canvasObject.transform, false);
        Stretch((RectTransform)dim.transform);
        dim.GetComponent<Image>().color = new Color(0.12f, 0.12f, 0.12f, 0.65f);
        return canvasObject;
    }

    public static GameObject CreateButton(Transform parent, string label, float y, UnityAction onClick)
    {
        GameObject buttonObject = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        Place((RectTransform)buttonObject.transform, y, new Vector2(320f, 76f));

        Image background = buttonObject.GetComponent<Image>();
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0f, 0f, 0f, 0.6f);
        colors.highlightedColor = colors.selectedColor = new Color(0.3f, 0.3f, 0.3f, 0.85f);
        colors.pressedColor = new Color(0.45f, 0.45f, 0.45f, 0.95f);
        button.colors = colors;
        button.onClick.AddListener(onClick);

        Stretch(CreateLabel(buttonObject.transform, label, 38f).rectTransform);
        return buttonObject;
    }

    public static TextMeshProUGUI CreateLabel(Transform parent, string value, float size)
    {
        GameObject textObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>Centered horizontally, y above (or below, if negative) the middle of the screen.</summary>
    public static void Place(RectTransform rect, float y, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
