using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Shows each side's owned items on the table, one object per slot (4 per side by default).
// Slot anchors are ordinary scene Transforms: move them freely. Objects created here live under a
// runtime-only child of each anchor and are replaced on every Refresh.
// Hovering an owned item shows its effect in a large tooltip (12/4). Item colliders are triggers on
// the Ignore Raycast layer, so they never block board, piece or shop clicks.
[DisallowMultipleComponent]
public sealed class YutItemTray : MonoBehaviour
{
    [Tooltip("Player's item slots, in fill order.")]
    public Transform[] playerSlots = new Transform[4];
    [Tooltip("Opponent's item slots, in fill order.")]
    public Transform[] opponentSlots = new Transform[4];
    [Min(.02f)] public float placeholderSize = .11f;
    [Tooltip("12/11: size of the goods pictures on the table (1.5 = one and a half times).")]
    [Min(.1f)] public float tableItemScale = 1.5f;
    public Color[] itemColors =
    {
        new Color(.12f, .12f, .14f), new Color(.80f, .72f, .55f), new Color(.92f, .86f, .66f),
        new Color(.72f, .16f, .14f), new Color(.18f, .42f, .38f), new Color(1f, .58f, .28f)
    };
    [Header("Hover tooltip")]
    [Tooltip("Size as a fraction of the screen.")]
    public Vector2 tooltipSize = new Vector2(.34f, .30f);
    [Tooltip("12/11: the box is this share of tooltipSize (smaller box, dialogue font).")]
    [Range(.3f, 1.5f)] public float tooltipScale = .72f;
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly Dictionary<Collider, (bool player, int id)> hoverables = new Dictionary<Collider, (bool, int)>();
    MaterialPropertyBlock block;
    YutMarketSettings lastSettings;
    IReadOnlyList<int> playerHeld, opponentHeld;
    GameObject tooltip; RectTransform tooltipPanel; Text tooltipTitle, tooltipBody, tooltipFooter;
    const int IgnoreRaycastLayer = 2;

    public void Refresh(IReadOnlyList<int> player, IReadOnlyList<int> opponent, YutMarketSettings settings)
    {
        Clear();
        lastSettings = settings; playerHeld = player; opponentHeld = opponent;
        Fill(playerSlots, player, settings, true);
        Fill(opponentSlots, opponent, settings, false);
    }
    public void Clear()
    {
        foreach (var g in spawned) if (g) Destroy(g);
        spawned.Clear(); hoverables.Clear();
        HideTooltip();
    }
    void OnDisable() => Clear();
    void OnDestroy() { if (tooltip) Destroy(tooltip); }

    void Fill(Transform[] slots, IReadOnlyList<int> items, YutMarketSettings settings, bool player)
    {
        if (slots == null || items == null) return;
        for (int i = 0; i < items.Count && i < slots.Length; i++)
        {
            if (!slots[i]) continue;
            int id = items[i];
            var prefab = settings ? settings.GetItem(id).visualPrefab : null;
            var g = prefab ? Instantiate(prefab) : Placeholder(id);
            g.name = "Owned " + (settings ? settings.GetItem(id).title : id.ToString()) + " (runtime)";
            g.hideFlags = HideFlags.DontSave;
            g.transform.SetParent(slots[i], false);
            g.transform.localScale *= tableItemScale;
            spawned.Add(g);
            MakeHoverable(g, player, id);
        }
    }

