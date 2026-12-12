using UnityEngine;
using UnityEngine.UI;

public class Crosshair : MonoBehaviour
{
    [SerializeField] private float size = 15f;

    private GameObject canvasObject;

    private void Start()
    {
        canvasObject = new GameObject("CrosshairCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject dot = new GameObject("Dot", typeof(RectTransform), typeof(Image));
        dot.transform.SetParent(canvasObject.transform, false);
        ((RectTransform)dot.transform).sizeDelta = new Vector2(size, size);

        Image image = dot.GetComponent<Image>();
        image.sprite = CreateCircle();
        image.raycastTarget = false;
    }

    private void Update()
    {
        canvasObject.SetActive(Cursor.lockState == CursorLockMode.Locked);
    }

    private static Sprite CreateCircle()
    {
        const int resolution = 64;
        float radius = resolution / 2f;
        float innerRadius = radius * 0.65f;   // white fill; the rest of the radius is the black border

        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, true);
        texture.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius, radius));
                Color fill = Color.Lerp(Color.white, Color.black, Mathf.Clamp01(distance - innerRadius));
                fill.a = Mathf.Clamp01(radius - distance);
                texture.SetPixel(x, y, fill);
            }
        }

        texture.Apply(true);
        return Sprite.Create(texture, new Rect(0f, 0f, resolution, resolution), new Vector2(0.5f, 0.5f));
    }
}