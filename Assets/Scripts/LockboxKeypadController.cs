using TMPro;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Opens the lockbox keypad when one of this object's colliders (or a child collider)
/// is clicked, and handles the keypad's display and button events. The display shows one box per
/// digit of the access code, so the player can see how long the code is.
/// </summary>
public class LockboxKeypadController : MonoBehaviour
{
    [Header("Scene references")]
    [SerializeField] private GameObject keypadCanvas;
    [SerializeField] private CanvasGroup keypadCanvasGroup;
    [SerializeField] private TMP_Text codeDisplay;
    [SerializeField] private TMP_Text statusDisplay;

    [Header("Interaction")]
    [SerializeField, Min(0.1f)] private float interactionDistance = 4f;
    [SerializeField] private string accessCode = "1357";
    [Tooltip("Show the typed digits instead of dots. Handy for long codes.")]
    [SerializeField] private bool showDigits = false;

    [Header("Camera focus")]
    [SerializeField, Min(0.1f)] private float cameraFocusDistance = 1.05f;
    [SerializeField, Min(0.05f)] private float cameraFocusDuration = 0.4f;
    [SerializeField, Range(20f, 90f)] private float cameraFocusFieldOfView = 38f;

    [Header("Unlock")]
    [Tooltip("How long ACCESS GRANTED stays on screen before the keypad closes.")]
    [SerializeField, Min(0f)] private float closeDelayAfterUnlock = 0.75f;
    [Tooltip("Runs once when the right code is entered. Hook LockboxDoor.Unlock here.")]
    public UnityEvent onUnlocked;

    [Header("Sound")]
    [Tooltip("Played (2D) for each accepted key press: digits, CLR and ENTER, clicked or typed.")]
    [SerializeField] private AudioClip keyPressSound;
    [SerializeField, Range(0f, 1f)] private float keyPressVolume = 1f;

    public bool IsUnlocked => isUnlocked;

    /// <summary>The keypad that's open right now, or null. Only one keypad can be open at a time.</summary>
    public static LockboxKeypadController Active { get; private set; }

    private Camera playerCamera;
    private PlayerController playerController;
    private bool playerControllerWasEnabled;
    private string enteredCode = string.Empty;
    private bool isOpen;
    private bool isClosing;
    private bool keypadInputEnabled;
    private bool hasStoredCameraPose;
    private bool isUnlocked;
    private Vector3 storedCameraPosition;
    private Quaternion storedCameraRotation;
    private float storedCameraFieldOfView;
    private Coroutine cameraTransition;
    private AudioSource audioSource;
    private TMP_Text[] digitTexts;
    private Outline[] digitOutlines;

    private static readonly Color DigitOutlineColor = new Color(1f, 1f, 1f, 0.35f);
    private static readonly Color NextDigitOutlineColor = new Color(1f, 1f, 1f, 0.95f);

    private void Awake()
    {
        playerCamera = Camera.main;
        playerController = FindAnyObjectByType<PlayerController>();

        if (keypadCanvasGroup == null && keypadCanvas != null)
            keypadCanvasGroup = keypadCanvas.GetComponent<CanvasGroup>();

        SetKeypadInputEnabled(false);
        BuildDigitBoxes();

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f; // 2D: the camera is right up against the keypad
    }

    // Unlocked on an earlier visit to this room: stay unlocked and re-run what unlocking does.
    private void Start()
    {
        if (!RoomTravel.IsRemembered(RoomTravel.KeyFor(this)))
            return;
        isUnlocked = true;
        onUnlocked?.Invoke();
    }

    private void OnDisable()
    {
        if (Active == this)
            Active = null;
    }

    private void Update()
    {
        if (isOpen)
        {
            HandleKeyboardShortcuts();
            return;
        }

        if (isClosing)
            return;

        // Once it's open, clicks on the box belong to the door / items inside, not the keypad.
        if (isUnlocked)
            return;

        // Another keypad, the inspector or the letter puzzle already owns the mouse.
        if (Active != null || ItemInspector.IsOpen || LetterPuzzle.IsFocused || PauseMenu.IsPaused)
            return;

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        TryOpenFromClick();
    }

    /// <summary>Bound to the digit buttons in the keypad Canvas.</summary>
    public void PressDigit(string digit)
    {
        if (!isOpen || !keypadInputEnabled || string.IsNullOrEmpty(digit) || enteredCode.Length >= accessCode.Length)
            return;

        enteredCode += digit[0];
        PlayKeyPress();
        SetStatus("ENTER CODE");
        RefreshCodeDisplay();
    }

