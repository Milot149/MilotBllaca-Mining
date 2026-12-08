using System.Text.Json;
using System.Text.Json.Serialization;

namespace MiningBelt.Core;

public sealed class Solution
{
    [JsonPropertyName("t_arr")] public List<double> TArr { get; set; } = new();
    [JsonPropertyName("t_m")] public List<double> TM { get; set; } = new();
    [JsonPropertyName("ids")] public List<int> Ids { get; set; } = new();
    [JsonPropertyName("score")] public double? Score { get; set; }

    public double[] ToChromosome() => Evaluator.ConvertToChromosome(TArr, TM, Ids);

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    public static Solution Load(string path) =>
        JsonSerializer.Deserialize<Solution>(File.ReadAllText(path))
        ?? throw new InvalidDataException($"Could not read a solution from {path}");

    public void Save(string path) => File.WriteAllText(path, JsonSerializer.Serialize(this, Indented));
}

public static class Submission
{
    public static void Write(string path, double[] decisionVector, string name = "", string description = "")
    {
        var payload = new[]
        {
            new Dictionary<string, object>
            {
                ["decisionVector"] = decisionVector,
                ["problem"] = "mine-the-belt",
                ["challenge"] = "spoc-mining",
                ["name"] = name,
                ["description"] = description,
            }
        };
        File.WriteAllText(path, JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
    }
}

public static class SolutionChecker
{
    public static FitnessResult Check(AsteroidBelt b, Solution s)
    {
        var t = s.TArr; var tm = s.TM; var ids = s.Ids;
        if (new HashSet<int>(ids).Count != ids.Count) throw new InvalidOperationException("an asteroid is visited twice");
        for (int k = 0; k + 1 < t.Count; k++)
            if (!(t[k] < t[k + 1])) throw new InvalidOperationException("arrival times are not increasing");
        if (t[0] < 0 || t[^1] > Constants.MissionDays) throw new InvalidOperationException("outside the mission window");
        foreach (var d in tm)
            if (d < Constants.MinStay - 1e-9 || d > Constants.MaxStay + 1e-9)
                throw new InvalidOperationException($"stay {d} outside [1, 60] days");
        var f = Evaluator.Fitness(b, s.ToChromosome());
        if (f.Visited != ids.Count - 1) throw new InvalidOperationException("a planned leg was cut (fuel or time)");
        if (f.EqConstraint != 0 || f.MaxIneqConstraint > 1e-9) throw new InvalidOperationException("UDP constraint violated");
        return f;
    }
}
