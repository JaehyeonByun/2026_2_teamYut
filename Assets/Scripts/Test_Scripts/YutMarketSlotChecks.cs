using System;

// Pure checks: 4 table slots per side and PRD offer spacing. Runs outside Unity.
public static class YutMarketSlotChecks
{
    public static int RunChecks()
    {
        int checks = 0;
        Action<bool, string> check = (ok, msg) => { if (!ok) throw new Exception(msg); checks++; };
        var rules = new YutMarketRules();
        for (int i = 0; i < 4; i++) check(rules.Award(true, i % 6), "Slot " + (i + 1) + " accepts");
        check(!rules.HasRoom(true) && !rules.Award(true, 5), "Fifth item refused");
        check(rules.Held(true).Count == 4 && rules.Count(true, 5) == 0, "Refused item not counted");
        check(rules.HasRoom(false), "Opponent slots independent");
        rules.Reset();
        check(rules.Held(true).Count == 0 && rules.HasRoom(true), "Reset clears slots");

        // PRD: average rate matches nominal, and long droughts / bursts are rarer than plain random.
        foreach (double nominal in new[] { .2, .3 })
        {
            double c = YutMarketRules.PrdConstant(nominal);
            check(c > 0 && c < nominal, "PRD constant below nominal");
            var rng = new Random(5);
            rules.Reset();
            int offers = 0, rounds = 200000, gap = 0, maxGap = 0, back = 0; bool last = false;
            for (int r = 0; r < rounds; r++)
            {
                rules.BeginRound(1000000, 1, 0); // never a shop
                bool o = rules.RollOffer(0, nominal, rng);
                if (o) { offers++; if (last) back++; maxGap = Math.Max(maxGap, gap); gap = 0; } else gap++;
                last = o;
            }
            double rate = offers / (double)(rounds - 3);
            check(Math.Abs(rate - nominal) < .01, $"PRD rate {rate:F3} ~ {nominal}");
            check(maxGap <= (int)Math.Ceiling(1 / c), "Drought is bounded");
            check(back / (double)offers < nominal * .6, "Back-to-back offers rarer than plain random");
        }
        return checks;
    }
}
