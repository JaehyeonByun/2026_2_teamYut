using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Yut Duel/Market Settings")]
public sealed class YutMarketSettings : ScriptableObject
{
    [Serializable]
    public sealed class Item
    {
        public string title;
        [Min(1)] public int unlockVisit = 1;
        [Min(0)] public int amount;
        [Tooltip("Rare goods show up less often in the shop (weight 1 vs 3).")]
        public bool rare;
        public GameObject visualPrefab;
        public Item(string title, int visit, int amount, bool rare = false)
        { this.title = title; unlockVisit = visit; this.amount = amount; this.rare = rare; }
    }
    // 12/10 item set (user design). The ORDER is the effect id used by the rules; titles/amounts are free to edit.
    //  0 낡은 공룡 인형      (rare)   Yut and Mo chances x2
    //  1 오래된 장조림 캔    (rare)   heal 5 at the start of each of your turns   (12/11 sheet)
    //  2 멥새의 깃털         (rare)   all damage you take -5
    //  3 곰팡이 핀 당근      (rare)   all damage you deal +10
    //  4 이름표 분실물       (rare)   each opponent turn, one random opponent piece is sealed
    //  5 찢긴 모의고사지     (rare)   a stack walks steps x its number of pieces (up to 10)
    //  6 오래된 수표         (rare)   rule-change offers and rare goods x1.5 (amount = +%)
    //  7 은빛 방울           (common) heal 10 when one of your groups finishes
    //  8 다 녹은 초          (common) throw limit +1
    //  9 부서진 석가면       (common) capturing deals 5 damage and heals you as much
    // 10 청동 술잔           (common) moving with Do: my other pieces on the board step forward 1
    public const int ItemCount = 11;
    public static Item[] DefaultItems() => new[] {
        new Item("낡은 공룡 인형", 1, 2, true), new Item("오래된 장조림 캔", 1, 5, true), new Item("멥새의 깃털", 1, 5, true),
        new Item("곰팡이 핀 당근", 1, 10, true), new Item("이름표 분실물", 1, 1, true), new Item("찢긴 모의고사지", 1, 2, true),
        new Item("오래된 수표", 1, 50, true),
        new Item("은빛 방울", 1, 10), new Item("다 녹은 초", 1, 1), new Item("부서진 석가면", 1, 5), new Item("청동 술잔", 1, 1)
    };
    public Item[] items = DefaultItems();
    // 12/10: the old medicine / risk offers are gone. Offers now propose a rule change (see YutMarket.PickRule).
    [Header("Coins and rule-change offers (one round = player and opponent turns)")]
    [Tooltip("12/10 tempo: coins are off - no coin counter, no coin trap, the cheque is not sold.")]
    public bool useCoins = false;
    [Tooltip("Coins given every round (from round 1), only with useCoins.")]
    [Min(0)] public int coinsPerTurn = 5;
    [Min(0)] public int offerCooldownRounds = 1;
    [Tooltip("How many rounds a lasting rule (trap, closed shortcut, capture damage, cursed yut) stays.")]
    [Min(1)] public int ruleRounds = 3;
    [Min(0)] public int trapDamage = 10;
    [Min(0)] public int trapCoins = 5;
    [Tooltip("'서로 X 데미지'. Never takes anyone below 1 HP.")]
    [Min(0)] public int mutualDamage = 10;
    [Min(0)] public int healMin = 5;
    [Min(0)] public int healMax = 10;
    [Tooltip("The mutual heal is only offered when someone is at or below this HP.")]
    [Min(1)] public int healThreshold = 50;
    [Min(0)] public int captureDamage = 10;
    [Min(0)] public int yutDamage = 10;
    [Header("Dialogue")]
    public string speaker = "도깨비";
    [TextArea] public string shopGreeting = "먼저 하나 골라. 남은 것 중 하나는 내가 가져갈게.";
    [Header("Presentation")]
    [Min(1)] public float charactersPerSecond = 32;
    [Min(0)] public float minimumReadingSeconds = 0.6f;
    [Min(0)] public float opponentChoiceSeconds = 1.1f;

    public Item GetItem(int index)
    {
        var defaults = DefaultItems();
        return items != null && items.Length == ItemCount && index >= 0 && index < items.Length && items[index] != null
            ? items[index] : defaults[Mathf.Clamp(index, 0, ItemCount - 1)];
    }
    public string Describe(int index)
    {
        var item = GetItem(index);
        int a = Mathf.Max(0, item.amount);
        string[] effects = {
            $"모·윷이 나올 확률 {a}배", $"내 차례가 시작될 때마다 체력 {a} 회복", $"내가 받는 모든 피해 −{a}",
            $"내가 주는 모든 피해 +{a}", $"상대 차례마다 상대 말 {Mathf.Max(1, a)}개를 무작위로 봉인 (그 차례 동안 못 움직임)",
            $"업힌 말은 업힌 개수만큼 이동 칸 수가 배로 늘어남 (2개 2배, 3개 3배, 최대 10칸)", $"룰 변경 제의 확률 {1f + a / 100f:0.##}배, 장터에 희귀 물건이 나올 확률 {1f + a / 100f:0.##}배",
            $"내 말이 완주하면 체력 {a} 회복", $"한 차례에 던질 수 있는 횟수 +{Mathf.Max(1, a)}",
            $"말을 잡으면 상대에게 피해 {a}, 준 피해만큼 내 체력 회복", "'도'로 말을 옮기면, 옮긴 말을 뺀 판 위의 내 말 전체가 한 칸 전진" };
        string grade = item.rare ? "희귀" : "일반";
        // Extra line under the effect (user's text, 12/10-12/11).
        string[] flavours = {
            "왠지 모르겠지만 이 인형은 행복해 보인다.", "원산지 - 네덜란드", "부드럽지만 왜인지 날카로운 것 같다.",
            "세계 최고의 당근..이었던 것 같다.", "귀여운 에그프라이와 베이컨이 그려져 있다.", "찢어진 시험지에서 누군가의 분노가 느껴진다..",
            "어마어마한 금액이지만 오래되어서 효력은 없는 것 같다." };
        string flavour = index >= 0 && index < flavours.Length ? "\n" + flavours[index] : "";
        // 12/11 layout: name / blank / ability / blank / description.
        string body = effects[Mathf.Clamp(index, 0, ItemCount - 1)];
        return $"[{grade}] {item.title}\n\n{body}" + (flavour.Length > 0 ? "\n" + flavour : "");
    }
}
