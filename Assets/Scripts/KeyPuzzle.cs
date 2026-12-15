using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Garage key puzzle, built like LetterPuzzle. Aim the crosshair at the keys on the table and left-click
/// to lean over: the camera moves above the table and the cursor unlocks. Left-drag a key to move it,
/// right-click or R to turn the key under the mouse 90° clockwise, Q for counter-clockwise (works while
/// dragging too), Esc to stand back up. When one key is dropped in its solved spot RELATIVE to the other
/// (teeth meshed, ends offset), it snaps, both keys lock, the glow behind the gaps turns on (showing the
/// code) and onSolved fires.
/// Put this on the parent of the two PuzzleKey objects, with the keys laid out SOLVED in the editor.
/// Distances are in this object's local units (meters at scale 1).
/// </summary>
public class KeyPuzzle : MonoBehaviour
{
    /// <summary>True while the key puzzle has the camera. LetterPuzzle.IsFocused also reports this.</summary>
    public static bool IsFocused => focused != null;
    private static KeyPuzzle focused;

    [Header("Scene references")]
    [Tooltip("Turned on when solved. Sits under the keys so it only shows through the gaps between the teeth.")]
    [SerializeField] private GameObject glow;
    [SerializeField] private string code = "735";

    [Header("Interaction")]
    [SerializeField, Min(0.1f)] private float interactionDistance = 3f;

    [Header("Keys")]
    [Tooltip("Where each key starts on the table (x, z), in the same order as the PuzzleKey children.")]
    [SerializeField] private Vector2[] startPositions = { new Vector2(-0.08f, 0.075f), new Vector2(0.07f, -0.07f) };
    [Tooltip("Half-size of the area keys can be dragged in (x = width, y = depth).")]
    [SerializeField] private Vector2 playArea = new Vector2(0.22f, 0.16f);
    [Tooltip("How close (meters) the dropped key must be to its solved spot next to the other key.")]
    [SerializeField, Min(0f)] private float snapDistance = 0.0035f;
    [Tooltip("How close (degrees) its rotation must be. Keys turn in 90° steps.")]
    [SerializeField, Range(0f, 45f)] private float snapAngle = 5f;
    [Tooltip("Height gap between the keys, so they never flicker when they overlap.")]
    [SerializeField, Min(0.0001f)] private float stackStep = 0.001f;
    [Tooltip("How far the held key floats above the other.")]
    [SerializeField, Min(0f)] private float dragLift = 0.004f;

    [Header("Sound")]
    [Tooltip("Played (2D) each time a key is turned.")]
    [SerializeField] private AudioClip rotateSound;
    [SerializeField, Range(0f, 1f)] private float rotateVolume = 1f;
    [SerializeField, Range(0f, 0.3f)] private float rotatePitchJitter = 0.08f;
    [Tooltip("Played (2D) once when the keys lock together.")]
    [SerializeField] private AudioClip solveSound;
    [SerializeField, Range(0f, 1f)] private float solveVolume = 1f;

    [Header("Camera focus")]
    [SerializeField, Range(20f, 90f)] private float focusFieldOfView = 40f;
    [SerializeField, Min(0.05f)] private float focusDuration = 0.4f;
    [Tooltip("Extra space around the play area when framing the view.")]
    [SerializeField, Min(0f)] private float framingPadding = 0.1f;
    [Tooltip("Keys poke out past their centers by about this much (meters).")]
    [SerializeField, Min(0f)] private float keyMargin = 0.06f;

    [Header("Controls hint")]
    [SerializeField] private string controlsHint =
        "Drag to move   |   Right-click or R to rotate   |   Q to rotate back   |   Esc to stand up";
    [SerializeField] private string solvedHint = "The keys lock together   |   Esc to stand up";
    [SerializeField] private Color hintBarColor = new Color(0f, 0f, 0f, 0.75f);

    [Header("Events")]
    [Tooltip("Runs once when the keys lock together.")]
    public UnityEvent onSolved;

    public bool IsSolved { get; private set; }
    public string Code => code;

    private readonly List<PuzzleKey> keys = new List<PuzzleKey>();

    private Camera playerCamera;
    private PlayerController playerController;
    private bool playerControllerWasEnabled;
    private bool isOpen;
    private bool isClosing;
    private bool inputEnabled;
    private Vector3 storedCameraPosition;
    private Quaternion storedCameraRotation;
    private float storedFieldOfView;
    private Coroutine cameraTransition;

    private PuzzleKey held;
    private Vector2 grabOffset;   // key center minus grab point (x, z)

    private GameObject hintCanvas;
    private TMP_Text hintText;
    private AudioSource audioSource;

    private void Awake()
    {
        GetComponentsInChildren(keys);

        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        if (glow != null)
            glow.SetActive(false);
    }

