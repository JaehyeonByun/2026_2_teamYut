using System;

// Pure checks for the probability throw. Runs outside Unity.
public static class YutThrowOddsChecks
{
    public static int RunChecks()
    {
        int checks = 0;
        Action<bool, string> check = (ok, msg) => { if (!ok) throw new Exception(msg); checks++; };
        double total = 0;
        for (int s = 1; s <= 5; s++) total += YutThrow.Probability(s, .6);
        check(Math.Abs(total - 1) < 1e-9, "Probabilities sum to 1");
        check(Math.Abs(YutThrow.Probability(1, .6) - .1536) < 1e-9, "Do 15.36%");
        check(Math.Abs(YutThrow.Probability(2, .6) - .3456) < 1e-9, "Gae 34.56%");
        check(Math.Abs(YutThrow.Probability(3, .6) - .3456) < 1e-9, "Geol 34.56%");
        check(Math.Abs(YutThrow.Probability(4, .6) - .1296) < 1e-9, "Yut 12.96%");
        check(Math.Abs(YutThrow.Probability(5, .6) - .0256) < 1e-9, "Mo 2.56%");
        // Sampling matches the model within a loose tolerance.
        var rng = new Random(11);
        var counts = new int[6];
        const int n = 200000;
        for (int i = 0; i < n; i++)
        {
            int mask = YutThrow.RollMask(rng, .6);
            check(mask >= 0 && mask <= 15, "Mask range");
            counts[YutThrow.FromMask(mask).Steps]++;
        }
        for (int s = 1; s <= 5; s++)
            check(Math.Abs(counts[s] / (double)n - YutThrow.Probability(s, .6)) < .005, "Sampled frequency " + s);
        check(YutThrow.RollMask(rng, 1) == 15 && YutThrow.RollMask(rng, 0) == 0, "Extremes");
        return checks;
    }
}
