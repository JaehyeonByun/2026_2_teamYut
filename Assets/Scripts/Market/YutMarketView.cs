using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Scene-authored objects. Layout, palette, camera and goods remain editable in the Inspector.
public sealed class YutMarketView : MonoBehaviour
{
    public Camera renderCamera;
    public YutShopSlot[] slots = new YutShopSlot[3];
    public GameObject dialogueRoot;
    public Text titleText, dialogueText, detailsText;
    public Button[] choiceButtons = new Button[3];
    public Text[] choiceLabels = new Text[3];
    public LayerMask pointerMask = ~0;
    [Tooltip("Hand pointer shown above the hovered goods. Empty = Resources/YutHandPointer.")]
    public Texture2D pointerTexture;
    [Tooltip("Pointer height in reference pixels (1280x720 canvas).")]
    [Min(10f)] public float pointerHeight = 96f;
    [Tooltip("12/9: pointer size multiplier (1.5 = one and a half times the base height).")]
    [Min(.1f)] public float pointerSize = 1.5f;
    [Tooltip("12/9: spacing between the three goods, as a share of the spacing set in the scene (1 = unchanged).")]
    [Range(.4f, 1.2f)] public float slotSpacing = .8f;
    [Tooltip("12/9: how far the hand bobs up and down above the goods (reference pixels) and how fast.")]
    [Min(0f)] public float pointerBob = 20f;
    [Min(0f)] public float pointerBobSpeed = 4f;
    [Tooltip("12/6: while choosing goods, hide the dialogue box this many seconds after its text finishes typing.")]
    [Min(0f)] public float hideDialogueAfterTyped = .5f;
    public float rayDistance = 30f;
    Action<int> choose;
    string fullText = "";
    string[] descriptions;
    float openedAt, speed = 32, readingSeconds = .6f;
    bool open, worldSelection, committed, dialogueHidden;
    // Hover tooltip for goods (built at runtime, screen overlay).
    GameObject tipRoot; RectTransform tipPanel; Text tipText; Canvas tipCanvas;
    // Hand pointer above the hovered goods (12/6, art by the user). Fingertip is near the bottom-left.
    GameObject pointerRoot; RectTransform pointerRect; Canvas pointerCanvas;
    static readonly Vector2 PointerTip = new Vector2(.39f, 0f);   // 12/9: image now has a 5 px black outline
    public bool Ready => isActiveAndEnabled && renderCamera && dialogueRoot && titleText && dialogueText && detailsText
        && slots != null && slots.Length == 3 && Array.TrueForAll(slots, s => s && s.hitArea)
        && choiceButtons != null && choiceButtons.Length >= 3 && Array.TrueForAll(choiceButtons, b => b)
        && choiceLabels != null && choiceLabels.Length >= 3 && Array.TrueForAll(choiceLabels, t => t);

