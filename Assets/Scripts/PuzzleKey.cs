using UnityEngine;

/// <summary>
/// One of the two keys in the garage key puzzle. Put it on a flat parent object (child of KeyPuzzle)
/// that has a BoxCollider, with the key art as a child quad lying flat. Where the keys sit in the editor
/// is the SOLVED layout: only their position relative to each other matters, not where on the table.
/// It has no input of its own: KeyPuzzle moves, turns and snaps it.
/// </summary>
[RequireComponent(typeof(BoxCollider))]
public class PuzzleKey : MonoBehaviour
{
    [Tooltip("The flat quad that shows the key art. Used to ignore clicks on the see-through parts.")]
    [SerializeField] private Renderer art;
    [Tooltip("Clicks on pixels with less alpha than this go through to whatever is underneath.")]
    [SerializeField, Range(0f, 1f)] private float clickAlpha = 0.3f;

    public bool IsLocked { get; private set; }
    public Vector3 SolvedPosition { get; private set; }
    public Quaternion SolvedRotation { get; private set; }

    private Texture2D artTexture;

    private void Awake()
    {
        SolvedPosition = transform.localPosition;   // the editor layout is the answer
        SolvedRotation = transform.localRotation;

        if (art != null && art.sharedMaterial != null)
            artTexture = art.sharedMaterial.mainTexture as Texture2D;
    }

    /// <summary>Puts the key flat on the desk at a spot, turned <paramref name="quarterTurns"/> × 90° from its solved rotation.</summary>
    public void Place(Vector2 position, int quarterTurns, float height)
    {
        transform.localPosition = new Vector3(position.x, height, position.y);
        transform.localRotation = Quaternion.AngleAxis(90f * quarterTurns, Vector3.up) * SolvedRotation;
    }

    /// <summary>Spins the key 90° flat on the desk, around its own center.</summary>
    public void RotateQuarterTurn(bool clockwise = true)
    {
        if (IsLocked)
            return;
        float angle = clockwise ? 90f : -90f;   // seen from above, positive around up is clockwise
        transform.localRotation = Quaternion.AngleAxis(angle, Vector3.up) * transform.localRotation;
    }

    public void Lock() => IsLocked = true;

    /// <summary>True if <paramref name="worldPoint"/> (on the key's collider) is on solid metal, not a gap.</summary>
    public bool HitsArt(Vector3 worldPoint)
    {
        if (art == null || artTexture == null || !artTexture.isReadable)
            return true;

        // Quad mesh spans -0.5..0.5 on its local X and Y.
        Vector3 local = art.transform.InverseTransformPoint(worldPoint);
        float u = local.x + 0.5f, v = local.y + 0.5f;
        if (u < 0f || u > 1f || v < 0f || v > 1f)
            return false;
        return artTexture.GetPixelBilinear(u, v).a >= clickAlpha;
    }

    /// <summary>
    /// Is this key sitting where the solved layout puts it, relative to <paramref name="other"/>?
    /// Position is compared flat on the desk; rotation must match within <paramref name="maxAngle"/>.
    /// </summary>
    public bool MatchesRelativeTo(PuzzleKey other, float maxDistance, float maxAngle)
    {
        Quaternion solvedRel = Quaternion.Inverse(other.SolvedRotation) * SolvedRotation;
        Vector3 solvedOffset = Quaternion.Inverse(other.SolvedRotation) * (SolvedPosition - other.SolvedPosition);

        Quaternion currentRel = Quaternion.Inverse(other.transform.localRotation) * transform.localRotation;
        Vector3 currentOffset = Quaternion.Inverse(other.transform.localRotation) *
                                (transform.localPosition - other.transform.localPosition);

        solvedOffset.y = currentOffset.y = 0f;
        return Vector3.Distance(solvedOffset, currentOffset) < maxDistance &&
               Quaternion.Angle(solvedRel, currentRel) < maxAngle;
    }

    /// <summary>Moves this key exactly into its solved spot relative to <paramref name="other"/>, keeping its height.</summary>
    public void SnapRelativeTo(PuzzleKey other)
    {
        Quaternion solvedRel = Quaternion.Inverse(other.SolvedRotation) * SolvedRotation;
        Vector3 solvedOffset = Quaternion.Inverse(other.SolvedRotation) * (SolvedPosition - other.SolvedPosition);
        solvedOffset.y = 0f;

        float height = transform.localPosition.y;
        Vector3 p = other.transform.localPosition + other.transform.localRotation * solvedOffset;
        p.y = height;
        transform.localPosition = p;
        transform.localRotation = other.transform.localRotation * solvedRel;
    }
}
