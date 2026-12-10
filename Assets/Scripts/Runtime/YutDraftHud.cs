using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Temporary screen UI from the front-view draft. Built by Tools > Yut Duel > UI > Create Draft UI Prefabs.
//  - Turn plate (top centre): "(누구) 차례 | N턴". One turn = my turn + the opponent's turn (12/4 decision).
//  - Candle tally (top left): how many throws this turn allows. Unlocked candles start unlit each turn;
//    each throw lights the next candle and writes its result under it. Locked candles (X) are for
//    future shop unlocks.
//  - 12/10: the candles are also the result list (the old "내 결과" box and its world-space popup are
//    off). A lit candle = a result you still hold; once it is used the candle is snuffed and its name
//    greys out. Extra throws beyond the unlocked candles are listed after the last candle ("+윷").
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
    [Tooltip("12/10: how strongly a used result's name is greyed (alpha).")]
    [Range(0f, 1f)] public float usedAlpha = .3f;
    [Header("Coins (under the candles)")]
    public Text coinText;

    int[] candleIds = new int[0];
    int[] candleSteps = new int[0];
    readonly List<(int id, int steps)> overflow = new List<(int id, int steps)>();
    readonly HashSet<int> remaining = new HashSet<int>();
    bool haveRemaining;
    Vector3[] baseScales;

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
        candleIds = new int[candles.Length]; candleSteps = new int[candles.Length];
        for (int i = 0; i < candleIds.Length; i++) candleIds[i] = -1;
        overflow.Clear(); remaining.Clear(); haveRemaining = false;
        for (int i = 0; i < candles.Length; i++)
        {
            // Older prefabs have no unlit sprite yet: fall back to the lit one rather than a blank square.
            if (candles[i]) candles[i].sprite = i < unlockedCandles ? (unlitSprite ? unlitSprite : litSprite) : lockedSprite;
            if (candleResults != null && i < candleResults.Length && candleResults[i]) candleResults[i].text = "";
        }
    }

    // throwIndex: 0 for the first throw of the turn, 1 for the bonus throw, ...
    public void LightCandle(int throwIndex, int steps, int resultId = -1)
    {
        if (candles == null || throwIndex < 0) return;
        if (resultId >= 0) remaining.Add(resultId);
        if (throwIndex >= candles.Length || throwIndex >= unlockedCandles)
        {
            // More throws than candles (Yut/Mo/capture bonus): listed after the last candle.
            overflow.Add((resultId, steps));
            RefreshLabels();
            int last = Mathf.Min(unlockedCandles, candles.Length) - 1;
            if (last >= 0) Pop(last);
            return;
        }
        candleIds[throwIndex] = resultId; candleSteps[throwIndex] = steps;
        if (candles[throwIndex]) candles[throwIndex].sprite = litSprite;
        RefreshLabels();
        Pop(throwIndex);
    }

    // results = the results the current side still holds. Used ones are snuffed and greyed.
    public void SyncResults(IReadOnlyList<YutSavedResult> results)
    {
        remaining.Clear(); haveRemaining = true;
        if (results != null) foreach (var r in results) remaining.Add(r.Id);
        if (candles == null) return;
        for (int i = 0; i < candles.Length && i < candleIds.Length; i++)
        {
            if (candleIds[i] < 0 || !candles[i]) continue;
            candles[i].sprite = remaining.Contains(candleIds[i]) ? litSprite : (unlitSprite ? unlitSprite : litSprite);
        }
        RefreshLabels();
    }

    bool Used(int id) => haveRemaining && id >= 0 && !remaining.Contains(id);

    void RefreshLabels()
    {
        if (candleResults == null) return;
        int last = Mathf.Min(unlockedCandles, candles.Length) - 1;
        for (int i = 0; i < candleResults.Length && i < candleIds.Length; i++)
        {
            var label = candleResults[i];
            if (!label) continue;
            label.supportRichText = true;
            string text = candleSteps[i] > 0 ? Paint(label, ResultName(candleSteps[i]), Used(candleIds[i])) : "";
            if (i == last && overflow.Count > 0)
            {
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                foreach (var o in overflow) text += " " + Paint(label, "+" + ResultName(o.steps), Used(o.id));
            }
            label.text = text;
        }
    }

    string Paint(Text label, string s, bool used)
    {
        if (!used) return s;
        var c = label.color; c.a *= usedAlpha;
        return "<color=#" + ColorUtility.ToHtmlStringRGBA(c) + ">" + s + "</color>";
    }

    // A small "flare" when a candle lights.
    void Pop(int i)
    {
        if (!isActiveAndEnabled || candles == null || i < 0 || i >= candles.Length || !candles[i]) return;
        if (baseScales == null || baseScales.Length != candles.Length)
        {
            baseScales = new Vector3[candles.Length];
            for (int k = 0; k < candles.Length; k++) baseScales[k] = candles[k] ? candles[k].rectTransform.localScale : Vector3.one;
        }
        StartCoroutine(PopRoutine(candles[i].rectTransform, baseScales[i]));
    }
    IEnumerator PopRoutine(RectTransform rt, Vector3 baseScale)
    {
        for (float t = 0f; t < .35f; t += Time.unscaledDeltaTime)
        {
            float k = 1f + .35f * Mathf.Sin(t / .35f * Mathf.PI);
            rt.localScale = baseScale * k;
            yield return null;
        }
        rt.localScale = baseScale;
    }

    public void SetCoins(int coins) { if (coinText) coinText.text = "x " + coins; }

    public void Say(string line, float seconds = -1f) { if (bubble) bubble.Say(line, seconds); }
    public void HideBubble() { if (bubble) bubble.Hide(); }

    public static string ResultName(int steps)
    {
        switch (steps) { case 1: return "도"; case 2: return "개"; case 3: return "걸"; case 4: return "윷"; case 5: return "모"; default: return ""; }
    }
}