    public void Present(string title, string line, string[] choices, Action<int> callback,
        YutMarketSettings settings, bool useWorld, int[] picks = null)
    {
        open = true; committed = false; worldSelection = useWorld; dialogueHidden = false;
        HideTip();
        choose = callback; descriptions = choices;
        speed = Mathf.Max(1, settings.charactersPerSecond);
        readingSeconds = Mathf.Max(0, settings.minimumReadingSeconds);
        openedAt = Time.unscaledTime; fullText = line;
        dialogueRoot.SetActive(true); titleText.text = title;
        dialogueText.supportRichText = false; dialogueText.text = "";
        detailsText.text = useWorld ? "상품에 마우스를 올리면 효과가 보입니다. 마음에 드는 것을 클릭하세요." : "";
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            int index = i;
            choiceButtons[i].onClick.RemoveAllListeners();
            choiceButtons[i].gameObject.SetActive(!useWorld && i < choices.Length);
            if (i < choices.Length) choiceLabels[i].text = choices[i];
            choiceButtons[i].onClick.AddListener(() => Select(index));
        }
        if (useWorld && picks != null)
            for (int i = 0; i < 3; i++) slots[i].Present(settings.GetItem(picks[i]).visualPrefab);
    }
    bool CanSelect => open && !committed && Time.unscaledTime - openedAt >= Mathf.Max(readingSeconds, fullText.Length / speed);
    public void Select(int index)
    {
        if (!CanSelect || index < 0 || index >= descriptions.Length) return;
        committed = true;
        foreach (var b in choiceButtons) b.interactable = false;
        HideTip();
        choose?.Invoke(index);
    }
    public void MarkTaken(int slot)
    {
        if (slot >= 0 && slot < slots.Length) slots[slot].Clear();
    }
    public void Close()
    {
        open = false; choose = null; committed = false;
        HideTip();
        if (dialogueRoot) dialogueRoot.SetActive(false);
        if (slots != null) foreach (var slot in slots) if (slot) slot.Clear();
    }
    void Awake()
    {
        Close();
        // Pull the three goods toward the middle one (scene positions stay as authored in the editor).
        if (slots != null && slots.Length == 3 && slots[1] && !Mathf.Approximately(slotSpacing, 1f))
        {
            float cx = slots[1].transform.localPosition.x;
            foreach (var s in new[] { slots[0], slots[2] })
            {
                if (!s || s.transform.parent != slots[1].transform.parent) continue;
                var p = s.transform.localPosition;
                p.x = cx + (p.x - cx) * slotSpacing;
                s.transform.localPosition = p;
            }
        }
    }
    void OnDisable() { Close(); }
    void Update()
    {
        if (!open) return;
        int count = Mathf.Min(fullText.Length, Mathf.FloorToInt((Time.unscaledTime - openedAt) * speed));
        dialogueText.text = fullText.Substring(0, count);
        foreach (var b in choiceButtons) b.interactable = CanSelect;
        if (!worldSelection || committed || !renderCamera) { HideTip(); return; }
        // 12/6: once the greeting has been typed out, put the dialogue away so the goods are in view.
        if (!dialogueHidden && count >= fullText.Length
            && Time.unscaledTime - openedAt >= fullText.Length / speed + hideDialogueAfterTyped)
        { dialogueHidden = true; dialogueRoot.SetActive(false); }
        foreach (var slot in slots) slot.SetHighlight(false);
        if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) { HideTip(); return; }
        Vector2 position; bool pressed;
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current == null) return;
        position = Mouse.current.position.ReadValue(); pressed = Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        position = Input.mousePosition; pressed = Input.GetMouseButtonDown(0);
#else
        return;
#endif
#if ENABLE_INPUT_SYSTEM || ENABLE_LEGACY_INPUT_MANAGER
        if (!Physics.Raycast(renderCamera.ScreenPointToRay(position), out var hit, rayDistance, pointerMask, QueryTriggerInteraction.Collide))
        { HideTip(); return; }
        var target = hit.collider.GetComponentInParent<YutShopSlot>();
        for (int i = 0; i < slots.Length; i++)
        {
            if (target != slots[i]) continue;
            target.SetHighlight(true); detailsText.text = descriptions[i];
            ShowTip(descriptions[i], position);
            ShowPointer(target);
            if (pressed) Select(i);
            return;
        }
        HideTip();
