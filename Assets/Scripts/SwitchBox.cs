using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Wall-mounted switch box by the garage door, locked with a CodePadlock. Goes on the box root, next to
/// its InspectableItem. Once the padlock opens, click the door (an InspectPart on its hinge) to swing it
/// open. Inside: the "GARAGE SWITCH" lever and a "BREAKER" dot that is red until the BreakerPanel is
/// powered, then green. The lever only throws once the breaker is on; then onSwitchedOn fires
/// (hook the garage door up to it).
/// Built by Vigil > Set Up Garage Switch Box.
/// </summary>
public class SwitchBox : MonoBehaviour
{
    [Header("Lock and door")]
    [SerializeField] private CodePadlock padlock;
    [Tooltip("InspectPart on the door's hinge (left edge). Rotates around its local Y axis.")]
    [SerializeField] private InspectPart door;
    [SerializeField] private float doorOpenAngle = 110f;
    [SerializeField, Min(0f)] private float doorOpenTime = 0.6f;
    [SerializeField] private AudioClip doorSound;

    [Header("Garage switch")]
    [Tooltip("InspectPart on the lever's pivot. Rotates around its local X axis.")]
    [SerializeField] private InspectPart lever;
    [SerializeField] private float leverOffAngle = -30f;
    [SerializeField] private float leverOnAngle = 30f;
    [SerializeField, Min(0f)] private float leverTime = 0.15f;
    [SerializeField] private AudioClip leverSound;
    [SerializeField, TextArea(1, 3)] private string noPowerMessage = "The switch won't budge. No power.";
    [SerializeField, TextArea(1, 3)] private string switchedOnMessage = "Somewhere behind the garage door, a motor groans.";

    [Header("Breaker indicator")]
    [Tooltip("Turns green when this breaker panel is powered. Leave empty to find one in the scene.")]
    [SerializeField] private BreakerPanel breakerPanel;
    [SerializeField] private Renderer indicator;
    [SerializeField] private Material indicatorOff;
    [SerializeField] private Material indicatorOn;

    [Header("Events")]
    public UnityEvent onOpened;
    public UnityEvent onSwitchedOn;

    public bool IsOpen { get; private set; }
    public bool HasPower { get; private set; }
    public bool IsSwitchedOn { get; private set; }

    private bool leverBusy;

    private void Awake()
    {
        if (door != null)
        {
            door.Interactable = false;          // locked until the padlock opens
            door.onUsed.AddListener(OpenDoor);
        }
        if (lever != null)
        {
            lever.Interactable = false;         // behind the door
            lever.onUsed.AddListener(ThrowLever);
            lever.transform.localRotation = Quaternion.Euler(leverOffAngle, 0f, 0f);
        }
        if (padlock != null)
            padlock.onUnlocked.AddListener(() =>
            {
                if (door != null)
                    door.Interactable = true;
            });

        if (breakerPanel == null)
            breakerPanel = FindAnyObjectByType<BreakerPanel>();
        if (breakerPanel != null)
            breakerPanel.onPowered.AddListener(() => SetPower(true));
        SetPower(false);
    }

    // Opened / switched on during an earlier visit to this room. The garage door restores itself.
    private void Start()
    {
        if (door != null && RoomTravel.IsRemembered(RoomTravel.KeyFor(this, "open")))
        {
            IsOpen = true;
            door.transform.localRotation *= Quaternion.Euler(0f, doorOpenAngle, 0f);
            if (lever != null)
                lever.Interactable = true;
        }
        if (lever != null && RoomTravel.IsRemembered(RoomTravel.KeyFor(this, "on")))
        {
            IsSwitchedOn = true;
            lever.Interactable = false;
            lever.transform.localRotation = Quaternion.Euler(leverOnAngle, 0f, 0f);
        }
    }

    private void SetPower(bool on)
    {
        HasPower = on;
        if (indicator != null)
        {
            Material material = on ? indicatorOn : indicatorOff;
            if (material != null)
                indicator.sharedMaterial = material;   // the inspect view copies this when it opens
        }
    }

    private void OpenDoor()
    {
        if (IsOpen)
            return;
        IsOpen = true;
        RoomTravel.Remember(RoomTravel.KeyFor(this, "open"));

        ItemInspector.PlaySound(doorSound, 1f);
        Quaternion closed = door.transform.localRotation;
        ItemInspector.AnimateMirrored(door.transform, doorOpenTime,
            (t, k) => t.localRotation = closed * Quaternion.Euler(0f, doorOpenAngle * k, 0f),
            () =>
            {
                if (lever != null)
                    lever.Interactable = true;
                onOpened?.Invoke();
            });
    }

    private void ThrowLever()
    {
        if (leverBusy || IsSwitchedOn)
            return;

        if (!HasPower)
        {
            // A little jiggle so the click still feels like it did something.
            leverBusy = true;
            ItemInspector.PlaySound(leverSound, 0.5f);
            ItemInspector.ShowMessage(noPowerMessage);
            float off = leverOffAngle;
            ItemInspector.AnimateMirrored(lever.transform, leverTime * 2f,
                (t, k) => t.localRotation = Quaternion.Euler(off + Mathf.Sin(k * Mathf.PI) * 6f, 0f, 0f),
                () => leverBusy = false);
            return;
        }

        leverBusy = true;
        IsSwitchedOn = true;
        RoomTravel.Remember(RoomTravel.KeyFor(this, "on"));
        lever.Interactable = false;
        ItemInspector.PlaySound(leverSound, 1f);
        float from = leverOffAngle, to = leverOnAngle;
        ItemInspector.AnimateMirrored(lever.transform, leverTime,
            (t, k) => t.localRotation = Quaternion.Euler(Mathf.Lerp(from, to, k), 0f, 0f),
            () =>
            {
                leverBusy = false;
                ItemInspector.ShowMessage(switchedOnMessage);
                onSwitchedOn?.Invoke();
            });
    }
}
