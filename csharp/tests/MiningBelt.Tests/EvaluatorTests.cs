using MiningBelt.Core;

namespace MiningBelt.Tests;

public class EvaluatorTests
{
    private static readonly double[] OfficialFuel = { 0.44, 0.36, 0.28, 0.21, 0.74, 0.33, 0.83, 0.39 };

    private static double[] Chrom(double[] t, double[] tm, int[] ids) => Evaluator.ConvertToChromosome(t, tm, ids);

    [Fact]
    public void OfficialExampleIsReproduced()
    {
        var f = Evaluator.Fitness(TestData.Belt, Evaluator.ExampleSolution().ToChromosome());
        Assert.Equal(8, f.Legs.Count);
        for (int i = 0; i < 8; i++)
        {
            Assert.Equal(Evaluator.OfficialExampleDv[i], Math.Round(f.Legs[i].Dv, 2), 6);
            Assert.Equal(OfficialFuel[i], Math.Round(f.Legs[i].Fuel, 2), 6);
        }
        Assert.Equal(Evaluator.OfficialExampleScore, f.Score, 6);
        Assert.Equal(0, f.EqConstraint);
        Assert.True(f.MaxIneqConstraint <= 0);
    }

    [Fact]
    public void ChromosomeIsAPermutation()
    {
        var x = Evaluator.ExampleSolution().ToChromosome();
        Assert.Equal(30000, x.Length);
        var ids = x.Skip(20000).Select(v => (int)v).OrderBy(v => v).ToArray();
        Assert.Equal(Enumerable.Range(0, 10000), ids);
    }

    [Fact]
    public void OnlyStartScoresZero()
    {
        var f = Evaluator.Fitness(TestData.Belt, Chrom(new[] { 0.0 }, new[] { 0.0 }, new[] { 7 }));
        Assert.Equal(0, f.Score);
        Assert.Equal(0, f.Visited);
    }

    [Fact]
    public void OutOfFuelTruncatesTheChain()
    {
        var f = Evaluator.Fitness(TestData.Belt, Chrom(new[] { 0, 11.0, 60.0 }, new[] { 0, 18.98, 20 }, new[] { 0, 1446, 9000 }));
        Assert.True(f.Visited <= 2);
        Assert.True(f.MinFuel >= 0);
    }

    [Fact]
    public void ArrivalAfterTheWindowIsNotCounted()
    {
        var f = Evaluator.Fitness(TestData.Belt, Chrom(new[] { 0, 11.0, Constants.MissionDays + 5 }, new[] { 0, 18.98, 10 }, new[] { 0, 1446, 5131 }));
        Assert.Equal(1, f.Visited);
    }

    [Fact]
    public void FlightShorterThanATenthOfADayStopsTheChain()
    {
        var f = Evaluator.Fitness(TestData.Belt, Chrom(new[] { 0, 11.0, 30.0 }, new[] { 0, 18.95, 5 }, new[] { 0, 1446, 5131 }));
        Assert.Equal(1, f.Visited);
    }

    [Fact]
    public void MiningIsCappedByMass()
    {
        var f = Evaluator.Fitness(TestData.Belt, Chrom(new[] { 0, 11.0 }, new[] { 0, 60.0 }, new[] { 0, 1446 }));
        Assert.Equal(TestData.Belt.Mass[1446], f.Materials[0], 12);
    }

    [Fact]
    public void DuplicateVisitViolatesTheEqualityConstraint()
    {
        var x = new double[30000];
        double[] t = { 0, 11.0, 20.0, 45.98 }, tm = { 0, 5.0, 9.98, 22.88 }; int[] ids = { 0, 1446, 1446, 5131 };
        for (int i = 0; i < 4; i++) { x[i] = t[i]; x[10000 + i] = tm[i]; x[20000 + i] = ids[i]; }
        var f = Evaluator.Fitness(TestData.Belt, x);
        Assert.Equal(3, f.Visited);
        Assert.Equal(-1, f.EqConstraint);
    }

    [Fact]
    public void DuplicateInLastPositionIsNotSeenByTheOfficialCode()
    {
        var x = new double[30000];
        double[] t = { 0, 11.0, 40.0 }, tm = { 0, 18.98, 5.0 }; int[] ids = { 0, 1446, 1446 };
        for (int i = 0; i < 3; i++) { x[i] = t[i]; x[10000 + i] = tm[i]; x[20000 + i] = ids[i]; }
        Assert.Equal(0, Evaluator.Fitness(TestData.Belt, x).EqConstraint);
    }
}