#endif
    }

    void ShowTip(string text, Vector2 screen)
    {
        if (!tipRoot) BuildTip();
        tipRoot.SetActive(true);
        tipText.text = text;
        // Panel sits above-right of the cursor and stays fully on screen.
        float k = tipCanvas.scaleFactor > 0 ? tipCanvas.scaleFactor : 1f;
        Vector2 size = tipPanel.sizeDelta * k;
        float x = Mathf.Clamp(screen.x + 24f * k, 8f, Screen.width - size.x - 8f);
        float y = Mathf.Clamp(screen.y + 24f * k, 8f, Screen.height - size.y - 8f);
        tipPanel.position = new Vector3(x, y, 0f);
    }
    void HideTip() { if (tipRoot) tipRoot.SetActive(false); HidePointer(); }
    void HidePointer() { if (pointerRoot) pointerRoot.SetActive(false); }
    // Puts the hand above the top of the hovered goods (item and its slot collider), bobbing gently.
    void ShowPointer(YutShopSlot slot)
    {
        if (!pointerRoot && !BuildPointer()) return;
        Bounds b = slot.hitArea ? slot.hitArea.bounds : new Bounds(slot.transform.position, Vector3.zero);
        if (slot.visualAnchor)
            foreach (var r in slot.visualAnchor.GetComponentsInChildren<Renderer>())
                if (r.enabled && r.gameObject.activeInHierarchy) b.Encapsulate(r.bounds);
        Vector3 top = new Vector3(b.center.x, b.max.y, b.center.z);
        Vector3 screen = renderCamera.WorldToScreenPoint(top);
        if (screen.z <= 0f) { HidePointer(); return; }
        float k = pointerCanvas.scaleFactor > 0 ? pointerCanvas.scaleFactor : 1f;
        float bob = pointerBob * .5f * (1f + Mathf.Sin(Time.unscaledTime * pointerBobSpeed)) * k;
        pointerRoot.SetActive(true);
        pointerRect.position = new Vector3(screen.x, screen.y + 10f * k + bob, 0f);
    }
    bool BuildPointer()
    {
        var tex = pointerTexture ? pointerTexture : Resources.Load<Texture2D>("YutHandPointer");
        if (!tex) return false;
        pointerRoot = new GameObject("Shop Hover Pointer", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        pointerRoot.transform.SetParent(transform, false);
        pointerCanvas = pointerRoot.GetComponent<Canvas>();
        pointerCanvas.renderMode = RenderMode.ScreenSpaceOverlay; pointerCanvas.sortingOrder = 79;
        var scaler = pointerRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = .5f;
        var go = new GameObject("Hand", typeof(RectTransform), typeof(RawImage));
        go.transform.SetParent(pointerRoot.transform, false);
        pointerRect = (RectTransform)go.transform;
        pointerRect.anchorMin = pointerRect.anchorMax = Vector2.zero; pointerRect.pivot = PointerTip;
        float ph = pointerHeight * pointerSize;
        pointerRect.sizeDelta = new Vector2(ph * tex.width / Mathf.Max(1, tex.height), ph);
        var raw = go.GetComponent<RawImage>(); raw.texture = tex; raw.raycastTarget = false;
        pointerRoot.SetActive(false);
        return true;
    }
    void BuildTip()
    {
        tipRoot = new GameObject("Shop Item Tooltip", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        tipRoot.transform.SetParent(transform, false);
        tipCanvas = tipRoot.GetComponent<Canvas>();
        tipCanvas.renderMode = RenderMode.ScreenSpaceOverlay; tipCanvas.sortingOrder = 80;
        var scaler = tipRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = .5f;
        var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(tipRoot.transform, false);
        tipPanel = (RectTransform)panel.transform;
        tipPanel.anchorMin = tipPanel.anchorMax = Vector2.zero; tipPanel.pivot = Vector2.zero;
        tipPanel.sizeDelta = new Vector2(330, 96);
        var img = panel.GetComponent<Image>(); img.color = new Color(.08f, .055f, .06f, .94f); img.raycastTarget = false;
        var label = new GameObject("Text", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(panel.transform, false);
        var lr = (RectTransform)label.transform;
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = new Vector2(14, 10); lr.offsetMax = new Vector2(-14, -10);
        tipText = label.GetComponent<Text>();
        tipText.font = YutFontSettings.ResolveSource();
        if (!tipText.font) tipText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tipText.fontSize = 20; tipText.resizeTextForBestFit = true; tipText.resizeTextMinSize = 12; tipText.resizeTextMaxSize = 20;
        tipText.color = new Color(1f, .94f, .82f); tipText.alignment = TextAnchor.MiddleLeft;
        tipText.supportRichText = false; tipText.raycastTarget = false;
        tipRoot.SetActive(false);
    }
}
