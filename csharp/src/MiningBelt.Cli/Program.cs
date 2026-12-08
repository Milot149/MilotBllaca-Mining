using System.Diagnostics;
using System.Globalization;
using MiningBelt.Core;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

string command = args.Length > 0 ? args[0].ToLowerInvariant() : "demo";
string root;
AsteroidBelt belt;
try
{
    root = DataLocator.FindProjectRoot();
    var sw = Stopwatch.StartNew();
    belt = AsteroidBelt.Load();
    Console.WriteLine($"Loaded {belt.Count} asteroids from {root} in {sw.ElapsedMilliseconds} ms");
}
catch (Exception e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

try
{
    switch (command)
    {
        case "example": Example(belt); break;
        case "analyze": Analyze(belt, args.Length > 1 ? args[1] : Path.Combine(root, "solution.json")); break;
        case "solve": Solve(belt, args); break;
        case "demo": Demo(belt, root); break;
        case "lns": ParallelImprove(belt, args); break;
        default:
            Console.WriteLine("commands: demo | example | analyze [file] | solve [--lns-minutes M] [--seed S] [--start file] [--beam B] [--out file] | lns [--minutes M] [--threads T] [--seed S] [--start file]");
            break;
    }
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine($"Error: {e.Message}");
    return 2;
}

static void Example(AsteroidBelt belt)
{
    Console.WriteLine("\n== Official example (must match the UDP's printed output) ==");
    var f = Evaluator.Fitness(belt, Evaluator.ExampleSolution().ToChromosome(), log: Console.Out);
    bool ok = true;
    for (int i = 0; i < f.Legs.Count; i++)
    {
        double ours = Math.Round(f.Legs[i].Dv, 2), official = Evaluator.OfficialExampleDv[i];
        bool same = Math.Abs(ours - official) < 0.006;
        ok &= same;
        Console.WriteLine($"  leg {i + 1}: official {official,8:F2}  ours {ours,8:F2}  {(same ? "OK" : "MISMATCH")}");
    }
    Console.WriteLine($"score {f.Score:F4} (official 0.5848)  ->  {(ok && Math.Abs(f.Score - 0.5848) < 1e-4 ? "VALIDATED" : "CHECK FAILED")}");
}

static void Analyze(AsteroidBelt belt, string path)
{
    if (!File.Exists(path)) { Console.WriteLine($"No solution at {path}"); return; }
    var sol = Solution.Load(path);
    var r = MissionReport.Build(belt, sol, Path.GetFileNameWithoutExtension(path), pathPoints: 1);
    Console.WriteLine($"\n== {path} ==");
    Console.WriteLine($"score {r.Score:F4}  visits {r.Visits}  materials [{r.Materials[0]:F3} {r.Materials[1]:F3} {r.Materials[2]:F3}]");
    Console.WriteLine($"flight days {r.FlightDays:F0}  mining days {r.MiningDays:F0}  refuel days {r.RefuelDays:F0}  ends day {r.MissionEnd:F0}");
    Console.WriteLine($"total dv {r.TotalDv / 1000:F1} km/s, mean/leg {r.MeanDv:F0} m/s; fuel collected {r.FuelCollected:F2}; min fuel {r.MinFuel:F4}");
    string[] names = { "gold", "platinum", "nickel", "propellant" };
    foreach (var m in r.ByMaterial)
        Console.WriteLine($"  {names[m.Material],-10} visits {m.Visits,2}  mass {m.Mass,6:F2}  mean dv in {m.MeanDv,5:F0} m/s");
    Console.WriteLine($"constraints: eq {r.EqConstraint}  max ineq {r.MaxIneqConstraint:E2}");
}

static State RunBeam(AsteroidBelt belt, BeamParams p)
{
    var bs = new BeamSearch(belt, p)
    {
        OnProgress = pr =>
        {
            if (pr.Top != null && (pr.Depth % 5 == 0 || pr.Depth < 3))
                Console.WriteLine($"depth {pr.Depth,3}  t={pr.Top.TArr,7:F1}  m=({pr.Top.M0:F2}, {pr.Top.M1:F2}, {pr.Top.M2:F2})  " +
                                  $"fuel={pr.Top.FuelArr:F2}  best={(pr.Best?.Score ?? 0):F3}  [{pr.Elapsed.TotalSeconds:F1}s]");
        }
    };
    return bs.Run();
}

static void SaveAll(AsteroidBelt belt, Solution sol, string outPath, string label)
{
    var f = SolutionChecker.Check(belt, sol);
    sol.Score = f.Score;
    sol.Save(outPath);
    string sub = Path.Combine(Path.GetDirectoryName(outPath)!, "submission_" + Path.GetFileName(outPath));
    Submission.Write(sub, sol.ToChromosome(), label, $"min material {f.Score:F4}");
    Console.WriteLine($"saved {outPath} (score {f.Score:F4}, {f.Visited} visits) and {sub}");
}

static void Solve(AsteroidBelt belt, string[] args)
{
    string? Opt(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
    double lnsMinutes = double.Parse(Opt("--lns-minutes") ?? "0", CultureInfo.InvariantCulture);
    int seed = int.Parse(Opt("--seed") ?? "1", CultureInfo.InvariantCulture);
    int beam = int.Parse(Opt("--beam") ?? "60", CultureInfo.InvariantCulture);
    string outPath = Opt("--out") ?? Path.Combine(DataLocator.ResultsDir(), "solution_cs.json");
    string? start = Opt("--start");

    Solution sol;
    var sw = Stopwatch.StartNew();
    if (start != null)
    {
        sol = Solution.Load(start);
        Console.WriteLine($"loaded {start}: score {Lns.ScoreOf(belt, sol):F4}");
    }
    else
    {
        var best = RunBeam(belt, new BeamParams { BeamWidth = beam });
        sol = BeamSearch.StateToSolution(best);
        Console.WriteLine($"beam search: {Lns.ScoreOf(belt, sol):F4}  [{sw.Elapsed.TotalSeconds:F1}s]");
    }
    if (lnsMinutes > 0)
        (sol, _) = Lns.RandomLns(belt, sol, seed, TimeSpan.FromMinutes(lnsMinutes), Console.WriteLine);
    SaveAll(belt, sol, outPath, lnsMinutes > 0 ? "C# beam search + LNS" : "C# beam search");
}

static void Demo(AsteroidBelt belt, string root)
{
    Example(belt);
    Analyze(belt, Path.Combine(root, "solution.json"));
    Console.WriteLine("\n== Beam search (C#, all CPU cores) ==");
    var sw = Stopwatch.StartNew();
    var best = RunBeam(belt, new BeamParams());
    var sol = BeamSearch.StateToSolution(best);
    Console.WriteLine($"beam search finished in {sw.Elapsed.TotalSeconds:F1}s with score {Lns.ScoreOf(belt, sol):F4}");
    var outPath = Path.Combine(DataLocator.ResultsDir(), "solution_cs.json");
    SaveAll(belt, sol, outPath, "C# beam search");
    Analyze(belt, outPath);
}

static void ParallelImprove(AsteroidBelt belt, string[] args)
{
    string? Opt(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
    double minutes = double.Parse(Opt("--minutes") ?? "60", CultureInfo.InvariantCulture);
    int threads = int.Parse(Opt("--threads") ?? Math.Max(1, Environment.ProcessorCount - 1).ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    int seed = int.Parse(Opt("--seed") ?? DateTime.Now.ToString("HHmmss", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    string results = DataLocator.ResultsDir();
    string outPath = Path.Combine(results, "solution_lns.json");
    string beamPath = Path.Combine(results, "solution_cs.json");
    string logPath = Path.Combine(results, "lns_log.txt");

    var candidates = Opt("--start") is { } s ? new List<string> { s } : new List<string> { outPath, beamPath };
    Solution? start = null;
    double startScore = double.NegativeInfinity;
    string startName = "";
    foreach (var c in candidates.Where(File.Exists))
    {
        var sol = Solution.Load(c);
        double sc = SolutionChecker.Check(belt, sol).Score;
        Console.WriteLine($"  {c}: {sc:F4}");
        if (sc > startScore) { start = sol; startScore = sc; startName = c; }
    }
    if (start == null)
    {
        Console.WriteLine("No C# tour yet: running the beam search first.");
        var sw = Stopwatch.StartNew();
        start = BeamSearch.StateToSolution(RunBeam(belt, new BeamParams()));
        Console.WriteLine($"beam search finished in {sw.Elapsed.TotalSeconds:F1}s");
        SaveAll(belt, start, beamPath, "C# beam search");
        startScore = Lns.ScoreOf(belt, start);
        startName = beamPath;
    }

    void Log(string line)
    {
        Console.WriteLine(line);
        File.AppendAllText(logPath, line + Environment.NewLine);
    }
    Log($"=== {DateTime.Now:yyyy-MM-dd HH:mm} start from {startName} ({startScore:F4}), seed {seed}, {threads} workers");
    Console.WriteLine("Press Ctrl+C to stop early (or just close the window): the best tour is saved after every improvement.\n");

    using var cts = new CancellationTokenSource();
    Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); Console.WriteLine("stopping after the current repairs..."); };

    var (best, score) = Lns.ParallelLns(belt, start, TimeSpan.FromMinutes(minutes), threads, seed,
        onImprovement: (sol, sc) => SaveAll(belt, sol, outPath, "C# beam search + parallel LNS"),
        log: Log, ct: cts.Token);
    Log($"best tour: {score:F4} (started at {startScore:F4}) -> {outPath}");
}

