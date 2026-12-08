using MiningBelt.Core;

namespace MiningBelt.Api;

public sealed record SolutionInfo(string Name, string Label, double Score, int Visits, DateTime Modified);

public sealed class SolutionStore(AsteroidBelt belt)
{
    private readonly string root = DataLocator.FindProjectRoot();
    private readonly Dictionary<string, (DateTime Stamp, MissionReport Report)> cache = new();
    private readonly object gate = new();

    public string ResultsDir => DataLocator.ResultsDir();

    private Dictionary<string, (string Path, string Label)> Files()
    {
        var map = new Dictionary<string, (string Path, string Label)>(StringComparer.OrdinalIgnoreCase);
        var py = Path.Combine(root, "solution.json");
        if (File.Exists(py)) map["solution"] = (py, "Python final (solution.json)");
        foreach (var f in Directory.EnumerateFiles(ResultsDir, "*.json"))
        {
            var name = Path.GetFileNameWithoutExtension(f);
            if (name.StartsWith("submission", StringComparison.OrdinalIgnoreCase)) continue;
            map[name] = (f, name.StartsWith("job-") ? $"C# run {name[4..]}" : $"C# {name}");
        }
        return map;
    }

    public List<SolutionInfo> List()
    {
        var list = new List<SolutionInfo>();
        foreach (var (name, (path, label)) in Files())
        {
            try
            {
                var r = Report(name)!;
                list.Add(new SolutionInfo(name, label, r.Score, r.Visits, File.GetLastWriteTimeUtc(path)));
            }
            catch {  }
        }
        return list.OrderByDescending(s => s.Score).ToList();
    }

    public string? PathOf(string name) => Files().TryGetValue(name, out var v) ? v.Path : null;

    public MissionReport? Report(string name)
    {
        var path = PathOf(name);
        if (path == null) return null;
        var stamp = File.GetLastWriteTimeUtc(path);
        lock (gate)
        {
            if (cache.TryGetValue(name, out var hit) && hit.Stamp == stamp) return hit.Report;
        }
        var report = MissionReport.Build(belt, Solution.Load(path), name);
        lock (gate) cache[name] = (stamp, report);
        return report;
    }
}
