using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// 12/10: full-screen black fade above every other canvas (intro, shop move, ending).
// Built at runtime; nothing to place in the scene. While visible it also blocks clicks.
public static class YutScreenFader
{
    static Image image;

    public static float Alpha => image ? image.color.a : 0f;

    static void Ensure()
    {
        if (image) return;
        var go = new GameObject("YutScreenFader (runtime)");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;   // above the shop dialogue canvas (32000)
        go.AddComponent<GraphicRaycaster>();
        var black = new GameObject("Black", typeof(RectTransform));
        black.transform.SetParent(go.transform, false);
        var rect = (RectTransform)black.transform;
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
        image = black.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0f);
        image.enabled = false;
    }

    public static void Set(float alpha)
    {
        Ensure();
        alpha = Mathf.Clamp01(alpha);
        var c = image.color; c.a = alpha; image.color = c;
        image.enabled = alpha > 0.001f;
        image.raycastTarget = alpha > 0.01f;
    }

    public static void Clear() { if (image) Set(0f); }

    public static IEnumerator Fade(float to, float seconds)
    {
        Ensure();
        float from = Alpha;
        if (seconds <= 0f) { Set(to); yield break; }
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            Set(Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / seconds)));
            yield return null;
        }
        Set(to);
    }
}
