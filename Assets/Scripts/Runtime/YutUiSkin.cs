using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 12/10 UI renewal ("hanji & lacquer"). Restyles the existing UI at runtime, so no prefab or scene
// UI is rewritten: remove this component (Tools > Yut Duel > UI > 4 Renewal Off) and the old look is back.
//  - Turn plate: hanji paper with ink text.        - Candle tally / coins: black-red lacquer with gold trim.
//  - Roll button: round red seal "던지기" that breathes while a throw is possible.
//  - View buttons: hanji tabs, selected = lacquer red.
//  - Shop dialogue: the same bottom black gradient + white text as the story dialogue; choices on hanji tabs.
//  - Shop item tooltip: hanji paper.
// Sprites: Assets/YutUI/Resources/YutUiRenewal. Font: Gowun Batang Bold (falls back to the Yut font).
[DisallowMultipleComponent]
public sealed class YutUiSkin : MonoBehaviour
{
    public static YutUiSkin Active { get; private set; }

    [Header("Colours")]
    public Color ink = new Color(.14f, .10f, .09f);
    public Color ivory = new Color(.97f, .94f, .87f);
    public Color gold = new Color(.90f, .74f, .45f);
    public Color tabNormal = Color.white;
    public Color tabSelected = new Color(.42f, .13f, .15f);
    [Header("Roll button")]
    public Vector2 rollSize = new Vector2(150, 150);
    public string rollLabel = "던지기";
    [Tooltip("Gentle size pulse while a throw is possible.")]
    public float rollPulse = .045f;

    public Sprite Paper { get; private set; }
    public Sprite Lacquer { get; private set; }
    public Sprite Tab { get; private set; }
    public Sprite Seal { get; private set; }
    public Sprite Gradient { get; private set; }
    public Font UiFont { get; private set; }

    readonly HashSet<Object> done = new HashSet<Object>();
    float nextScan;
    Button roll; RectTransform rollRect; Vector3 rollScale = Vector3.one;

    void OnEnable()
    {
        Active = this;
        Load();
    }
    void OnDisable() { if (Active == this) Active = null; }

    void Load()
    {
        Paper = LoadSprite("ui2_paper_panel", 44);
        Lacquer = LoadSprite("ui2_lacquer_panel", 44);
        Tab = LoadSprite("ui2_paper_tab", 36);
        Seal = LoadSprite("ui2_seal_button", 0);
        Gradient = LoadSprite("ui2_bottom_gradient", 0);
        UiFont = Resources.Load<Font>("YutSoulResultUI/GowunBatang-Bold");
        if (!UiFont) UiFont = YutFontSettings.ResolveSource();
    }
    static Sprite LoadSprite(string name, float border)
    {
        var s = Resources.Load<Sprite>("YutUiRenewal/" + name);
        if (s) return s;
        var tex = Resources.Load<Texture2D>("YutUiRenewal/" + name);
        if (!tex) { Debug.LogWarning("UI skin: missing Resources/YutUiRenewal/" + name); return null; }
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    void LateUpdate()
    {
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + .5f;   // UI made at runtime (view buttons, tooltips) is picked up later
            SkinHud();
            SkinRoll();
            SkinShop();
        }
        if (roll && rollRect)
        {
            float k = roll.interactable ? 1f + rollPulse * (.5f + .5f * Mathf.Sin(Time.unscaledTime * 3.2f)) : 1f;
            rollRect.localScale = rollScale * k;
        }
    }

    void SkinHud()
    {
        var hud = FindFirstObjectByType<YutDraftHud>(FindObjectsInactive.Include);
        if (!hud || !done.Add(hud)) return;
        if (hud.turnLabel)
        {
            Sliced(hud.turnLabel.transform.parent ? hud.turnLabel.transform.parent.GetComponent<Image>() : null, Paper);
            hud.turnLabel.color = ink; SetFont(hud.turnLabel);
        }
        if (hud.candles != null && hud.candles.Length > 0 && hud.candles[0] && hud.candles[0].transform.parent)
            Sliced(hud.candles[0].transform.parent.GetComponent<Image>(), Lacquer);
        if (hud.candleResults != null)
            foreach (var t in hud.candleResults) if (t) { t.color = ivory; SetFont(t); }
        if (hud.coinText)
        {
            Sliced(hud.coinText.transform.parent ? hud.coinText.transform.parent.GetComponent<Image>() : null, Lacquer);
            hud.coinText.color = gold; SetFont(hud.coinText);
        }
    }

