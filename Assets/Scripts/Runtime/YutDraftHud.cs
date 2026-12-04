using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Temporary screen UI from the front-view draft. Built by Tools > Yut Duel > UI > Create Draft UI Prefabs.
//  - Turn plate (top centre): "(누구) 차례 | N턴". One turn = my turn + the opponent's turn (12/4 decision).
//  - Candle tally (top left): how many throws this turn allows. Unlocked candles start unlit each turn;
//    each throw lights the next candle and writes its result under it. Locked candles (X) are for
//    future shop unlocks.
//  - Speech bubble: a world-space object near the character (YutSpeechBubble), so it never fills the
//    screen when the camera moves to the board or the scale.
public sealed class YutDraftHud : MonoBehaviour
{
    [Header("Turn plate")]
    public Text turnLabel;
    public string playerName = "나";
    public string opponentName = "도깨비";
    [Header("Speech bubble (world space, found automatically)")]
    public YutSpeechBubble bubble;
    [TextArea] public string playerTurnLine = "네 차례야. 던져 봐.";
    [TextArea] public string opponentTurnLine = "이번엔 내 차례.";
    [Header("Throw candles")]
    public Image[] candles = new Image[4];
    public Text[] candleResults = new Text[4];
    [Tooltip("Candles usable now. 2 = the current rule (one throw + one bonus). Shop unlocks can raise it later.")]
    [Range(0, 4)] public int unlockedCandles = 2;
    public Sprite litSprite, unlitSprite;
    [FormerlySerializedAs("outSprite")] public Sprite lockedSprite;
    [Header("Old saved-results box (YutSoulResultUI)")]
    [Tooltip("Move it below the coin counter so it no longer overlaps the candles. Set by Look 2D.")]
    public bool moveResultBankBelow = false;
    public Vector2 resultBankOffset = new Vector2(28, -330);
    [Header("Coins (under the candles)")]
    public Text coinText;

    void Awake()
    {
        // Older HUD prefabs (before 12/4 05:00) carried a screen-space bubble; keep it hidden.
        var legacyBubble = transform.Find("SpeechBubble");
        if (legacyBubble) legacyBubble.gameObject.SetActive(false);
        if (!bubble) bubble = FindFirstObjectByType<YutSpeechBubble>(FindObjectsInactive.Include);
        ResetCandles();
    }

    // Call at the start of each side's turn. round = completed player turns so far (1-based).
    public void SetTurn(bool playerTurn, int round)
    {
        if (turnLabel) turnLabel.text = $"{(playerTurn ? playerName : opponentName)} 차례  |  {round}턴";
        ResetCandles();
        Say(playerTurn ? playerTurnLine : opponentTurnLine);
    }

    public void ResetCandles()
    {
        if (candles == null) return;
        for (int i = 0; i < candles.Length; i++)
        {
            // Older prefabs have no unlit sprite yet: fall back to the lit one rather than a blank square.
            if (candles[i]) candles[i].sprite = i < unlockedCandles ? (unlitSprite ? unlitSprite : litSprite) : lockedSprite;
            if (candleResults != null && i < candleResults.Length && candleResults[i]) candleResults[i].text = "";
        }
    }

    // throwIndex: 0 for the first throw of the turn, 1 for the bonus throw, ...
    public void LightCandle(int throwIndex, int steps)
    {
        if (candles == null || throwIndex < 0 || throwIndex >= candles.Length || throwIndex >= unlockedCandles) return;
        if (candles[throwIndex]) candles[throwIndex].sprite = litSprite;
        if (candleResults != null && throwIndex < candleResults.Length && candleResults[throwIndex])
            candleResults[throwIndex].text = ResultName(steps);
    }

    public void SetCoins(int coins) { if (coinText) coinText.text = "x " + coins; }

    public void Say(string line, float seconds = -1f) { if (bubble) bubble.Say(line, seconds); }
    public void HideBubble() { if (bubble) bubble.Hide(); }

    public static string ResultName(int steps)
    {
        switch (steps) { case 1: return "도"; case 2: return "개"; case 3: return "걸"; case 4: return "윷"; case 5: return "모"; default: return ""; }
    }
}
