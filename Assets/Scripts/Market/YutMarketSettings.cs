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
        public GameObject visualPrefab;
        public Item(string title, int visit, int amount)
        { this.title = title; unlockVisit = visit; this.amount = amount; }
    }
    [Tooltip("Order is fixed: finish bonus, defense, capture healing, stacked finish, first-hit ward, round healing.")]
    public Item[] items = {
        new Item("숯먹", 1, 2), new Item("매듭끈", 1, 2), new Item("밀랍 구슬", 1, 3),
        new Item("붉은 인장", 1, 4), new Item("먹빛 옥", 2, 6), new Item("혼불 심지", 3, 4)
    };
    [Header("Offers (one round = player and opponent turns)")]
    [Min(1)] public int medicineCost = 2;
    [Min(1)] public int medicineHealing = 10;
    [Min(0)] public int riskCoins = 2;
    [Min(0)] public int riskDamage = 8;
    [Min(0)] public int offerCooldownRounds = 1;
    [Min(0)] public int incomePerRound = 1;
    [Header("Dialogue")]
    public string speaker = "도깨비";
    [TextArea] public string shopGreeting = "먼저 하나 골라. 남은 것 중 하나는 내가 가져갈게.";
    [TextArea] public string medicineGreeting = "조금 지쳐 보이네. 엽전으로 기운을 되찾아 볼래?";
    [TextArea] public string riskGreeting = "이번 판은 조금 더 위험하게 해 볼까? 대가는 챙겨 줄게.";
    [TextArea] public string acceptedLine = "좋아. 약속은 이번 판부터 적용할게.";
    [TextArea] public string refusedLine = "신중하네. 그럼 원래대로 계속하자.";
    [Header("Presentation")]
    [Min(1)] public float charactersPerSecond = 32;
    [Min(0)] public float minimumReadingSeconds = 0.6f;
    [Min(0)] public float opponentChoiceSeconds = 1.1f;

    public Item GetItem(int index)
    {
        var defaults = new[] { new Item("숯먹",1,2), new Item("매듭끈",1,2), new Item("밀랍 구슬",1,3),
            new Item("붉은 인장",1,4), new Item("먹빛 옥",2,6), new Item("혼불 심지",3,4) };
        return items != null && index >= 0 && index < items.Length && items[index] != null
            ? items[index] : defaults[Mathf.Clamp(index, 0, 5)];
    }
    public string Describe(int index)
    {
        var item = GetItem(index);
        int amount = Mathf.Max(0, item.amount);
        string[] effects = { $"완주 피해 +{amount}", $"받는 완주 피해 −{amount}", $"말을 잡으면 체력 {amount} 회복",
            $"업은 말 완주 시 피해 +{amount}", $"매 라운드 첫 완주 피격 피해 −{amount}", $"매 라운드 시작 시 체력 {amount} 회복" };
        string grade = item.unlockVisit <= 1 ? "일반" : item.unlockVisit == 2 ? "희귀" : "영웅";
        return $"[{grade}] {item.title}\n{effects[index]} · 보유 수만큼 중첩";
    }
}
