using UnityEngine;

public sealed class YutShopSlot : MonoBehaviour
{
    public Transform visualAnchor;
    public GameObject placeholder;
    public GameObject highlight;
    public Collider hitArea;
    [Tooltip("12/6: hide the slot's base mesh (child 'DisplayBase'). The click area stays.")]
    public bool hideBase = true;
    GameObject instance;
    [Tooltip("12/10 (2nd): glow under the goods on hover (the 'Highlight' object).")]
    public bool hoverGlow = true;
    [Tooltip("12/10: outline colour around the goods while the mouse is over them.")]
    public Color hoverOutline = new Color(1f, .86f, .42f);
    [Tooltip("Outline thickness as a share of the picture's size.")]
    [Range(.005f, .08f)] public float outlineWidth = .022f;
    [Tooltip("12/10: at start, lower the whole slot so the goods stand on the counter top (never raises it).")]
    public bool dropToCounter = true;
    void Awake()
    {
        var b = transform.Find("DisplayBase");
        if (b && b.TryGetComponent(out Renderer r)) r.enabled = !hideBase;
        if (highlight) highlight.SetActive(false);
        if (dropToCounter && visualAnchor && CounterTop(out float top))
        {
            float delta = top + .004f - visualAnchor.position.y;
            if (delta < 0f) transform.position += Vector3.up * delta;
        }
    }
    // Top of the shop counter (the 3D CounterTop, or the painted 2D counter if that is the one showing).
    static bool CounterTop(out float top)
    {
        top = 0f;
        var stage = GameObject.Find("ShopStage");
        if (!stage) return false;
        Transform c = stage.transform.Find("CounterTop");
        var cr = c ? c.GetComponent<Renderer>() : null;
        if (!cr || !cr.enabled) { var c2 = stage.transform.Find("Counter2D"); if (c2 && c2.gameObject.activeInHierarchy) c = c2; }
        if (!c || !c.TryGetComponent(out MeshFilter mf) || !mf.sharedMesh) return false;
        var bb = mf.sharedMesh.bounds; bool any = false;
        for (int i = 0; i < 8; i++)
        {
            var p = c.TransformPoint(bb.center + Vector3.Scale(bb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
            top = any ? Mathf.Max(top, p.y) : p.y; any = true;
        }
        return any;
    }
    public void Present(GameObject prefab)
    {
        Clear();
        if (placeholder) placeholder.SetActive(!prefab);
        if (prefab && visualAnchor) { instance = Instantiate(prefab, visualAnchor, false); FitToPlaceholder(); }
        if (hitArea) hitArea.enabled = true;
    }
    // 12/10: real-size item props (about 10 cm) are scaled to the placeholder's height in this slot.
    [Tooltip("Item height as a share of the placeholder's height.")]
    [Min(.1f)] public float fitHeight = 1.1f;
    void FitToPlaceholder()
    {
        if (!instance || !placeholder || !placeholder.TryGetComponent(out MeshFilter mf) || !mf.sharedMesh) return;
        float target = mf.sharedMesh.bounds.size.y * Mathf.Abs(placeholder.transform.lossyScale.y) * fitHeight;
        var renderers = instance.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0 || target <= 0f) return;
        var b = renderers[0].bounds; foreach (var r in renderers) b.Encapsulate(r.bounds);
        if (b.size.y > 1e-4f) instance.transform.localScale *= target / b.size.y;
    }
    public void SetHighlight(bool value)
    {
        if (highlight) highlight.SetActive(value && hoverGlow);
        hovered = value; RefreshOutline();
    }
    // A fixed outline (e.g. the opponent's pick); it wins over the hover colour.
    public void SetOutline(bool on, Color color) { fixedOutline = on; fixedColor = color; RefreshOutline(); }

    bool hovered, fixedOutline; Color fixedColor;
    GameObject outlineRoot; Material outlineMat;
    void RefreshOutline()
    {
        bool on = instance && (hovered || fixedOutline);
        if (on && !outlineRoot) BuildOutline();
        if (!outlineRoot) return;
        outlineRoot.SetActive(on);
        if (on && outlineMat) outlineMat.SetColor("_Color", fixedOutline ? fixedColor : hoverOutline);
    }
    // Eight copies of the picture drawn as a flat colour silhouette just behind it.
    void BuildOutline()
    {
        var sr = instance ? instance.GetComponentInChildren<SpriteRenderer>() : null;
        if (!sr || !sr.sprite) return;
        if (!outlineMat)
        {
            var shader = Shader.Find("Yut/Sprite Silhouette");
            if (!shader) { Debug.LogWarning("Shop outline: shader 'Yut/Sprite Silhouette' not found."); return; }
            outlineMat = new Material(shader);
        }
        outlineRoot = new GameObject("Outline");
        outlineRoot.transform.SetParent(sr.transform, false);
        var size = sr.sprite.bounds.size;
        float w = Mathf.Max(size.x, size.y) * outlineWidth;
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4f;
            var go = new GameObject("o" + i, typeof(SpriteRenderer));
            go.transform.SetParent(outlineRoot.transform, false);
            go.transform.localPosition = new Vector3(Mathf.Cos(a) * w, Mathf.Sin(a) * w, w * .05f);
            var r = go.GetComponent<SpriteRenderer>();
            r.sprite = sr.sprite; r.sharedMaterial = outlineMat;
            r.sortingLayerID = sr.sortingLayerID; r.sortingOrder = sr.sortingOrder - 1;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }
    void OnDestroy() { if (outlineMat) Destroy(outlineMat); }
    public void Clear()
    {
        hovered = fixedOutline = false; outlineRoot = null;   // the outline lives under the item and goes with it
        if (instance) { instance.SetActive(false); Destroy(instance); }
        instance = null;
        if (placeholder) placeholder.SetActive(false);
        if (hitArea) hitArea.enabled = false;
        SetHighlight(false);
    }
}
