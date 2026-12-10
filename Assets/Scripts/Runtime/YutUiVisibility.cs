using System.Collections.Generic;
using UnityEngine;

// 12/10: hides the screen HUD (turn plate, candles, coins, view buttons...) while story dialogue is
// on screen, and brings it back when play starts. Each top-level element under a screen canvas gets
// a CanvasGroup set to invisible, so nothing is destroyed or re-laid-out.
// Never hidden: the Roll button ("Button_Roll"), world-space canvases, the dialogue, the fade, the
// edge darkness and the shop's own dialogue canvas.
public static class YutUiVisibility
{
    static readonly HashSet<string> KeepCanvases = new HashSet<string>
    { "YutStageDialogue (runtime)", "YutScreenFader (runtime)", "EdgeDarknessCanvas", "ShopDialogueCanvas", "ThrowHands (runtime)", "ThrowThumbs (runtime)" };
    static readonly HashSet<string> KeepElements = new HashSet<string> { "Button_Roll", "EventSystem" };
    static readonly Dictionary<CanvasGroup, (float alpha, bool raycasts, bool interactable)> hidden
        = new Dictionary<CanvasGroup, (float, bool, bool)>();
    public static bool Hidden { get; private set; }

    public static void SetHidden(bool hide)
    {
        if (hide)
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!c || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace || KeepCanvases.Contains(c.name)) continue;
                foreach (Transform child in c.transform)
                {
                    if (KeepElements.Contains(child.name) || HoldsKept(child)) continue;
                    var g = child.GetComponent<CanvasGroup>();
                    if (!g) g = child.gameObject.AddComponent<CanvasGroup>();
                    if (!hidden.ContainsKey(g)) hidden[g] = (g.alpha, g.blocksRaycasts, g.interactable);
                    g.alpha = 0f; g.blocksRaycasts = false; g.interactable = false;
                }
            }
        }
        else
        {
            foreach (var pair in hidden)
                if (pair.Key) { pair.Key.alpha = pair.Value.alpha; pair.Key.blocksRaycasts = pair.Value.raycasts; pair.Key.interactable = pair.Value.interactable; }
            hidden.Clear();
        }
        Hidden = hide;
    }

    static bool HoldsKept(Transform t)
    {
        foreach (Transform c in t.GetComponentsInChildren<Transform>(true))
            if (KeepElements.Contains(c.name)) return true;
        return false;
    }

    // Kept for callers; the Roll button is never hidden now, so this only makes sure it is fully shown.
    public static void ShowAlone(Component element, bool show)
    {
        if (!element || !show) return;
        var g = element.GetComponent<CanvasGroup>();
        if (g) { g.alpha = 1f; g.blocksRaycasts = true; g.interactable = true; g.ignoreParentGroups = false; }
    }
}
