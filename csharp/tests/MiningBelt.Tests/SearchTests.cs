using MiningBelt.Core;

namespace MiningBelt.Tests;

public class SearchTests
{
    private static string PythonSolution => Path.Combine(DataLocator.FindProjectRoot(), "solution.json");

    [Fact]
    public void PythonSolutionScoresTheSameInCSharp()
    {
        if (!File.Exists(PythonSolution)) return;
        var sol = Solution.Load(PythonSolution);
        var f = SolutionChecker.Check(TestData.Belt, sol);
        Assert.Equal(sol.Score!.Value, f.Score, 6);
    }

    [Fact]
    public void StateRoundTripRebuildsTheSameTour()
    {
        if (!File.Exists(PythonSolution)) return;
        var sol = Solution.Load(PythonSolution);
        var bs = new BeamSearch(TestData.Belt);
        var st = bs.SolutionToState(sol, sol.Ids.Count - 1);
        var back = BeamSearch.StateToSolution(st);
        Assert.Equal(sol.Ids, back.Ids);
        Assert.Equal(sol.Score!.Value, st.Score, 6);
        Assert.Equal(sol.Score!.Value, Lns.ScoreOf(TestData.Belt, back), 6);
    }

    [Fact]
    public void BeamSearchReproducesThePythonResult()
    {
        var best = new BeamSearch(TestData.Belt).Run();
        var sol = BeamSearch.StateToSolution(best);
        var f = SolutionChecker.Check(TestData.Belt, sol);
        Assert.Equal(best.Score, f.Score, 9);
        Assert.Equal(10.2093, f.Score, 4);
    }

    [Fact]
    public void ParallelLnsNeverMakesTheTourWorse()
    {
        var start = BeamSearch.StateToSolution(new BeamSearch(TestData.Belt).Run());
        double startScore = Lns.ScoreOf(TestData.Belt, start);
        var (best, score) = Lns.ParallelLns(TestData.Belt, start, TimeSpan.FromSeconds(1), workers: 2, seed: 7,
            cutLo: 0.90, cutHi: 0.97);
        Assert.True(score >= startScore - 1e-9);
        Assert.Equal(score, SolutionChecker.Check(TestData.Belt, best).Score, 9);
    }

    [Fact]
    public void SolutionJsonRoundTrips()
    {
        var sol = Evaluator.ExampleSolution();
        var path = Path.Combine(Path.GetTempPath(), $"mining_test_{Guid.NewGuid():N}.json");
        sol.Save(path);
        var back = Solution.Load(path);
        File.Delete(path);
        Assert.Equal(sol.Ids, back.Ids);
        Assert.Equal(sol.TArr, back.TArr);
    }
}
