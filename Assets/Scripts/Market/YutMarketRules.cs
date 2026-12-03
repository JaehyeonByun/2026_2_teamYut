using System;
using System.Collections.Generic;

// Pure rules: no cameras, coroutines, scene objects or Unity dependencies.
public sealed class YutMarketRules
{
    readonly int[,] owned = new int[2, 6];
    readonly bool[] freshWard = new bool[2];
    public int Round { get; private set; }
    public int Visits { get; private set; }
    public int Coins { get; private set; }
    public int RoundBonus { get; private set; }
    int lastOfferRound = -1000000;
    public int Count(bool player, int item) => owned[player ? 0 : 1, item];
    public void Reset()
    {
        Round = Visits = Coins = RoundBonus = 0;
        lastOfferRound = -1000000;
        Array.Clear(owned, 0, owned.Length); Array.Clear(freshWard, 0, 2);
    }
    public bool BeginRound(int first, int interval, int income)
    {
        Round++; RoundBonus = 0;
        freshWard[0] = freshWard[1] = true;
        if (Round <= 3) return false;
        Coins += Math.Max(0, income);
        first = Math.Max(4, first);
        bool shop = Round >= first && (Round - first) % Math.Max(1, interval) == 0;
        if (shop) Visits++;
        return shop;
    }
    public bool CanOffer(int cooldown) => Round > 3 && Round - lastOfferRound > Math.Max(0, cooldown);
    public void MarkOffer() { lastOfferRound = Round; }
    public int[] Draw(int[] unlockVisits, Random random)
    {
        var pool = new List<int>();
        for (int i = 0; i < 6; i++) if (unlockVisits[i] <= Visits) pool.Add(i);
        // A malformed Inspector setup must never deadlock the turn.
        if (pool.Count < 3) throw new InvalidOperationException("Unlock at least three items for this shop visit.");
        var result = new int[3];
        for (int i = 0; i < 3; i++) { int k = random.Next(pool.Count); result[i] = pool[k]; pool.RemoveAt(k); }
        return result;
    }
    public void Award(bool player, int item) { owned[player ? 0 : 1, item]++; }
    public static int ChooseOpponentSlot(int playerSlot, Random random)
    {
        if (playerSlot < 0 || playerSlot > 2) throw new ArgumentOutOfRangeException(nameof(playerSlot));
        return (playerSlot + 1 + random.Next(2)) % 3;
    }
    public bool TryPay(int cost)
    {
        if (cost < 0 || Coins < cost) return false;
        Coins -= cost; return true;
    }
    public void AcceptRisk(int coins, int damage) { Coins += Math.Max(0, coins); RoundBonus = Math.Max(0, damage); }
    public int FinishModifier(bool player, int members, int[] amounts)
    {
        int a = player ? 0 : 1, d = 1 - a;
        int shield = freshWard[d] ? amounts[4] * owned[d, 4] : 0;
        freshWard[d] = false;
        return RoundBonus + amounts[0] * owned[a, 0] + (members >= 2 ? amounts[3] * owned[a, 3] : 0)
            - amounts[1] * owned[d, 1] - shield;
    }
    public void SetCompletedRoundsForPreview(int completed) { Round = Math.Max(0, completed); }
}