    GameObject Placeholder(int id)
    {
        PrimitiveType type; Vector3 size;
        switch (id)
        {
            case 0: type = PrimitiveType.Cube; size = new Vector3(.45f, 1f, .45f); break;     // 숯먹
            case 1: type = PrimitiveType.Capsule; size = new Vector3(.35f, .8f, .35f); break;  // 매듭끈
            case 2: type = PrimitiveType.Sphere; size = Vector3.one * .8f; break;              // 밀랍 구슬
            case 3: type = PrimitiveType.Cylinder; size = new Vector3(.75f, .5f, .75f); break; // 붉은 인장
            case 4: type = PrimitiveType.Sphere; size = new Vector3(.9f, .7f, .9f); break;     // 먹빛 옥
            default: type = PrimitiveType.Capsule; size = new Vector3(.3f, .9f, .3f); break;   // 혼불 심지
        }
        var g = GameObject.CreatePrimitive(type);
        g.transform.localScale = size * placeholderSize;
        g.transform.localPosition = Vector3.up * (size.y * placeholderSize * (type == PrimitiveType.Cube || type == PrimitiveType.Sphere ? .5f : 1f));
        block ??= new MaterialPropertyBlock();
        var r = g.GetComponent<Renderer>();
        // 12/10: 11 goods now; ids past the Inspector palette get a colour of their own.
        Color c = id >= 0 && id < itemColors.Length && id < 6 ? itemColors[id] : Color.HSVToRGB((id * .137f) % 1f, .55f, .8f);
        r.GetPropertyBlock(block); block.SetColor("_BaseColor", c); block.SetColor("_Color", c); r.SetPropertyBlock(block);
        return g;
    }

