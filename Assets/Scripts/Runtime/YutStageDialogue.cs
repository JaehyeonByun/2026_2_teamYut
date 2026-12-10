using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// 12/10: dialogue for the opening, the turn-order throw and the ending.
// Black gradient along the bottom of the screen with white lines only (no name, no box).
// Keys: Space / Enter / click = finish typing, then next line. Esc = skip the rules talk.
public static class YutStageDialogue
{
    public static float CharactersPerSecond = 32f;
    public static int LastChoice { get; private set; }
    public static bool Skipped { get; private set; }
    public static bool IsOpen => root && root.activeSelf;

    static GameObject root, hint;
    static RawImage shade;
    static Text bodyText;
    static readonly Button[] buttons = new Button[3];
    static readonly Text[] labels = new Text[3];
    static int picked = -1;
    static bool advance, skip;
    static Font font;
    static CanvasGroup group;
    static RectTransform shadeRect, lineRect;
    static Vector2 shadeBase, lineBase;

    // 12/10: slide the line down and fade the gradient out, then hide (used before a throw).
    public static IEnumerator Lower(float seconds = .3f)
    {
        if (!IsOpen) yield break;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / seconds);
            group.alpha = 1f - k;
            shadeRect.anchoredPosition = shadeBase + Vector2.down * (90f * k);
            lineRect.anchoredPosition = lineBase + Vector2.down * (60f * k);
            yield return null;
        }
        Hide();
    }
    static void ResetPose()
    {
        group.alpha = 1f;
        shadeRect.anchoredPosition = shadeBase;
        lineRect.anchoredPosition = lineBase;
    }

    public static void Hide() { if (root) { root.SetActive(false); ResetPose(); } }

    // A line that stays on screen without waiting (e.g. "throw now"). Clicks pass through to the game UI.
    public static void Show(string line)
    {
        Ensure();
        ResetPose();
        root.SetActive(true);
        shade.raycastTarget = false;
        hint.SetActive(false);
        foreach (var b in buttons) b.gameObject.SetActive(false);
        bodyText.text = line ?? "";
    }

    // choices: empty = continue on Space/Enter/click; autoSeconds > 0 (no choices) = also continue by itself.
    // allowSkip: Esc ends it and sets Skipped.
    public static IEnumerator Say(string line, float autoSeconds = 0f, bool allowSkip = false, params string[] choices)
    {
        Ensure();
        ResetPose();
        root.SetActive(true);
        shade.raycastTarget = true;          // clicking anywhere on the lower screen advances
        picked = -1; advance = false; skip = false; Skipped = false; LastChoice = -1;
        line = line ?? "";
        hint.SetActive(false);
        int n = choices == null ? 0 : Mathf.Min(3, choices.Length);
        foreach (var b in buttons) b.gameObject.SetActive(false);

        float shown = 0f;
        bodyText.text = "";
        while (shown < line.Length)
        {
            Poll(allowSkip);
            if (skip) { Skipped = true; yield break; }
            if (advance) break;
            shown += Time.unscaledDeltaTime * Mathf.Max(1f, CharactersPerSecond);
            bodyText.text = line.Substring(0, Mathf.Min(line.Length, (int)shown));
            yield return null;
        }
        bodyText.text = line;
        // The key/click that finished the typing must not also skip the line.
        yield return null;
        advance = false;

        for (int i = 0; i < n; i++)
        {
            labels[i].text = "▶ " + choices[i];
            ((RectTransform)buttons[i].transform).anchoredPosition = new Vector2((i - (n - 1) * .5f) * 220f, 22f);
            buttons[i].gameObject.SetActive(true);
        }
        hint.SetActive(n == 0 && autoSeconds <= 0f);
        float until = autoSeconds > 0f ? Time.unscaledTime + autoSeconds : float.MaxValue;
        var hintText = hint.GetComponent<Text>();
        while (true)
        {
            Poll(allowSkip);
            if (skip) { Skipped = true; yield break; }
            if (picked >= 0) { LastChoice = picked; break; }
            if (advance && n <= 1) { LastChoice = 0; break; }
            if (n == 0 && Time.unscaledTime >= until) { LastChoice = 0; break; }
            if (hint.activeSelf) hintText.color = new Color(1f, 1f, 1f, .35f + .55f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3f)));
            yield return null;
        }
        foreach (var b in buttons) b.gameObject.SetActive(false);
        hint.SetActive(false);
    }

    static void Poll(bool allowSkip)
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return;
        if (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame) advance = true;
        if (allowSkip && k.escapeKey.wasPressedThisFrame) skip = true;
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) advance = true;
        if (allowSkip && Input.GetKeyDown(KeyCode.Escape)) skip = true;