    /// <summary>Bound to the CLR button in the keypad Canvas.</summary>
    public void ClearCode()
    {
        if (!isOpen || !keypadInputEnabled)
            return;

        enteredCode = string.Empty;
        PlayKeyPress();
        SetStatus("ENTER CODE");
        RefreshCodeDisplay();
    }

    private void PlayKeyPress()
    {
        if (keyPressSound != null)
            audioSource.PlayOneShot(keyPressSound, keyPressVolume);
    }

    /// <summary>Bound to the ENTER button in the keypad Canvas.</summary>
    public void SubmitCode()
    {
        if (!isOpen || !keypadInputEnabled || enteredCode.Length == 0)
            return;

        PlayKeyPress();
        bool isCorrect = enteredCode == accessCode;
        SetStatus(isCorrect ? "ACCESS GRANTED" : "ACCESS DENIED");

        if (!isCorrect)
        {
            enteredCode = string.Empty;
            RefreshCodeDisplay();
            return;
        }

        isUnlocked = true;
        RoomTravel.Remember(RoomTravel.KeyFor(this));
        SetKeypadInputEnabled(false);
        onUnlocked?.Invoke();
        StartCoroutine(CloseAfterUnlock());
    }

    private IEnumerator CloseAfterUnlock()
    {
        yield return new WaitForSecondsRealtime(closeDelayAfterUnlock);
        CloseKeypad();
    }

    /// <summary>Bound to the close button in the keypad Canvas.</summary>
    public void CloseKeypad()
    {
        if (!isOpen)
            return;

        isOpen = false;
        SetKeypadInputEnabled(false);

        if (hasStoredCameraPose && playerCamera != null)
        {
            isClosing = true;
            if (cameraTransition != null)
                StopCoroutine(cameraTransition);
            cameraTransition = StartCoroutine(ReturnCameraThenResume());
            return;
        }

        ResumeGameplay();
    }

    private void TryOpenFromClick()
    {
        if (playerCamera == null)
            playerCamera = Camera.main;

        if (playerCamera == null)
            return;

        Vector2 pointerPosition = Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
            : Mouse.current.position.ReadValue();

        Ray ray = playerCamera.ScreenPointToRay(pointerPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance))
            return;

        Transform hitTransform = hit.collider.transform;
        if (hitTransform != transform && !hitTransform.IsChildOf(transform))
            return;

