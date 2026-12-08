using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using MiningBelt.Core;

namespace MiningBelt.Api;

public sealed record SolveRequest(
    int BeamWidth = 60, int NCandidates = 100, double DvDayFactor = 1.7, double BalSlack = 3.5,
    double FuelDayFactor = 1.2, double LnsMinutes = 0, int Seed = 1, string? StartFrom = null);

public sealed record JobView(
    string Id, string Status, string Phase, int Depth, double BestScore, double ElapsedSeconds,
    string? ResultName, string? Error, List<string> Log, SolveRequest Request);

public sealed class SolveJob(string id, SolveRequest request)
{
    public string Id { get; } = id;
    public SolveRequest Request { get; } = request;
    public volatile string Status = "queued";
    public volatile string Phase = "";
    public int Depth;
    public double BestScore;
    public string? ResultName;
    public string? Error;
    public readonly Stopwatch Clock = new();
    public readonly CancellationTokenSource Cts = new();
    private readonly ConcurrentQueue<string> log = new();

    public void Log(string line)
    {
        log.Enqueue($"[{Clock.Elapsed.TotalSeconds,6:F1}s] {line}");
        while (log.Count > 200) log.TryDequeue(out _);
    }

    public JobView View() => new(Id, Status, Phase, Depth, BestScore, Clock.Elapsed.TotalSeconds,
                                 ResultName, Error, log.ToList(), Request);
}

public sealed class JobManager(AsteroidBelt belt, SolutionStore store)
{
    private readonly ConcurrentDictionary<string, SolveJob> jobs = new();

    public IEnumerable<JobView> All() => jobs.Values.Select(j => j.View()).OrderByDescending(j => j.Id);
    public SolveJob? Get(string id) => jobs.TryGetValue(id, out var j) ? j : null;

    public SolveJob Start(SolveRequest req)
    {
        var id = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        while (jobs.ContainsKey(id)) id += "x";
        var job = new SolveJob(id, req);
        jobs[id] = job;
        _ = Task.Run(() => Execute(job));
        return job;
    }

    private void Execute(SolveJob job)
    {
        var req = job.Request;
        job.Clock.Start();
        job.Status = "running";
        try
        {
            Solution sol;
            if (!string.IsNullOrEmpty(req.StartFrom))
            {
                var path = store.PathOf(req.StartFrom) ?? throw new InvalidOperationException($"unknown solution {req.StartFrom}");
                sol = Solution.Load(path);
                job.BestScore = Lns.ScoreOf(belt, sol);
                job.Log($"loaded {req.StartFrom}: {job.BestScore:F4}");
            }
            else
            {
                job.Phase = "beam search";
                var p = new BeamParams
                {
                    BeamWidth = req.BeamWidth, NCandidates = req.NCandidates, DvDayFactor = req.DvDayFactor,
                    BalSlack = req.BalSlack, FuelDayFactor = req.FuelDayFactor,
                };
                var bs = new BeamSearch(belt, p)
                {
                    OnProgress = pr =>
                    {
                        job.Depth = pr.Depth;
                        job.BestScore = pr.Best?.Score ?? 0;
                        if (pr.Top != null)
                            job.Log(string.Create(CultureInfo.InvariantCulture,
                                $"depth {pr.Depth,3}  day {pr.Top.TArr,7:F1}  m=({pr.Top.M0:F2}, {pr.Top.M1:F2}, {pr.Top.M2:F2})  fuel {pr.Top.FuelArr:F2}  best {job.BestScore:F3}"));
                    }
                };
                sol = BeamSearch.StateToSolution(bs.Run(ct: job.Cts.Token));
                job.BestScore = Lns.ScoreOf(belt, sol);
                job.Log($"beam search done: {job.BestScore:F4}");
            }
            if (req.LnsMinutes > 0)
            {
                job.Phase = "LNS";
                (sol, double sc) = Lns.RandomLns(belt, sol, req.Seed, TimeSpan.FromMinutes(req.LnsMinutes),
                    line => { job.Log(line); }, job.Cts.Token);
                job.BestScore = sc;
            }
            job.Phase = "verifying";
            var f = SolutionChecker.Check(belt, sol);
            sol.Score = f.Score;
            var name = $"job-{job.Id}";
            sol.Save(Path.Combine(store.ResultsDir, name + ".json"));
            Submission.Write(Path.Combine(store.ResultsDir, $"submission_{name}.json"), sol.ToChromosome(),
                             "C# solver run", string.Create(CultureInfo.InvariantCulture, $"min material {f.Score:F4}"));
            job.ResultName = name;
            job.BestScore = f.Score;
            job.Status = "done";
            job.Log($"saved {name} (score {f.Score:F4})");
        }
        catch (OperationCanceledException)
        {
            job.Status = "cancelled";
            job.Log("cancelled");
        }
        catch (Exception e)
        {
            job.Status = "failed";
            job.Error = e.Message;
            job.Log("error: " + e.Message);
        }
        finally
        {
            job.Phase = "";
            job.Clock.Stop();
        }
    }
}
