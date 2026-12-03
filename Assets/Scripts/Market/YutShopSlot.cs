using UnityEngine;

public sealed class YutShopSlot : MonoBehaviour
{
    public Transform visualAnchor;
    public GameObject placeholder;
    public GameObject highlight;
    public Collider hitArea;
    GameObject instance;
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
