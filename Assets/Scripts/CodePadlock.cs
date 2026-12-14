using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A 3-wheel combination padlock, used inside an InspectableItem (like Toolbox's latches).
/// Each wheel is an InspectPart that turns around its local X axis; its ten digits sit around it
/// (digit k is drawn at -36°·k, so turning the wheel to +36°·k shows digit k at the front, local -Z).
/// In the inspect view, click a wheel to roll it to the next digit. When the front digits read
/// <see cref="code"/>, the shackle pops up, the lock drops away and onUnlocked fires.
/// Built by Vigil > Set Up Garage Switch Box.
/// </summary>
public class CodePadlock : MonoBehaviour
{
    [SerializeField] private string code = "735";
    [Tooltip("One InspectPart per wheel, left to right. Each turns around its own local X axis.")]
    [SerializeField] private InspectPart[] wheels;
    [Tooltip("Moves up when the lock opens.")]
    [SerializeField] private Transform shackle;
    [SerializeField, Min(0f)] private float shackleLift = 0.012f;

    [Header("Timing")]
    [SerializeField, Min(0f)] private float wheelTurnTime = 0.12f;
    [SerializeField, Min(0f)] private float shackleTime = 0.25f;
    [Tooltip("How long the open lock stays visible before it drops away.")]
    [SerializeField, Min(0f)] private float dropDelay = 0.35f;

    [Header("Sound")]
    [SerializeField] private AudioClip tickSound;
    [SerializeField, Range(0f, 1f)] private float tickVolume = 0.8f;
    [SerializeField] private AudioClip unlockSound;
    [SerializeField, Range(0f, 1f)] private float unlockVolume = 1f;
    [SerializeField, TextArea(1, 3)] private string unlockedMessage = "The padlock clicks open.";

    [Header("Events")]
    public UnityEvent onUnlocked;

    public bool IsUnlocked { get; private set; }
    public string Code => code;

    private int[] digits;
    private bool[] turning;

    private void Awake()
    {
        digits = new int[wheels.Length];
        turning = new bool[wheels.Length];
        for (int i = 0; i < wheels.Length; i++)
        {
            int index = i;
            digits[i] = RoomTravel.RecallNumber(DigitKey(i));
            SetWheel(wheels[i].transform, digits[i] * 36f);
            wheels[i].onUsed.AddListener(() => Roll(index));
        }
    }

    // Opened on an earlier visit to this room: already gone.
    private void Start()
    {
        if (!RoomTravel.IsRemembered(RoomTravel.KeyFor(this)))
            return;
        IsUnlocked = true;
        gameObject.SetActive(false);
        onUnlocked?.Invoke();
    }

    private void Roll(int index)
    {
        if (IsUnlocked || turning[index])
            return;

        turning[index] = true;
        float from = digits[index] * 36f;
        digits[index] = (digits[index] + 1) % 10;
        RoomTravel.RememberNumber(DigitKey(index), digits[index]);
        float to = from + 36f;   // always rolls forward, 9 -> 0 included

        ItemInspector.PlaySound(tickSound, tickVolume);
        ItemInspector.AnimateMirrored(wheels[index].transform, wheelTurnTime,
            (t, k) => SetWheel(t, Mathf.Lerp(from, to, k)),
            () =>
            {
                turning[index] = false;
                if (Matches())
                    Unlock();
            });
    }

    private string DigitKey(int index) => RoomTravel.KeyFor(wheels[index], "digit");

    private bool Matches()
    {
        if (code.Length != digits.Length)
            return false;
        for (int i = 0; i < digits.Length; i++)
            if (code[i] - '0' != digits[i])
                return false;
        return true;
    }

    private void Unlock()
    {
        if (IsUnlocked)
            return;
        IsUnlocked = true;
        RoomTravel.Remember(RoomTravel.KeyFor(this));

        foreach (InspectPart wheel in wheels)
            wheel.Interactable = false;

        ItemInspector.PlaySound(unlockSound, unlockVolume);
        ItemInspector.ShowMessage(unlockedMessage);

        if (shackle == null)
        {
            DropAway();
            return;
        }

        Vector3 closed = shackle.localPosition;
        ItemInspector.AnimateMirrored(shackle, shackleTime,
            (t, k) => t.localPosition = closed + Vector3.up * (shackleLift * k),
            () => ItemInspector.AnimateMirrored(transform, dropDelay, (t, k) => { }, DropAway));
    }

    private void DropAway()
    {
        ItemInspector.SetActiveMirrored(transform, false);
        onUnlocked?.Invoke();
    }

    private static void SetWheel(Transform wheel, float angle)
    {
        wheel.localRotation = Quaternion.Euler(angle, 0f, 0f);
    }
}