#endif
    }

    static void Ensure()
    {
        if (root) return;
        font = YutUiSkin.Active ? YutUiSkin.Active.UiFont : null;   // 12/10: renewal font when the skin is on
        if (!font) font = YutFontSettings.ResolveSource();
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        root = new GameObject("YutStageDialogue (runtime)");
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = .5f;
        root.AddComponent<GraphicRaycaster>();
        group = root.AddComponent<CanvasGroup>();

        // Bottom gradient: black at the bottom edge, clear at the top.
        shadeRect = Rect("Gradient", root.transform);
        shadeRect.anchorMin = new Vector2(0, 0); shadeRect.anchorMax = new Vector2(1, 0); shadeRect.pivot = new Vector2(.5f, 0);
        shadeRect.anchoredPosition = Vector2.zero; shadeRect.sizeDelta = new Vector2(0, 270);
        shade = shadeRect.gameObject.AddComponent<RawImage>();
        shade.texture = GradientTexture();
        shade.color = Color.white;
        var click = shadeRect.gameObject.AddComponent<Button>();
        click.transition = Selectable.Transition.None;
        click.navigation = new Navigation { mode = Navigation.Mode.None };
        click.onClick.AddListener(() => advance = true);

        // Line
        bodyText = MakeText("Line", root.transform, 28, TextAnchor.LowerCenter);
        var bodyRect = lineRect = (RectTransform)bodyText.transform;
        bodyRect.anchorMin = new Vector2(.5f, 0); bodyRect.anchorMax = new Vector2(.5f, 0); bodyRect.pivot = new Vector2(.5f, 0);
        bodyRect.anchoredPosition = new Vector2(0, 64); bodyRect.sizeDelta = new Vector2(1040, 120);
        bodyText.raycastTarget = false;
        var shadow = bodyText.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0, 0, 0, .9f); shadow.effectDistance = new Vector2(2, -2);

        // Continue mark under the line
        var hintText = MakeText("Next", root.transform, 18, TextAnchor.MiddleCenter);
        hintText.text = "▼";
        var hintRect = (RectTransform)hintText.transform;
        hintRect.anchorMin = hintRect.anchorMax = new Vector2(.5f, 0); hintRect.pivot = new Vector2(.5f, 0);
        hintRect.anchoredPosition = new Vector2(0, 30); hintRect.sizeDelta = new Vector2(40, 26);
        hintText.raycastTarget = false;
        hint = hintText.gameObject;

        // Choices: plain white text under the line, side by side
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            var b = Rect("Choice" + i, root.transform);
            b.anchorMin = b.anchorMax = new Vector2(.5f, 0); b.pivot = new Vector2(.5f, 0);
            b.sizeDelta = new Vector2(200, 40);
            var hit = b.gameObject.AddComponent<Image>(); hit.color = new Color(0, 0, 0, 0);
            buttons[i] = b.gameObject.AddComponent<Button>();
            buttons[i].navigation = new Navigation { mode = Navigation.Mode.None };
            buttons[i].onClick.AddListener(() => picked = index);
            labels[i] = MakeText("Label", b, 24, TextAnchor.MiddleCenter);
            var lr = (RectTransform)labels[i].transform;
            lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = Vector2.zero; lr.offsetMax = Vector2.zero;
            labels[i].raycastTarget = false;
            var ls = labels[i].gameObject.AddComponent<Shadow>(); ls.effectColor = new Color(0, 0, 0, .9f);
            buttons[i].targetGraphic = labels[i];
            var colors = buttons[i].colors;
            colors.normalColor = new Color(1, 1, 1, .8f); colors.highlightedColor = Color.white; colors.pressedColor = new Color(.8f, .8f, .8f);
            buttons[i].colors = colors;
            b.gameObject.SetActive(false);
        }

        shadeBase = shadeRect.anchoredPosition;
        lineBase = lineRect.anchoredPosition;
        root.SetActive(false);
    }

    // 12/10: the same gradient as a sprite, for the shop dialogue box.
    static Sprite gradientSprite;
    public static Sprite GradientSprite
    {
        get
        {
            if (!gradientSprite) { var t = GradientTexture(); gradientSprite = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, 0f), 100f); gradientSprite.name = "Stage dialogue gradient (runtime)"; }
            return gradientSprite;
        }
    }
    static Texture2D GradientTexture()
    {
        var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 64; y++)
        {
            float up = y / 63f;                       // 0 = bottom edge
            float a = .88f * (1f - Mathf.SmoothStep(0f, 1f, up));
            tex.SetPixel(0, y, new Color(0, 0, 0, a));
        }
        tex.Apply();
        return tex;
    }
    static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }
    static Text MakeText(string name, Transform parent, int size, TextAnchor anchor)
    {
        var t = Rect(name, parent).gameObject.AddComponent<Text>();
        t.font = font; t.fontSize = size; t.alignment = anchor; t.color = Color.white;
        t.supportRichText = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}