    private void Start()
    {
        // Each PuzzleKey has recorded its solved pose in Awake, so it's safe to move them now.
        if (RoomTravel.IsRemembered(RoomTravel.KeyFor(this)))
        {
            for (int i = 0; i < keys.Count; i++)
            {
                Vector3 solved = keys[i].SolvedPosition;
                keys[i].Place(new Vector2(solved.x, solved.z), 0, (i + 1) * stackStep);
            }
            Solve(restoring: true);
            return;
        }

        // Random quarter turns, but never the solved turn relative to each other.
        int firstTurns = Random.Range(0, 4);
        for (int i = 0; i < keys.Count; i++)
        {
            int turns = i == 0 ? firstTurns : firstTurns + Random.Range(1, 4);
            Vector2 start = i < startPositions.Length ? startPositions[i] : Vector2.zero;
            keys[i].Place(start, turns, (i + 1) * stackStep);
            RoomTravel.RecallPose(keys[i].transform);   // moved on an earlier visit
        }
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        if (isOpen)
        {
            HandleFocusedInput(mouse);
            return;
        }

        if (isClosing || !mouse.leftButton.wasPressedThisFrame)
            return;

        if (ItemInspector.IsOpen || LetterPuzzle.IsFocused)
            return;

        // Same rule as InspectableItem: if the player controller is off, another UI owns the mouse.
        playerController ??= FindAnyObjectByType<PlayerController>();
        if (playerController != null && !playerController.enabled)
            return;

        if (AimingAtPuzzle())
            Open();
    }

    // ------------------------------------------------------------------ focused input

    private void HandleFocusedInput(Mouse mouse)
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        if (!inputEnabled || IsSolved)
            return;

        // Turn input: right-click or R = clockwise, Q = counter-clockwise. 0 = no turn this frame.
        int turn = 0;
        if (mouse.rightButton.wasPressedThisFrame || (keyboard != null && keyboard.rKey.wasPressedThisFrame))
            turn = 1;
        else if (keyboard != null && keyboard.qKey.wasPressedThisFrame)
            turn = -1;

        if (held != null)
        {
            if (turn != 0)
            {
                held.RotateQuarterTurn(turn > 0);
                PlayRotateSound();
            }

            if (mouse.leftButton.isPressed)
                DragHeld(mouse);
            else
                Drop();
            return;
        }

        bool left = mouse.leftButton.wasPressedThisFrame;
        if (!left && turn == 0)
            return;
        if (left && ItemInspector.PointerOverButton())   // the X
            return;

        PuzzleKey key = KeyUnderPointer(mouse);
        if (key == null)
            return;

