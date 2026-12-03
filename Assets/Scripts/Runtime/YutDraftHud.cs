using UnityEngine;
using UnityEngine.UI;

// Temporary screen UI from the front-view draft (12/4): candle tally (top left), turn plate
// (top centre) and speech bubble (top right). Built by Tools > Yut Duel > UI > Create Draft UI Prefab.
// Every element is a plain Image/Text, so art can be swapped by replacing the sprites.
public sealed class YutDraftHud : MonoBehaviour
{
    [Header("Turn plate")]
    public Text turnLabel;
    public string playerName = "나";
    public string opponentName = "도깨비";
    [Header("Speech bubble")]
    public GameObject bubbleRoot;
    public Text bubbleText;
    [Min(0f)] public float bubbleSeconds = 2.5f;
    [TextArea] public string playerTurnLine = "네 차례야. 던져 봐.";
    [TextArea] public string opponentTurnLine = "이번엔 내 차례.";
    [Header("Candle tally (meaning not decided yet: handoff deck p.16)")]
    public Image[] candles = new Image[4];
    public Sprite litSprite, outSprite;

    float hideAt = -1f;

    void Awake() { if (bubbleRoot) bubbleRoot.SetActive(false); }

    public void SetTurn(bool playerTurn, int turn)
    {
        if (turnLabel) turnLabel.text = $"{(playerTurn ? playerName : opponentName)} 차례  |  {turn}턴";
        Say(playerTurn ? playerTurnLine : opponentTurnLine);
    }

    // seconds < 0 uses bubbleSeconds; 0 keeps the bubble until the next Say/Hide.
    public void Say(string line, float seconds = -1f)
    {
        if (!bubbleRoot || string.IsNullOrEmpty(line)) return;
        bubbleRoot.SetActive(true);
        if (bubbleText) bubbleText.text = line;
        float s = seconds < 0f ? bubbleSeconds : seconds;
        hideAt = s > 0f ? Time.unscaledTime + s : -1f;
    }
    public void HideBubble() { if (bubbleRoot) bubbleRoot.SetActive(false); hideAt = -1f; }

    public void SetCandles(int lit)
    {
        if (candles == null) return;
        for (int i = 0; i < candles.Length; i++)
            if (candles[i]) candles[i].sprite = i < lit ? litSprite : outSprite;
    }

    void Update()
    {
        if (hideAt > 0f && Time.unscaledTime >= hideAt) HideBubble();
    }
}
