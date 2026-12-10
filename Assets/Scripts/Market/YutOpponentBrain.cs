using System;
using System.Collections.Generic;

// Small, readable opponent heuristic. Pure rules: no UnityEngine types.
// Scores every (piece group, saved result, route) choice and usually plays the best one.
public sealed class YutAiChoice
{
    public int PieceIndex { get; }
    public int ResultId { get; }
    public bool UseShortcut { get; }
    public int Destination { get; }
    public int Score { get; }
    public YutAiChoice(int piece, int resultId, bool shortcut, int destination, int score)
    { PieceIndex = piece; ResultId = resultId; UseShortcut = shortcut; Destination = destination; Score = score; }
}

public static class YutOpponentBrain
{
    // Tunables kept in one place for balancing.
    public const int FinishPerPiece = 100, CapturePerPiece = 70, JoinAlly = 25, ShortcutEntry = 12;
    public const int ThreatPenalty = 30, DamageBonusPerPoint = 2;

    // ownNodes/enemyNodes: CurrentNodeId per piece. candidates: group representatives that may move.
    // results: (id, steps). randomness: 0 = always best, 1 = uniform random.
    public static YutAiChoice Choose(int[] ownNodes, int[] enemyNodes, IList<int> candidates,
        IList<KeyValuePair<int, int>> results, int finishAdjustmentPerPiece, double randomness, Random random)
        => Choose(ownNodes, enemyNodes, candidates, results, finishAdjustmentPerPiece, randomness, random, 1);
    // stackMultiplier: 12/10 item - a group of 2+ pieces walks steps * stackMultiplier squares.
    public static YutAiChoice Choose(int[] ownNodes, int[] enemyNodes, IList<int> candidates,
        IList<KeyValuePair<int, int>> results, int finishAdjustmentPerPiece, double randomness, Random random, int stackMultiplier)
    {
        var all = new List<YutAiChoice>();
        foreach (int piece in candidates)
            foreach (var result in results)
            {
                int start = ownNodes[piece];
                int members = YutGroupRules.Members(ownNodes, piece).Count;   // 12/11: x stack size, up to 10
                int walk = members >= 2 && stackMultiplier > 1 ? Math.Min(10, result.Value * members) : result.Value;
                all.Add(Evaluate(ownNodes, enemyNodes, piece, result.Key, walk, false, finishAdjustmentPerPiece));
                if (YutRouteRules.HasRouteChoice(start))
                    all.Add(Evaluate(ownNodes, enemyNodes, piece, result.Key, walk, true, finishAdjustmentPerPiece));
            }
        if (all.Count == 0) return null;
        if (random.NextDouble() < randomness) return all[random.Next(all.Count)];
        YutAiChoice best = null;
        foreach (var c in all)
            if (best == null || c.Score > best.Score || (c.Score == best.Score && random.Next(2) == 0)) best = c;
        return best;
    }

    public static YutAiChoice Evaluate(int[] own, int[] enemy, int piece, int resultId, int steps, bool shortcut, int finishAdjustmentPerPiece)
    {
        int start = own[piece];
        var path = YutRouteRules.BuildMove(start, steps, shortcut);
        int dest = path[path.Count - 1];
        int members = YutGroupRules.Members(own, piece).Count;
        int score = steps; // plain progress
        if (dest == YutRouteRules.Finished)
            score += FinishPerPiece * members + DamageBonusPerPoint * finishAdjustmentPerPiece;
        else
        {
            score += CapturePerPiece * YutGroupRules.Captured(enemy, dest).Count;
            for (int i = 0; i < own.Length; i++)
                if (i != piece && own[i] == dest && YutGroupRules.IsOnBoard(dest)) { score += JoinAlly; break; }
            if (shortcut || YutRouteRules.HasRouteChoice(dest) || dest == YutRouteRules.Center) score += ShortcutEntry;
            if (Threatened(enemy, dest)) score -= ThreatPenalty * members;
            // Leaving a threatened square is worth something too.
            if (YutGroupRules.IsOnBoard(start) && Threatened(enemy, start)) score += ThreatPenalty / 2 * members;
        }
        return new YutAiChoice(piece, resultId, shortcut, dest, score);
    }

    // True when any enemy piece could land on node with a single throw (1..5 steps, either route).
    public static bool Threatened(int[] enemy, int node)
    {
        if (!YutGroupRules.IsOnBoard(node)) return false;
        foreach (int e in enemy)
        {
            if (e == YutRouteRules.Finished) continue;
            for (int s = 1; s <= 5; s++)
            {
                var a = YutRouteRules.BuildMove(e, s, false);
                if (a.Count > 0 && a[a.Count - 1] == node) return true;
                if (YutRouteRules.HasRouteChoice(e))
                {
                    var b = YutRouteRules.BuildMove(e, s, true);
                    if (b.Count > 0 && b[b.Count - 1] == node) return true;
                }
            }
        }
        return false;
    }
}

public static class YutOpponentBrainChecks
{
    public static int RunChecks()
    {
        int checks = 0;
        Action<bool, string> check = (ok, msg) => { if (!ok) throw new Exception(msg); checks++; };
        var rng = new Random(3);
        var results = new List<KeyValuePair<int, int>>();

        // Finishing beats walking.
        int[] own = { 18, 0, 0, 0 }, enemy = { 0, 0, 0, 0 };
        results.Add(new KeyValuePair<int, int>(1, 3));
        var c = YutOpponentBrain.Choose(own, enemy, new[] { 0, 1 }, results, 0, 0, rng);
        check(c.PieceIndex == 0 && c.Destination == YutRouteRules.Finished, "Finish preferred");

        // Capture beats plain progress.
        own = new[] { 2, 0, 0, 0 }; enemy = new[] { 5, 0, 0, 0 };
        c = YutOpponentBrain.Choose(own, enemy, new[] { 0, 1 }, results, 0, 0, rng);
        check(c.PieceIndex == 0 && c.Destination == 5, "Capture preferred");

        // Avoid landing right in front of an enemy when another safe move exists.
        // Other enemy pieces are finished here: waiting pieces could also hit nodes 1-5.
        own = new[] { 0, 9, 0, 0 }; enemy = new[] { 10, 30, 30, 30 };
        results.Clear(); results.Add(new KeyValuePair<int, int>(2, 2));
        check(YutOpponentBrain.Threatened(new[] { 10, 0, 0, 0 }, 12), "Enemy at 10 threatens 12");
        c = YutOpponentBrain.Choose(own, enemy, new[] { 0, 1 }, results, 0, 0, rng);
        check(c.PieceIndex == 0 && c.Destination == 2, "Does not walk into threat without reason");

        // Takes the shortcut from a corner when it lands closer to home.
        own = new[] { 5, 0, 0, 0 }; enemy = new[] { 0, 0, 0, 0 };
        results.Clear(); results.Add(new KeyValuePair<int, int>(3, 2));
        c = YutOpponentBrain.Choose(own, enemy, new[] { 0 }, results, 0, 0, rng);
        check(c.UseShortcut, "Shortcut from corner");

        // Full randomness still returns a legal choice.
        c = YutOpponentBrain.Choose(own, enemy, new[] { 0 }, results, 0, 1, rng);
        check(c != null && c.ResultId == 3, "Random mode legal");
        return checks;
    }
}