    void MakeHoverable(GameObject g, bool player, int id)
    {
        var colliders = g.GetComponentsInChildren<Collider>();
        if (colliders.Length == 0)
        {
            var box = g.AddComponent<BoxCollider>();
            var renderers = g.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
                box.center = g.transform.InverseTransformPoint(b.center);
                var s = g.transform.lossyScale;
                box.size = new Vector3(b.size.x / Mathf.Max(1e-4f, Mathf.Abs(s.x)), b.size.y / Mathf.Max(1e-4f, Mathf.Abs(s.y)), b.size.z / Mathf.Max(1e-4f, Mathf.Abs(s.z)));
            }
            colliders = new Collider[] { box };
        }
        foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = IgnoreRaycastLayer;
        foreach (var c in colliders) { c.isTrigger = true; hoverables[c] = (player, id); }
    }

    void Update()
    {
        if (hoverables.Count == 0 || !lastSettings) { HideTooltip(); return; }
        var cam = Camera.main;
        if (!cam || !ReadMouse(out var mouse) || !cam.pixelRect.Contains(mouse)
            || (EventSystem.current && EventSystem.current.IsPointerOverGameObject())) { HideTooltip(); return; }
        if (!Physics.Raycast(cam.ScreenPointToRay(mouse), out var hit, 50f, 1 << IgnoreRaycastLayer, QueryTriggerInteraction.Collide)
            || !hoverables.TryGetValue(hit.collider, out var item)) { HideTooltip(); return; }
        ShowTooltip(item.player, item.id, mouse);
    }

    void ShowTooltip(bool player, int id, Vector2 mouse)
    {
        if (!tooltip) BuildTooltip();
        var info = lastSettings.GetItem(id);
        string[] lines = lastSettings.Describe(id).Split('\n');
        int count = 0; var held = player ? playerHeld : opponentHeld;
        if (held != null) foreach (int h in held) if (h == id) count++;
        tooltipTitle.text = lines.Length > 0 ? lines[0] : info.title;
        tooltipBody.text = lines.Length > 1 ? string.Join("\n", lines, 1, lines.Length - 1).Trim('\n') : "";   // 12/10: name, blank line, effect
        tooltipFooter.text = (player ? "내 물건" : "도깨비의 물건") + $"  ·  보유 {count}개";
        tooltip.SetActive(true);
        // Next to the cursor, flipped and clamped so the panel always stays on screen.
        var canvasRect = (RectTransform)tooltip.transform;
        Vector2 size = new Vector2(canvasRect.rect.width * tooltipSize.x, canvasRect.rect.height * tooltipSize.y) * tooltipScale;
        tooltipPanel.sizeDelta = size;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, mouse, null, out var local);
        Vector2 half = canvasRect.rect.size * .5f, offset = new Vector2(28, -28);
        Vector2 pos = local + offset;
        if (pos.x + size.x > half.x) pos.x = local.x - offset.x - size.x;
        if (pos.y - size.y < -half.y) pos.y = local.y - offset.y + size.y;
        pos.x = Mathf.Clamp(pos.x, -half.x, half.x - size.x); pos.y = Mathf.Clamp(pos.y, -half.y + size.y, half.y);
        tooltipPanel.anchoredPosition = pos;
    }
    void HideTooltip() { if (tooltip && tooltip.activeSelf) tooltip.SetActive(false); }

    void BuildTooltip()
    {
        // 12/11: same font as the story dialogue (the UI renewal font when the skin is on).
        var font = YutUiSkin.Active ? YutUiSkin.Active.UiFont : null;
        if (!font) font = YutFontSettings.ResolveSource();
        if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        tooltip = new GameObject("Item Tooltip (runtime)", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        tooltip.hideFlags = HideFlags.DontSave;
        var canvas = tooltip.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 75;
        var scaler = tooltip.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        tooltipPanel = (RectTransform)new GameObject("Panel", typeof(RectTransform), typeof(Image)).transform;
        tooltipPanel.SetParent(tooltip.transform, false);
        tooltipPanel.anchorMin = tooltipPanel.anchorMax = new Vector2(.5f, .5f); tooltipPanel.pivot = new Vector2(0, 1);
        var bg = tooltipPanel.GetComponent<Image>(); bg.color = new Color(.07f, .06f, .07f, .93f); bg.raycastTarget = false;
        tooltipTitle = TipText(tooltipPanel, font, 30, new Vector2(.06f, .76f), new Vector2(.94f, .95f), new Color(1f, .93f, .78f));
        tooltipBody = TipText(tooltipPanel, font, 24, new Vector2(.06f, .22f), new Vector2(.94f, .76f), new Color(.92f, .90f, .86f));
        tooltipFooter = TipText(tooltipPanel, font, 20, new Vector2(.06f, .04f), new Vector2(.94f, .2f), new Color(.62f, .86f, .78f));
        tooltip.SetActive(false);
    }
    static Text TipText(Transform parent, Font font, int size, Vector2 lo, Vector2 hi, Color color)
    {
        var r = (RectTransform)new GameObject("Text", typeof(RectTransform), typeof(Text)).transform;
        r.SetParent(parent, false); r.anchorMin = lo; r.anchorMax = hi; r.offsetMin = r.offsetMax = Vector2.zero;
        var t = r.GetComponent<Text>(); t.font = font; t.fontSize = size; t.color = color; t.raycastTarget = false;
        t.alignment = TextAnchor.MiddleLeft; t.resizeTextForBestFit = true; t.resizeTextMinSize = 12; t.resizeTextMaxSize = size;
        return t;
    }
    static bool ReadMouse(out Vector2 position)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current; position = mouse == null ? Vector2.zero : mouse.position.ReadValue(); return mouse != null;
#elif ENABLE_LEGACY_INPUT_MANAGER
        position = Input.mousePosition; return Input.mousePresent;
#else
        position = Vector2.zero; return false;
#endif
    }

#if UNITY_EDITOR
    void OnDrawGizmos()
    {
        Gizmos.color = new Color(.4f, 1f, .8f, .8f);
        if (playerSlots != null) foreach (var s in playerSlots) if (s) Gizmos.DrawWireCube(s.position + Vector3.up * .04f, new Vector3(.16f, .08f, .16f));
        Gizmos.color = new Color(1f, .6f, .4f, .8f);
        if (opponentSlots != null) foreach (var s in opponentSlots) if (s) Gizmos.DrawWireCube(s.position + Vector3.up * .04f, new Vector3(.16f, .08f, .16f));
    }
#endif
}
