using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Screwed-on vent cover the player can crawl through. Goes on the vent root, next to its InspectableItem.
/// In the inspect view: click each screw (an InspectPart that needs the screwdriver) to back it out.
/// When every screw is out the cover pops off, and clicking the dark opening behind it loads sceneToLoad.
/// With no screws it's an already-open hole: inspect it and click the opening to crawl through.
/// Once open, the InspectableItem is renamed to Open Name / Open Description.
/// Built by Vigil > Set Up Toolbox and Vent. The root's local -Z points out of the wall.
/// </summary>
public class VentCover : MonoBehaviour
{
    [Header("Screws")]
    [Tooltip("InspectParts on the screws. Each screw's local +Z points into the wall.")]
    [SerializeField] private InspectPart[] screws;
    [SerializeField, Min(0f)] private float unscrewTurns = 3f;
    [SerializeField, Min(0f)] private float unscrewDistance = 0.025f;
    [SerializeField, Min(0f)] private float unscrewDuration = 1f;
    [Tooltip("Played (2D, through the ItemInspector) when a screw starts turning. Three squeaks, one per turn.")]
    [SerializeField] private AudioClip unscrewSound;
    [SerializeField, Range(0f, 1f)] private float unscrewVolume = 1f;

    [Header("Cover")]
    [Tooltip("The grille. Pops off and falls once all screws are out.")]
    [SerializeField] private Transform cover;
    [SerializeField, Min(0f)] private float coverFallDuration = 0.6f;
    [Tooltip("Played (2D, through the ItemInspector) when the cover comes off.")]
    [SerializeField] private AudioClip coverOffSound;
    [SerializeField, Range(0f, 1f)] private float coverOffVolume = 1f;
    [SerializeField, TextArea(1, 3)] private string coverOffMessage = "The cover's off. Click the opening to crawl in.";

    [Header("Opening")]
    [Tooltip("InspectPart on the dark hole behind the cover. Clickable once the cover is off.")]
    [SerializeField] private InspectPart opening;
    [Tooltip("Scene to load when the player crawls in. Must be in File > Build Profiles.")]
    [SerializeField] private string sceneToLoad = "Vent";
    [Tooltip("Pass through this scene on the way (the crawl through the vent). Empty = go straight to Scene To Load.")]
    [SerializeField] private string viaScene = "VentScene";
    [SerializeField, Min(0f)] private float fadeDuration = 0.8f;
    [Tooltip("SpawnPoint id in sceneToLoad where the player comes out. Empty = that scene's normal start.")]
    [SerializeField] private string arriveAt = "";

    [Header("Remember")]
    [Tooltip("If set, once the cover is off it stays off when the player comes back to this scene (RoomTravel).")]
    [SerializeField] private string rememberKey = "";

    [Header("Once open")]
    [SerializeField] private string openName = "Hole where vent used to be...";
    [SerializeField, TextArea(1, 3)] private string openDescription = "Click the opening to crawl through.";

    [Header("Events")]
    public UnityEvent onCoverRemoved;
    public UnityEvent onEntered;

    public bool IsCoverOff { get; private set; }

    private int screwsOut;
    private bool entering;

    private void Awake()
    {
        foreach (InspectPart screw in screws)
        {
            if (screw == null)
                continue;
            InspectPart thisScrew = screw;
            thisScrew.onUsed.AddListener(() => Unscrew(thisScrew.transform));
        }

        if (opening != null)
        {
            opening.Interactable = false;
            opening.onUsed.AddListener(Enter);
        }
    }

    // Start, so each screw has read whether it was taken out on an earlier visit (InspectPart.Awake).
    private void Start()
    {
        foreach (InspectPart screw in screws)
        {
            if (screw == null || !screw.Used)
                continue;
            screw.gameObject.SetActive(false);
            screwsOut++;
        }

        if (screwsOut >= CountScrews() || RoomTravel.IsRemembered(rememberKey))
            StartOpen();
    }

    /// <summary>Coming back to this room: the screws and cover are already gone and the opening is usable.</summary>
    private void StartOpen()
    {
        IsCoverOff = true;
        foreach (InspectPart screw in screws)
            if (screw != null)
                screw.gameObject.SetActive(false);
        screwsOut = CountScrews();
        if (cover != null)
            cover.gameObject.SetActive(false);
        if (opening != null)
            opening.Interactable = true;
        ShowAsHole();
    }

    private void ShowAsHole()
    {
        InspectableItem item = GetComponent<InspectableItem>();
        if (item != null)
            item.SetText(openName, openDescription);
        ItemInspector.RefreshTitle();
    }

    private void Unscrew(Transform screw)
    {
        ItemInspector.PlaySound(unscrewSound, unscrewVolume);

        Vector3 startPosition = screw.localPosition;
        Quaternion startRotation = screw.localRotation;
        Vector3 outward = startRotation * Vector3.back;   // out of the wall, in the parent's space

        ItemInspector.AnimateMirrored(screw, unscrewDuration,
            (t, k) =>
            {
                t.localPosition = startPosition + outward * (unscrewDistance * k);
                // Counter-clockwise as seen from the front = loosening.
                t.localRotation = startRotation * Quaternion.AngleAxis(360f * unscrewTurns * k, Vector3.forward);
            },
            () =>
            {
                ItemInspector.SetActiveMirrored(screw, false);
                screwsOut++;
                if (screwsOut >= CountScrews())
                    RemoveCover();
            });
    }

    private void RemoveCover()
    {
        if (IsCoverOff)
            return;
        IsCoverOff = true;
        ItemInspector.PlaySound(coverOffSound, coverOffVolume);

        if (cover == null)
        {
            CoverRemoved();
            return;
        }

        Vector3 startPosition = cover.localPosition;
        Quaternion startRotation = cover.localRotation;
        ItemInspector.AnimateMirrored(cover, coverFallDuration,
            (t, k) =>
            {
                // Pull away from the wall, drop, and tip forward.
                t.localPosition = startPosition + new Vector3(0f, -0.35f * k * k, -0.25f * k);
                t.localRotation = Quaternion.Euler(-35f * k, 0f, 0f) * startRotation;
            },
            () =>
            {
                ItemInspector.SetActiveMirrored(cover, false);
                CoverRemoved();
            });
    }

    private void CoverRemoved()
    {
        RoomTravel.Remember(rememberKey);
        if (opening != null)
            opening.Interactable = true;
        ShowAsHole();
        ItemInspector.ShowMessage(coverOffMessage);
        onCoverRemoved?.Invoke();
    }

    /// <summary>Fades out and loads the next scene. Also callable from a UnityEvent.</summary>
    public void Enter()
    {
        if (entering)
            return;
        entering = true;
        onEntered?.Invoke();
        RoomTravel.GoVia(viaScene, sceneToLoad, arriveAt, fadeDuration);
    }

    private int CountScrews()
    {
        int count = 0;
        foreach (InspectPart screw in screws)
            if (screw != null)
                count++;
        return count;
    }
}