    void SkinRoll()
    {
        if (roll) return;
        var go = GameObject.Find("Button_Roll");
        if (!go || !go.TryGetComponent(out roll)) return;
        rollRect = (RectTransform)go.transform;
        var img = go.GetComponent<Image>();
        if (img && Seal) { img.sprite = Seal; img.type = Image.Type.Simple; img.preserveAspect = true; img.color = Color.white; }
        // Keep the bottom edge where it was, grow upwards.
        float bottom = rollRect.anchoredPosition.y - rollRect.sizeDelta.y * rollRect.pivot.y;
        rollRect.sizeDelta = rollSize;
        rollRect.anchoredPosition = new Vector2(rollRect.anchoredPosition.x, Mathf.Max(bottom, 24f) + rollSize.y * rollRect.pivot.y);
        rollScale = rollRect.localScale;
        foreach (var tmp in go.GetComponentsInChildren<TMPro.TMP_Text>(true)) tmp.enabled = false;
        var label = new GameObject("SkinLabel", typeof(RectTransform)).AddComponent<Text>();
        label.transform.SetParent(go.transform, false);
        var lr = label.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
        label.text = rollLabel; label.alignment = TextAnchor.MiddleCenter; label.color = ivory; label.fontSize = 34;
        label.font = UiFont ? UiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.raycastTarget = false;
        var sh = label.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(.25f, .04f, .03f, .9f); sh.effectDistance = new Vector2(2, -2);
        var c = roll.colors;
        c.normalColor = new Color(.94f, .94f, .94f); c.highlightedColor = Color.white; c.selectedColor = new Color(.94f, .94f, .94f);
        c.pressedColor = new Color(.78f, .72f, .70f); c.disabledColor = new Color(.5f, .46f, .46f, .8f);
        roll.colors = c;
    }

    void SkinShop()
    {
        var view = FindFirstObjectByType<YutMarketView>(FindObjectsInactive.Include);
        if (!view) return;
        if (done.Add(view) && view.dialogueRoot)
        {
            // 12/10: the view lays itself out per dialogue - story style (bottom gradient, white line, no
            // name) for shop talk, a hanji popup for the offers. Here: fonts and shadows only.
            foreach (var t in new[] { view.titleText, view.dialogueText, view.detailsText }) if (t) { SetFont(t); Shade(t); }
            if (view.choiceLabels != null) foreach (var l in view.choiceLabels) if (l) { SetFont(l); Shade(l); }
            view.stageStyle = true;
        }
        var tip = view.transform.Find("Shop Item Tooltip/Panel");
        if (tip && done.Add(tip))
        {
            Sliced(tip.GetComponent<Image>(), Paper);
            var t = tip.GetComponentInChildren<Text>(true);
            if (t) { t.color = ink; SetFont(t); }
            var r = (RectTransform)tip; r.sizeDelta = new Vector2(r.sizeDelta.x + 24, r.sizeDelta.y + 16);
        }
    }

    void Sliced(Image img, Sprite s)
    {
        if (!img || !s) return;
        img.sprite = s; img.type = Image.Type.Sliced; img.color = Color.white;
        img.pixelsPerUnitMultiplier = 1.6f;   // thinner ink border on small panels
    }
    void SetFont(Text t) { if (t && UiFont) t.font = UiFont; }
    static void Shade(Text t)
    {
        if (!t || t.GetComponent<Shadow>()) return;
        var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .85f); s.effectDistance = new Vector2(2, -2);
    }
}
