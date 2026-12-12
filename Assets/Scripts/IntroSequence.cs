using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Opening of a run: fade in from black as the player wakes, "Where am I?" at the bottom of the screen,
/// then the title in the center, then everything fades away. Creates itself; GameController calls Play().
/// </summary>
public class IntroSequence : MonoBehaviour
{
    private const string Subtitle = "Where am I?";
    private const string Title = "VIGIL";

    private Image black;
    private TMP_Text subtitle;
    private TMP_Text title;

    public static void Play()
    {
        GameObject go = new GameObject("Intro Sequence");
        IntroSequence intro = go.AddComponent<IntroSequence>();
        intro.Build();
        intro.StartCoroutine(intro.Run());
    }

    private IEnumerator Run()
    {
        yield return new WaitForSecondsRealtime(1f);
        yield return Fade(a => black.color = new Color(0f, 0f, 0f, a), 1f, 0f, 3f);

        yield return Fade(a => subtitle.alpha = a, 0f, 1f, 0.6f);
        yield return new WaitForSecondsRealtime(2.5f);
        yield return Fade(a => subtitle.alpha = a, 1f, 0f, 0.6f);

        yield return new WaitForSecondsRealtime(0.5f);
        yield return ShowTitle();

        Destroy(gameObject);
    }

    private IEnumerator ShowTitle()
    {
        // Stutters on like a failing bulb. Steps are 0.35 s apart to stay under 3 flashes a second (photosensitivity).
        foreach (float alpha in new[] { 0.4f, 0.05f, 0.7f, 0.15f, 1f })
        {
            title.alpha = alpha;
            yield return new WaitForSecondsRealtime(0.35f);
        }

        // Then it slowly creeps toward the player while it holds and fades.
        const float hold = 2.5f, fadeOut = 2f;
        for (float elapsed = 0f; elapsed < hold + fadeOut; elapsed += Time.unscaledDeltaTime)
        {
            title.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, 1.08f, elapsed / (hold + fadeOut));
            title.alpha = elapsed < hold ? 1f : 1f - (elapsed - hold) / fadeOut;
            yield return null;
        }
        title.alpha = 0f;
    }

    private static IEnumerator Fade(System.Action<float> apply, float from, float to, float duration)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            apply(Mathf.Lerp(from, to, elapsed / duration));
            yield return null;
        }
        apply(to);
    }

    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;   // over the clock (300) and inspect view (500), under ScreenFader (1000)

        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject blackObject = new GameObject("Black", typeof(RectTransform), typeof(Image));
        blackObject.transform.SetParent(transform, false);
        Stretch((RectTransform)blackObject.transform);
        black = blackObject.GetComponent<Image>();
        black.color = Color.black;
        black.raycastTarget = false;

        subtitle = CreateText("Subtitle", Subtitle, 48f, FontStyles.Italic);
        RectTransform subtitleRect = subtitle.rectTransform;
        subtitleRect.anchorMin = new Vector2(0f, 0f);
        subtitleRect.anchorMax = new Vector2(1f, 0f);
        subtitleRect.pivot = new Vector2(0.5f, 0f);
        subtitleRect.anchoredPosition = new Vector2(0f, 80f);
        subtitleRect.sizeDelta = new Vector2(0f, 80f);

        title = CreateText("Title", Title, 160f, FontStyles.Bold);
        title.characterSpacing = 20f;
        title.color = new Color(0.6f, 0.02f, 0.02f);
        title.alpha = 0f;
        Stretch(title.rectTransform);
    }

    private TMP_Text CreateText(string name, string content, float size, FontStyles style)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(transform, false);
        TextMeshProUGUI text = go.GetComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.outlineWidth = 0.2f;   // stays readable over bright parts of the room
        text.outlineColor = Color.black;
        text.raycastTarget = false;
        text.alpha = 0f;
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }
}
