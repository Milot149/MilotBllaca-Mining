using System.Diagnostics;
using System.Globalization;

namespace MiningBelt.Core;

public static class Lns
{
    public static BeamParams RandomVariant(Random rng, BeamParams? basis = null)
    {
        basis ??= new BeamParams();
        int Pick(params int[] xs) => xs[rng.Next(xs.Length)];
        double U(double lo, double hi) => Math.Round(lo + rng.NextDouble() * (hi - lo), 2);
        return basis with
        {
            BeamWidth = Pick(100, 150, 200),
            NCandidates = Pick(100, 150, 200),
            DvDayFactor = U(1.3, 2.2),
            BalSlack = U(2.0, 4.0),
            FuelDayFactor = U(1.0, 1.8),
            PerNode = Pick(1, 2, 3),
            PerParent = Pick(8, 12, 20),
        };
    }

    public static double ScoreOf(AsteroidBelt b, Solution s) => Evaluator.Fitness(b, s.ToChromosome()).Score;

    public static (Solution Best, double Score) RandomLns(AsteroidBelt b, Solution start, int seed, TimeSpan limit,
        Action<string>? log = null, CancellationToken ct = default, double cutLo = 0.35, double cutHi = 0.95)
    {
        var rng = new Random(seed);
        var best = start;
        double bestScore = ScoreOf(b, best);
        log?.Invoke(Inv($"LNS start {bestScore:F4}"));
        var sw = Stopwatch.StartNew();
        int it = 0;
        while (sw.Elapsed < limit && !ct.IsCancellationRequested)
        {
            it++;
            int n = best.Ids.Count;
            int k = Math.Max(1, (int)((cutLo + rng.NextDouble() * (cutHi - cutLo)) * (n - 1)));
            var v = RandomVariant(rng);
            var bs = new BeamSearch(b, v);
            State res;
            try { res = bs.Run(new[] { bs.SolutionToState(best, k) }, ct); }
            catch (OperationCanceledException) { break; }
            var cand = BeamSearch.StateToSolution(res);
            double sc = ScoreOf(b, cand);
            string tag = "";
            if (sc > bestScore + 1e-9) { best = cand; bestScore = sc; tag = "  ** improved"; }
            log?.Invoke(Inv($"it {it,3} cut {k,3}/{n} -> {sc:F4} best {bestScore:F4} [{sw.Elapsed.TotalSeconds:F0}s] B={v.BeamWidth} dv={v.DvDayFactor} bal={v.BalSlack}{tag}"));
        }
        best.Score = bestScore;
        return (best, bestScore);
    }

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