        if (turn != 0)
        {
            key.RotateQuarterTurn(turn > 0);
            PlayRotateSound();
            Restack(key);
            CheckSolved(key);
        }
        else
        {
            PickUp(key, mouse);
        }
    }

    private void PickUp(PuzzleKey key, Mouse mouse)
    {
        if (!PointerOnTablePlane(mouse, out Vector2 grabPoint))
            return;

        held = key;
        Vector3 local = key.transform.localPosition;
        grabOffset = new Vector2(local.x, local.z) - grabPoint;
        DragHeld(mouse);
    }

    private void DragHeld(Mouse mouse)
    {
        if (!PointerOnTablePlane(mouse, out Vector2 point))
            return;

        Vector2 target = point + grabOffset;
        target.x = Mathf.Clamp(target.x, -playArea.x, playArea.x);
        target.y = Mathf.Clamp(target.y, -playArea.y, playArea.y);
        held.transform.localPosition = new Vector3(target.x, (keys.Count + 1) * stackStep + dragLift, target.y);
    }

    private void Drop()
    {
        PuzzleKey key = held;
        held = null;
        Restack(key);
        CheckSolved(key);
    }

    /// <summary>Solved when the key that just moved sits in its solved spot next to every other key.</summary>
    private void CheckSolved(PuzzleKey moved)
    {
        if (IsSolved)
            return;

        foreach (PuzzleKey other in keys)
        {
            if (other != moved && !moved.MatchesRelativeTo(other, snapDistance, snapAngle))
                return;
        }

        foreach (PuzzleKey other in keys)
        {
            if (other != moved)
                moved.SnapRelativeTo(other);
        }
        TurnPairUpright();
        Solve();
    }

    /// <summary>Spins the locked pair (in 90° steps) around its middle so the code reads the right way up.</summary>
    private void TurnPairUpright()
    {
        if (keys.Count == 0)
            return;

        PuzzleKey reference = keys[0];
        Quaternion delta = reference.SolvedRotation * Quaternion.Inverse(reference.transform.localRotation);
        delta = Quaternion.AngleAxis(Mathf.Round(delta.eulerAngles.y / 90f) * 90f, Vector3.up);

        Vector3 pivot = Vector3.zero;
        foreach (PuzzleKey key in keys)
            pivot += key.transform.localPosition;
        pivot /= keys.Count;
        pivot.y = 0f;

        foreach (PuzzleKey key in keys)
        {
            Vector3 p = key.transform.localPosition;
            float height = p.y;
            p.y = 0f;
            p = pivot + delta * (p - pivot);
            p.y = height;
            key.transform.localPosition = p;
            key.transform.localRotation = delta * key.transform.localRotation;
        }
    }

    /// <summary>Puts <paramref name="top"/> on top and re-packs the heights.</summary>
    private void Restack(PuzzleKey top)
    {
        List<PuzzleKey> order = new List<PuzzleKey>(keys);
        order.Remove(top);
        order.Sort((a, b) => a.transform.localPosition.y.CompareTo(b.transform.localPosition.y));
        order.Add(top);

        for (int i = 0; i < order.Count; i++)
        {
            Vector3 p = order[i].transform.localPosition;
            p.y = (i + 1) * stackStep;
            order[i].transform.localPosition = p;
            RoomTravel.RememberPose(order[i].transform);
        }
    }

    private void Solve(bool restoring = false)
    {
        IsSolved = true;
        RoomTravel.Remember(RoomTravel.KeyFor(this));
        foreach (PuzzleKey key in keys)
            key.Lock();
        if (glow != null)
        {
            // The glow rides on a key, so its height depends on where that key ended up in the stack.
            // Put it under BOTH keys, or it covers the top key as a solid red block.
            Vector3 g = glow.transform.position;
            g.y = transform.position.y + 0.3f * stackStep * transform.lossyScale.y;
            glow.transform.position = g;
            glow.SetActive(true);
        }
        if (hintText != null)
            hintText.text = solvedHint;
        onSolved?.Invoke();
        if (restoring)
            return;
        if (solveSound != null)
            audioSource.PlayOneShot(solveSound, solveVolume);
        Debug.Log($"Key puzzle solved: {code}", this);
    }

    // ------------------------------------------------------------------ raycasts

    private bool AimingAtPuzzle()
    {
        playerCamera ??= Camera.main;
        if (playerCamera == null)
            return false;

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)); // crosshair
        if (!Physics.Raycast(ray, out RaycastHit hit, interactionDistance, ~0, QueryTriggerInteraction.Ignore))
            return false;

        return hit.collider.transform.IsChildOf(transform);
    }

    /// <summary>The top key whose solid metal (not a see-through gap) is under the mouse.</summary>
    private PuzzleKey KeyUnderPointer(Mouse mouse)
    {
        Ray ray = playerCamera.ScreenPointToRay(mouse.position.ReadValue());
        RaycastHit[] hits = Physics.RaycastAll(ray, 100f, ~0, QueryTriggerInteraction.Ignore);

        PuzzleKey best = null;
        float bestHeight = float.MinValue;
        foreach (RaycastHit hit in hits)
        {
            PuzzleKey key = hit.collider.GetComponent<PuzzleKey>();
            if (key == null || key.IsLocked || !key.transform.IsChildOf(transform) || !key.HitsArt(hit.point))
                continue;

            float height = key.transform.localPosition.y;
            if (height > bestHeight)
            {
                best = key;
                bestHeight = height;
            }
        }
        return best;
    }

    /// <summary>Where the mouse ray meets the table plane, in local (x, z).</summary>
    private bool PointerOnTablePlane(Mouse mouse, out Vector2 point)
    {
        point = Vector2.zero;
        Ray ray = playerCamera.ScreenPointToRay(mouse.position.ReadValue());
        Plane plane = new Plane(transform.up, transform.position);
        if (!plane.Raycast(ray, out float distance))
            return false;

        Vector3 local = transform.InverseTransformPoint(ray.GetPoint(distance));
        point = new Vector2(local.x, local.z);
        return true;
    }

    // ------------------------------------------------------------------ open / close

    private void Open()
    {
        isOpen = true;
        inputEnabled = false;
        focused = this;

        playerController ??= FindAnyObjectByType<PlayerController>();
        if (playerController != null)
        {
            playerControllerWasEnabled = playerController.enabled;
            playerController.enabled = false;
        }

        Transform cam = playerCamera.transform;
        storedCameraPosition = cam.position;
        storedCameraRotation = cam.rotation;
        storedFieldOfView = playerCamera.fieldOfView;

        GetFocusPose(out Vector3 position, out Quaternion rotation);
        StartCameraTransition(position, rotation, focusFieldOfView, () =>
        {
            inputEnabled = isOpen;
            if (isOpen)
                ShowHint(true);
        });

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>Stand back up. Also fine to hook to a UI button.</summary>
    public void Close()
    {
        if (!isOpen)
            return;

        if (held != null)
            Drop();

        isOpen = false;
        inputEnabled = false;
        isClosing = true;
        ShowHint(false);
        StartCameraTransition(storedCameraPosition, storedCameraRotation, storedFieldOfView, ResumeGameplay);
    }

    private void ResumeGameplay()
    {
        isClosing = false;
        if (focused == this)
            focused = null;

        if (playerController != null && playerControllerWasEnabled)
            playerController.enabled = true;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    /// <summary>Straight above the table, looking down, high enough to see the whole play area.</summary>
    private void GetFocusPose(out Vector3 position, out Quaternion rotation)
    {
        Vector3 scale = transform.lossyScale;
        float halfWidth = (playArea.x + keyMargin) * scale.x;
        float halfDepth = (playArea.y + keyMargin) * scale.z;

        float tanHalf = Mathf.Tan(focusFieldOfView * 0.5f * Mathf.Deg2Rad);
        float height = Mathf.Max(halfDepth / tanHalf, halfWidth / (tanHalf * playerCamera.aspect));
        height *= 1f + framingPadding;

        position = transform.position + transform.up * height;
        rotation = Quaternion.LookRotation(-transform.up, transform.forward);
    }

    private void PlayRotateSound()
    {
        if (rotateSound == null)
            return;

        audioSource.pitch = 1f + Random.Range(-rotatePitchJitter, rotatePitchJitter);
        audioSource.PlayOneShot(rotateSound, rotateVolume);
    }

    private void StartCameraTransition(Vector3 position, Quaternion rotation, float fieldOfView, System.Action onDone)
    {
        if (cameraTransition != null)
            StopCoroutine(cameraTransition);
        cameraTransition = StartCoroutine(TransitionCamera(position, rotation, fieldOfView, onDone));
    }

    private IEnumerator TransitionCamera(Vector3 targetPosition, Quaternion targetRotation, float targetFieldOfView,
        System.Action onDone)
    {
        Transform cam = playerCamera.transform;
        Vector3 startPosition = cam.position;
        Quaternion startRotation = cam.rotation;
        float startFieldOfView = playerCamera.fieldOfView;

        for (float elapsed = 0f; elapsed < focusDuration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0f, 1f, elapsed / focusDuration);
            cam.SetPositionAndRotation(
                Vector3.Lerp(startPosition, targetPosition, t),
                Quaternion.Slerp(startRotation, targetRotation, t));
            playerCamera.fieldOfView = Mathf.Lerp(startFieldOfView, targetFieldOfView, t);
            yield return null;
        }

        cam.SetPositionAndRotation(targetPosition, targetRotation);
        playerCamera.fieldOfView = targetFieldOfView;
        cameraTransition = null;
        onDone?.Invoke();
    }

    private void OnDisable()
    {
        // Never leave the player frozen if this gets turned off while focused.
        if (isOpen || isClosing)
        {
            if (playerCamera != null)
            {
                playerCamera.transform.SetPositionAndRotation(storedCameraPosition, storedCameraRotation);
                playerCamera.fieldOfView = storedFieldOfView;
            }
            isOpen = false;
            held = null;
            ShowHint(false);
            ResumeGameplay();
        }
    }

    // ------------------------------------------------------------------ controls hint

    private void ShowHint(bool show)
    {
        if (show)
            ItemInspector.EnsureEventSystem();
        if (show && hintCanvas == null)
            BuildHint();
        if (hintCanvas == null)
            return;

        hintText.text = IsSolved ? solvedHint : controlsHint;
        hintCanvas.SetActive(show);
    }

    /// <summary>A thin bar along the bottom of the screen, same as LetterPuzzle's.</summary>
    private void BuildHint()
    {
        hintCanvas = new GameObject("KeyPuzzleHint", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        hintCanvas.transform.SetParent(transform, false);

        Canvas canvas = hintCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;   // under ItemInspector (500)

        CanvasScaler scaler = hintCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject bar = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(hintCanvas.transform, false);
        RectTransform barRect = (RectTransform)bar.transform;
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(1f, 0f);
        barRect.pivot = new Vector2(0.5f, 0f);
        barRect.sizeDelta = new Vector2(0f, 64f);
        Image barImage = bar.GetComponent<Image>();
        barImage.color = hintBarColor;
        barImage.raycastTarget = false;

        GameObject textObject = new GameObject("HintText", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(barRect, false);
        RectTransform textRect = (RectTransform)textObject.transform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = 26f;
        text.color = new Color(1f, 1f, 1f, 0.85f);
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        hintText = text;

        ItemInspector.CreateCloseButton((RectTransform)hintCanvas.transform, Close);
        hintCanvas.SetActive(false);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.8f);
        Gizmos.DrawWireCube(Vector3.zero, new Vector3(playArea.x * 2f, 0f, playArea.y * 2f));
    }
}
