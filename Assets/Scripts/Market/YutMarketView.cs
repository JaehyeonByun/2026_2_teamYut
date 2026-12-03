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
    public float rayDistance = 30f;
    Action<int> choose;
    string fullText = "";
    string[] descriptions;
    float openedAt, speed = 32, readingSeconds = .6f;
    bool open, worldSelection, committed;
    public bool Ready => isActiveAndEnabled && renderCamera && dialogueRoot && titleText && dialogueText && detailsText
        && slots != null && slots.Length == 3 && Array.TrueForAll(slots, s => s && s.hitArea)
        && choiceButtons != null && choiceButtons.Length >= 3 && Array.TrueForAll(choiceButtons, b => b)
        && choiceLabels != null && choiceLabels.Length >= 3 && Array.TrueForAll(choiceLabels, t => t);

    public void Present(string title, string line, string[] choices, Action<int> callback,
        YutMarketSettings settings, bool useWorld, int[] picks = null)
    {
        open = true; committed = false; worldSelection = useWorld;
        choose = callback; descriptions = choices;
        speed = Mathf.Max(1, settings.charactersPerSecond);
        readingSeconds = Mathf.Max(0, settings.minimumReadingSeconds);
        openedAt = Time.unscaledTime; fullText = line;
        dialogueRoot.SetActive(true); titleText.text = title;
        dialogueText.supportRichText = false; dialogueText.text = "";
        detailsText.text = useWorld ? "상품에 마우스를 올려 효과를 확인하고 클릭하세요.\n선택하지 않은 상품 하나는 상대가 가져갑니다." : "";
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
        choose?.Invoke(index);
    }
    public void MarkTaken(int slot)
    {
        if (slot >= 0 && slot < slots.Length) slots[slot].Clear();
    }
    public void Close()
    {
        open = false; choose = null; committed = false;
        if (dialogueRoot) dialogueRoot.SetActive(false);
        if (slots != null) foreach (var slot in slots) if (slot) slot.Clear();
    }
    void Awake() { Close(); }
    void OnDisable() { Close(); }
    void Update()
    {
        if (!open) return;
        int count = Mathf.Min(fullText.Length, Mathf.FloorToInt((Time.unscaledTime - openedAt) * speed));
        dialogueText.text = fullText.Substring(0, count);
        foreach (var b in choiceButtons) b.interactable = CanSelect;
        if (!worldSelection || committed || !renderCamera) return;
        foreach (var slot in slots) slot.SetHighlight(false);
        if (EventSystem.current && EventSystem.current.IsPointerOverGameObject()) return;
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
            return;
        var target = hit.collider.GetComponentInParent<YutShopSlot>();
        for (int i = 0; i < slots.Length; i++)
        {
            if (target != slots[i]) continue;
            target.SetHighlight(true); detailsText.text = descriptions[i];
            if (pressed) Select(i);
            return;
        }
#endif
    }
}
