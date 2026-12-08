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

    public static (Solution Best, double Score) ParallelLns(AsteroidBelt b, Solution start, TimeSpan limit, int workers,
        int seed, Action<Solution, double>? onImprovement = null, Action<string>? log = null, CancellationToken ct = default,
        double cutLo = 0.35, double cutHi = 0.95)
    {
        var gate = new object();
        var best = start;
        double bestScore = ScoreOf(b, start);
        int iterations = 0, improvements = 0;
        var sw = Stopwatch.StartNew();
        log?.Invoke(Inv($"parallel LNS: {workers} workers, {limit.TotalMinutes:F0} min, start {bestScore:F4}"));

        void Worker(int w)
        {
            var rng = new Random(unchecked(seed * 1000003 + w * 7919));
            while (sw.Elapsed < limit && !ct.IsCancellationRequested)
            {
                Solution current;
                lock (gate) current = best;
                int n = current.Ids.Count;
                int k = Math.Max(1, (int)((cutLo + rng.NextDouble() * (cutHi - cutLo)) * (n - 1)));
                var v = RandomVariant(rng) with { MaxDegreeOfParallelism = 1 };
                var bs = new BeamSearch(b, v);
                State res;
                try { res = bs.Run(new[] { bs.SolutionToState(current, k) }, ct); }
                catch (OperationCanceledException) { break; }
                var cand = BeamSearch.StateToSolution(res);
                double sc;
                try { sc = SolutionChecker.Check(b, cand).Score; }
                catch (InvalidOperationException) { continue; }
                lock (gate)
                {
                    iterations++;
                    if (sc > bestScore + 1e-9)
                    {
                        best = cand;
                        bestScore = sc;
                        improvements++;
                        cand.Score = sc;
                        log?.Invoke(Inv($"[{sw.Elapsed:hh\\:mm\\:ss}] repair {iterations}: worker {w} cut {k}/{n} -> {sc:F4}  ** new best"));
                        onImprovement?.Invoke(cand, sc);
                    }
                    else if (iterations % 50 == 0)
                    {
                        log?.Invoke(Inv($"[{sw.Elapsed:hh\\:mm\\:ss}] {iterations} repairs, {improvements} improvements, best {bestScore:F4}"));
                    }
                }
            }
        }

        var threads = Enumerable.Range(0, workers)
            .Select(w => Task.Factory.StartNew(() => Worker(w), CancellationToken.None,
                                               TaskCreationOptions.LongRunning, TaskScheduler.Default))
            .ToArray();
        Task.WaitAll(threads);
        log?.Invoke(Inv($"finished: {iterations} repairs, {improvements} improvements, best {bestScore:F4} in {sw.Elapsed.TotalMinutes:F1} min"));
        best.Score = bestScore;
        return (best, bestScore);
    }

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
