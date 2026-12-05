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
    void Awake()
    {
        var b = transform.Find("DisplayBase");
        if (b && b.TryGetComponent(out Renderer r)) r.enabled = !hideBase;
    }
    public void Present(GameObject prefab)
    {
        Clear();
        if (placeholder) placeholder.SetActive(!prefab);
        if (prefab && visualAnchor) instance = Instantiate(prefab, visualAnchor, false);
        if (hitArea) hitArea.enabled = true;
    }
    public void SetHighlight(bool value) { if (highlight) highlight.SetActive(value); }
    public void Clear()
    {
        if (instance) { instance.SetActive(false); Destroy(instance); }
        instance = null;
        if (placeholder) placeholder.SetActive(false);
        if (hitArea) hitArea.enabled = false;
        SetHighlight(false);
    }
}
