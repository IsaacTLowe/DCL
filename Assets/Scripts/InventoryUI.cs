using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Runtime-created inventory bar. Tab toggles the bar while the player is exploring; Tab or Esc closes it.
/// 1-6 or the scroll wheel pick the selected item (open or not); the bar pops up briefly when it changes.
/// Each slot shows the name of an item in PlayerInventory (for now just text, no icons).
/// </summary>
public class InventoryUI : MonoBehaviour
{
    public static bool IsOpen => instance != null && instance.isOpen;

    private const int SlotCount = 6;
    private const float PopupSeconds = 2f;
    private static readonly Color SlotColor = new Color(1f, 1f, 1f, 0.08f);
    private static readonly Color SelectedSlotColor = new Color(1f, 0.85f, 0.4f, 0.3f);
    private static readonly Color OutlineColor = new Color(1f, 1f, 1f, 0.45f);
    private static readonly Color SelectedOutlineColor = new Color(1f, 0.85f, 0.4f, 1f);

    private static InventoryUI instance;

    private GameObject inventoryCanvas;
    private readonly TMP_Text[] slotLabels = new TMP_Text[SlotCount];
    private readonly Image[] slotImages = new Image[SlotCount];
    private readonly Outline[] slotOutlines = new Outline[SlotCount];
    private float popupHideTime;
    private PlayerController playerController;
    private bool playerControllerWasEnabled;
    private bool isOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void CreateAtRuntime()
    {
        if (instance != null)
            return;

        GameObject inventoryObject = new GameObject("InventoryUI");
        instance = inventoryObject.AddComponent<InventoryUI>();
        DontDestroyOnLoad(inventoryObject);
    }

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        PlayerInventory.Changed += Refresh;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            PlayerInventory.Changed -= Refresh;
            instance = null;
        }
    }

    // Pickups and selection changes both land here, so either one pops the bar up.
    private void Refresh()
    {
        BuildIfNeeded();

        for (int index = 0; index < SlotCount; index++)
        {
            bool filled = index < PlayerInventory.Items.Count;
            bool selected = filled && index == PlayerInventory.SelectedIndex;
            slotLabels[index].text = filled ? PlayerInventory.Items[index].DisplayName : "";
            slotImages[index].color = selected ? SelectedSlotColor : SlotColor;
            slotOutlines[index].effectColor = selected ? SelectedOutlineColor : OutlineColor;
            slotOutlines[index].effectDistance = selected ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
        }

        if (!isOpen && PlayerInventory.Items.Count > 0 && PlayerCanAct())
        {
            inventoryCanvas.SetActive(true);
            popupHideTime = Time.unscaledTime + PopupSeconds;
        }
    }

    private bool PlayerCanAct()
    {
        if (playerController == null)
            playerController = FindAnyObjectByType<PlayerController>();
        return playerController != null && playerController.isActiveAndEnabled
            && !ItemInspector.IsOpen && !LetterPuzzle.IsFocused;
    }

    private void HandleSelection(Keyboard keyboard)
    {
        if (!isOpen && !PlayerCanAct())
            return;

        for (int index = 0; index < SlotCount; index++)
        {
            if (keyboard[Key.Digit1 + index].wasPressedThisFrame || keyboard[Key.Numpad1 + index].wasPressedThisFrame)
            {
                PlayerInventory.Select(index);
                return;
            }
        }

        int count = PlayerInventory.Items.Count;
        float scroll = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
        if (scroll == 0f || count == 0)
            return;
        int step = scroll < 0f ? 1 : -1;   // scroll down = next slot
        PlayerInventory.Select((PlayerInventory.SelectedIndex + step + count) % count);
    }

    private void Update()
    {
        // If the scene changed while the bar was open, its player no longer owns the cursor.
        if (isOpen && playerController == null)
        {
            isOpen = false;
            playerControllerWasEnabled = false;
            if (inventoryCanvas != null)
                inventoryCanvas.SetActive(false);
        }

        if (!isOpen && inventoryCanvas != null && inventoryCanvas.activeSelf && Time.unscaledTime >= popupHideTime)
            inventoryCanvas.SetActive(false);

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        HandleSelection(keyboard);

        if (isOpen && (keyboard.tabKey.wasPressedThisFrame || keyboard.escapeKey.wasPressedThisFrame))
            Close();
        else if (!isOpen && keyboard.tabKey.wasPressedThisFrame)
            Open();
    }

    private void Open()
    {
        // Existing inspect and puzzle views already own the mouse and cursor.
        if (ItemInspector.IsOpen || LetterPuzzle.IsFocused)
            return;

        // Unity's destroyed objects compare equal to null, but null-coalescing would
        // retain their managed reference after a room restart.
        if (playerController == null)
            playerController = FindAnyObjectByType<PlayerController>();
        if (playerController == null || !playerController.isActiveAndEnabled)
            return;

        playerControllerWasEnabled = playerController.enabled;
        playerController.enabled = false;

        Refresh();
        inventoryCanvas.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        isOpen = true;
    }

    private void Close()
    {
        isOpen = false;
        inventoryCanvas.SetActive(false);

        if (playerController != null && playerControllerWasEnabled)
            playerController.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void BuildIfNeeded()
    {
        if (inventoryCanvas != null)
            return;

        inventoryCanvas = new GameObject("InventoryCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        inventoryCanvas.transform.SetParent(transform, false);

        Canvas canvas = inventoryCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 350;

        CanvasScaler scaler = inventoryCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject bar = new GameObject("InventoryBar", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(inventoryCanvas.transform, false);

        RectTransform barRect = bar.GetComponent<RectTransform>();
        barRect.anchorMin = barRect.anchorMax = new Vector2(0.5f, 0f);
        barRect.anchoredPosition = new Vector2(0f, 90f);
        barRect.sizeDelta = new Vector2(512f, 94f);

        Image barImage = bar.GetComponent<Image>();
        barImage.color = new Color(0f, 0f, 0f, 0.78f);
        barImage.raycastTarget = false;

        const float slotSize = 72f;
        const float slotSpacing = 8f;
        float firstSlotX = -((SlotCount - 1) * (slotSize + slotSpacing)) * 0.5f;

        for (int index = 0; index < SlotCount; index++)
        {
            GameObject slot = new GameObject($"Slot {index + 1}", typeof(RectTransform), typeof(Image), typeof(Outline));
            slot.transform.SetParent(bar.transform, false);

            RectTransform slotRect = slot.GetComponent<RectTransform>();
            slotRect.anchorMin = slotRect.anchorMax = new Vector2(0.5f, 0.5f);
            slotRect.anchoredPosition = new Vector2(firstSlotX + index * (slotSize + slotSpacing), 0f);
            slotRect.sizeDelta = new Vector2(slotSize, slotSize);

            Image slotImage = slot.GetComponent<Image>();
            slotImage.raycastTarget = false;
            slotImages[index] = slotImage;
            slotOutlines[index] = slot.GetComponent<Outline>();

            GameObject number = new GameObject("Number", typeof(RectTransform), typeof(TextMeshProUGUI));
            number.transform.SetParent(slot.transform, false);
            RectTransform numberRect = number.GetComponent<RectTransform>();
            numberRect.anchorMin = numberRect.anchorMax = numberRect.pivot = new Vector2(0f, 1f);
            numberRect.anchoredPosition = new Vector2(4f, -2f);
            numberRect.sizeDelta = new Vector2(20f, 16f);
            TextMeshProUGUI numberText = number.GetComponent<TextMeshProUGUI>();
            numberText.text = (index + 1).ToString();
            numberText.fontSize = 12f;
            numberText.color = new Color(1f, 1f, 1f, 0.6f);
            numberText.raycastTarget = false;

            GameObject label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(slot.transform, false);
            RectTransform labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(4f, 4f);
            labelRect.offsetMax = new Vector2(-4f, -4f);

            TextMeshProUGUI labelText = label.GetComponent<TextMeshProUGUI>();
            labelText.fontSize = 13f;
            labelText.enableAutoSizing = true;
            labelText.fontSizeMin = 9f;
            labelText.fontSizeMax = 15f;
            labelText.alignment = TextAlignmentOptions.Center;
            labelText.color = Color.white;
            labelText.raycastTarget = false;
            slotLabels[index] = labelText;
        }

        inventoryCanvas.SetActive(false);
    }
}