        OpenKeypad();
    }

    private void OpenKeypad()
    {
        if (keypadCanvas == null)
        {
            Debug.LogWarning("Lockbox keypad Canvas has not been assigned.", this);
            return;
        }

        isOpen = true;
        Active = this;
        SetKeypadInputEnabled(false);
        enteredCode = string.Empty;
        SetStatus("ENTER CODE");
        RefreshCodeDisplay();
        EnsureUiInput();

        playerController ??= FindAnyObjectByType<PlayerController>();
        if (playerController != null)
        {
            playerControllerWasEnabled = playerController.enabled;
            playerController.enabled = false;
        }

        FocusCameraOnLockbox();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void FocusCameraOnLockbox()
    {
        if (playerCamera == null)
            return;

        if (cameraTransition != null)
            StopCoroutine(cameraTransition);

        Transform cameraTransform = playerCamera.transform;
        storedCameraPosition = cameraTransform.position;
        storedCameraRotation = cameraTransform.rotation;
        storedCameraFieldOfView = playerCamera.fieldOfView;
        hasStoredCameraPose = true;

        Bounds lockboxBounds = GetLockboxBounds();
        Vector3 focusPoint = lockboxBounds.center;
        Vector3 targetPosition = focusPoint + transform.forward * cameraFocusDistance;
        Quaternion targetRotation = Quaternion.LookRotation(focusPoint - targetPosition, transform.up);
        cameraTransition = StartCoroutine(TransitionCamera(
            targetPosition,
            targetRotation,
            cameraFocusFieldOfView,
            cameraFocusDuration,
            true));
    }

    private Bounds GetLockboxBounds()
    {
        Collider[] colliders = GetComponentsInChildren<Collider>();
        if (colliders.Length == 0)
            return new Bounds(transform.position, Vector3.one);

        Bounds bounds = colliders[0].bounds;
        for (int index = 1; index < colliders.Length; index++)
            bounds.Encapsulate(colliders[index].bounds);

        return bounds;
    }

    private IEnumerator TransitionCamera(
        Vector3 targetPosition,
        Quaternion targetRotation,
        float targetFieldOfView,
        float duration,
        bool enableKeypadInputAfterTransition = false)
    {
        if (playerCamera == null)
            yield break;

        Transform cameraTransform = playerCamera.transform;
        Vector3 startPosition = cameraTransform.position;
        Quaternion startRotation = cameraTransform.rotation;
        float startFieldOfView = playerCamera.fieldOfView;

        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / duration);
            cameraTransform.SetPositionAndRotation(
                Vector3.Lerp(startPosition, targetPosition, progress),
                Quaternion.Slerp(startRotation, targetRotation, progress));
            playerCamera.fieldOfView = Mathf.Lerp(startFieldOfView, targetFieldOfView, progress);
            yield return null;
        }

        cameraTransform.SetPositionAndRotation(targetPosition, targetRotation);
        playerCamera.fieldOfView = targetFieldOfView;
        cameraTransition = null;

        if (enableKeypadInputAfterTransition && isOpen)
            SetKeypadInputEnabled(true);
    }

    private IEnumerator ReturnCameraThenResume()
    {
        yield return TransitionCamera(
            storedCameraPosition,
            storedCameraRotation,
            storedCameraFieldOfView,
            cameraFocusDuration);

        hasStoredCameraPose = false;
        isClosing = false;
        ResumeGameplay();
    }

    private void ResumeGameplay()
    {
        if (Active == this)
            Active = null;

        if (playerController != null && playerControllerWasEnabled)
            playerController.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void SetKeypadInputEnabled(bool isEnabled)
    {
        keypadInputEnabled = isEnabled;

        if (keypadCanvasGroup == null)
            return;

        keypadCanvasGroup.interactable = isEnabled;
        keypadCanvasGroup.blocksRaycasts = isEnabled;
    }

    private static void EnsureUiInput()
    {
        EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
            return;

        InputSystemUIInputModule uiInput = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (uiInput != null && uiInput.actionsAsset == null)
            uiInput.AssignDefaultActions();
    }

    private void HandleKeyboardShortcuts()
    {
        if (Keyboard.current == null)
            return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseKeypad();
            return;
        }

        if (!keypadInputEnabled)
            return;

        for (int digit = 0; digit <= 9; digit++)
        {
            Key topRowKey = (Key)((int)Key.Digit0 + digit);
            Key numpadKey = (Key)((int)Key.Numpad0 + digit);
            if (Keyboard.current[topRowKey].wasPressedThisFrame || Keyboard.current[numpadKey].wasPressedThisFrame)
            {
                PressDigit(digit.ToString());
                return;
            }
        }

        if (Keyboard.current.backspaceKey.wasPressedThisFrame || Keyboard.current.deleteKey.wasPressedThisFrame)
            ClearCode();
        else if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)
            SubmitCode();
    }

    // One box per code digit, laid out inside the old code display's rect, which now just holds them.
    private void BuildDigitBoxes()
    {
        if (codeDisplay == null)
            return;

        codeDisplay.text = "";
        Rect area = ((RectTransform)codeDisplay.transform).rect;
        int count = accessCode.Length;
        const float gap = 8f;
        float size = Mathf.Min(area.height, (area.width - gap * (count - 1)) / count);

        digitTexts = new TMP_Text[count];
        digitOutlines = new Outline[count];
        for (int index = 0; index < count; index++)
        {
            GameObject box = new GameObject($"Digit {index + 1}", typeof(RectTransform), typeof(Image), typeof(Outline));
            box.transform.SetParent(codeDisplay.transform, false);
            RectTransform boxRect = box.GetComponent<RectTransform>();
            boxRect.sizeDelta = new Vector2(size, size);
            boxRect.anchoredPosition = new Vector2((index - (count - 1) * 0.5f) * (size + gap), 0f);

            Image background = box.GetComponent<Image>();
            background.color = new Color(1f, 1f, 1f, 0.08f);
            background.raycastTarget = false;
            digitOutlines[index] = box.GetComponent<Outline>();
            digitOutlines[index].effectDistance = new Vector2(2f, -2f);

            GameObject label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(box.transform, false);
            RectTransform labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.sizeDelta = Vector2.zero;

            TextMeshProUGUI text = label.GetComponent<TextMeshProUGUI>();
            text.font = codeDisplay.font;
            text.fontSize = size * 0.7f;
            text.color = codeDisplay.color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            digitTexts[index] = text;
        }
        RefreshCodeDisplay();
    }

    private void RefreshCodeDisplay()
    {
        if (digitTexts == null)
            return;

        for (int index = 0; index < digitTexts.Length; index++)
        {
            bool filled = index < enteredCode.Length;
            digitTexts[index].text = !filled ? "" : showDigits ? enteredCode[index].ToString() : "\u2022";
            digitOutlines[index].effectColor = index == enteredCode.Length ? NextDigitOutlineColor : DigitOutlineColor;
        }
    }

    private void SetStatus(string message)
    {
        if (statusDisplay != null)
            statusDisplay.text = message;
    }
}