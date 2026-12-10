using System;
using System.Collections.Generic;

// Pure rules: no cameras, coroutines, scene objects or Unity dependencies.
public sealed class YutMarketRules
{
    public const int ItemCount = 11;   // = YutMarketSettings.ItemCount (12/10 item set)
    readonly int[,] owned = new int[2, ItemCount];
    // Table item slots per side (user decision 2026-12-04: 4, like a Buckshot Roulette item row).
    public const int DefaultCapacity = 4;
    public int Capacity { get; set; } = DefaultCapacity;
    readonly List<int>[] held = { new List<int>(), new List<int>() };
    public IReadOnlyList<int> Held(bool player) => held[player ? 0 : 1];
    public bool HasRoom(bool player) => held[player ? 0 : 1].Count < Math.Max(1, Capacity);
    // Offers use a pseudo-random distribution (PRD): the chance starts low and grows each round
    // without an offer, so offers are spread out instead of clumping.
    int offerMisses;
    public double CurrentOfferChance(double nominal) => Math.Min(1.0, PrdConstant(nominal) * (offerMisses + 1));
    public int Round { get; private set; }
    public int Visits { get; private set; }
    public int Coins { get; private set; }
    int lastOfferRound = -1000000;
    public int Count(bool player, int item) => owned[player ? 0 : 1, item];
    public void Reset()
    {
        Round = Visits = Coins = 0;
        lastOfferRound = -1000000; offerMisses = 0;
        held[0].Clear(); held[1].Clear();
        Array.Clear(owned, 0, owned.Length);
    }
    public bool BeginRound(int first, int interval, int income)
    {
        Round++;
        Coins += Math.Max(0, income);   // 12/10: coins every round, from round 1
        first = Math.Max(1, first);     // 12/10 tempo: the shop may open from round 1 (now every 3rd round)
        bool shop = Round >= first && (Round - first) % Math.Max(1, interval) == 0;
        if (shop) Visits++;
        return shop;
    }
    public bool CanOffer(int cooldown) => Round > 3 && Round - lastOfferRound > Math.Max(0, cooldown);
    public void MarkOffer() { lastOfferRound = Round; offerMisses = 0; }
    // One PRD roll per eligible round. Returns true when an offer should happen (and marks it).
    public bool RollOffer(int cooldown, double nominal, Random random)
    {
        if (!CanOffer(cooldown)) return false;
        if (random.NextDouble() < CurrentOfferChance(nominal)) { MarkOffer(); return true; }
        offerMisses++;
        return false;
    }
    // C such that a PRD with P(N) = C * N averages the nominal chance (binary search, cached).
    static double cachedNominal = -1, cachedC;
    public static double PrdConstant(double nominal)
    {
        nominal = Math.Max(0.0001, Math.Min(0.9999, nominal));
        if (Math.Abs(nominal - cachedNominal) < 1e-9) return cachedC;
        double lo = 0, hi = nominal;
        for (int iter = 0; iter < 60; iter++)
        {
            double c = (lo + hi) / 2;
            if (PrdAverage(c) > nominal) hi = c; else lo = c;
        }
        cachedNominal = nominal; cachedC = (lo + hi) / 2;
        return cachedC;
    }
    static double PrdAverage(double c)
    {
        // Expected chance = 1 / expected number of trials until success.
        double notYet = 1, expected = 0;
        for (int n = 1; n <= (int)Math.Ceiling(1 / c) + 1; n++)
        {
            double p = Math.Min(1, c * n);
            expected += n * notYet * p;
            notYet *= 1 - p;
            if (notYet <= 0) break;
        }
        return 1 / expected;
    }
    // weights: per item (e.g. common 3, rare 1). Null = equal chances.
    public int[] Draw(int[] unlockVisits, Random random, int[] weights = null)
    {
        var pool = new List<int>();
        // 12/10: goods do not stack - never offer the player something they already own.
        for (int i = 0; i < unlockVisits.Length && i < ItemCount; i++) if (unlockVisits[i] <= Visits && owned[0, i] == 0) pool.Add(i);
        if (pool.Count < 3)
            for (int i = 0; i < unlockVisits.Length && i < ItemCount && pool.Count < 3; i++) if (!pool.Contains(i)) pool.Add(i);
        // A malformed Inspector setup must never deadlock the turn.
        if (pool.Count < 3) throw new InvalidOperationException("Unlock at least three items for this shop visit.");
        var result = new int[3];
        for (int i = 0; i < 3; i++)
        {
            int total = 0; foreach (int id in pool) total += W(id);
            int pick = random.Next(Math.Max(1, total)), k = 0;
            for (; k < pool.Count - 1; k++) { pick -= W(pool[k]); if (pick < 0) break; }
            result[i] = pool[k]; pool.RemoveAt(k);
        }
        return result;
        int W(int id) => weights != null && id < weights.Length ? Math.Max(1, weights[id]) : 1;
    }
    // Returns false (and gives nothing) when that side's table slots are full.
    public bool Award(bool player, int item)
    {
        if (!HasRoom(player) || owned[player ? 0 : 1, item] > 0) return false;   // 12/10: no duplicates
        owned[player ? 0 : 1, item]++; held[player ? 0 : 1].Add(item);
        return true;
    }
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
    // 12/10 trap tile: takes up to 'amount' coins. Returns how many were taken.
    public int Seize(int amount) { int n = Math.Min(Coins, Math.Max(0, amount)); Coins -= n; return n; }
    // Added to a finish's damage: attacker's 'carrot' (id 3) - defender's 'feather' (id 2).
    public int FinishModifier(bool player, int members, int[] amounts)
    {
        int a = player ? 0 : 1, d = 1 - a;
        return amounts[3] * owned[a, 3] - amounts[2] * owned[d, 2];
    }
    // Any other damage (e.g. 'mosquito pumpkin' on capture) with the same carrot / feather rule.
    public int AdjustDamage(bool attackerIsPlayer, int baseDamage, int[] amounts)
    {
        int a = attackerIsPlayer ? 0 : 1, d = 1 - a;
        return Math.Max(0, baseDamage + amounts[3] * owned[a, 3] - amounts[2] * owned[d, 2]);
    }
    public void SetCompletedRoundsForPreview(int completed) { Round = Math.Max(0, completed); }
}
