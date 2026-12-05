using UnityEngine;
using UnityEngine.UI;

// World-space speech bubble placed next to the opponent character (12/4: keep it in the world so it
// does not fill the screen from the board or scale cameras; a dedicated off-camera UI comes later).
// Built by Tools > Yut Duel > UI. Move/scale the object in the Scene view like any 3D object.
public sealed class YutSpeechBubble : MonoBehaviour
{
    public GameObject content;
    public Text text;
    [Min(0f)] public float defaultSeconds = 2.5f;
    [Tooltip("12/6: world-space speech is switched off for now. Tick to show the bubble again.")]
    public bool speechEnabled = false;
    float hideAt = -1f;

    void Awake() { Hide(); }

    // seconds < 0 uses defaultSeconds; 0 keeps the bubble until the next Say/Hide.
    public void Say(string line, float seconds = -1f)
    {
        if (!speechEnabled) { Hide(); return; }
        if (!content || string.IsNullOrEmpty(line)) return;
        content.SetActive(true);
        if (text) text.text = line;
        float s = seconds < 0f ? defaultSeconds : seconds;
        hideAt = s > 0f ? Time.unscaledTime + s : -1f;
    }
    public void Hide() { if (content) content.SetActive(false); hideAt = -1f; }

    void Update() { if (hideAt > 0f && Time.unscaledTime >= hideAt) Hide(); }
}
