using System;
using System.Collections.Generic;

// Pure rules: no cameras, coroutines, scene objects or Unity dependencies.
public sealed class YutMarketRules
{
    readonly int[,] owned = new int[2, 6];
    readonly bool[] freshWard = new bool[2];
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
    public int RoundBonus { get; private set; }
    int lastOfferRound = -1000000;
    public int Count(bool player, int item) => owned[player ? 0 : 1, item];
    public void Reset()
    {
        Round = Visits = Coins = RoundBonus = 0;
        lastOfferRound = -1000000; offerMisses = 0;
        held[0].Clear(); held[1].Clear();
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
    // Returns false (and gives nothing) when that side's table slots are full.
    public bool Award(bool player, int item)
    {
        if (!HasRoom(player)) return false;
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
