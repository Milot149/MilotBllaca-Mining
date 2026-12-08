using MiningBelt.Core;

namespace MiningBelt.Tests;

internal static class TestData
{
    private static readonly Lazy<AsteroidBelt> belt = new(() => AsteroidBelt.Load());
    public static AsteroidBelt Belt => belt.Value;
    public const double Mu = Constants.MuTrappist;

    public static (Vec3 R, Vec3 V) IntegrateRk4(Vec3 r, Vec3 v, double tof, int steps)
    {
        static Vec3 Acc(Vec3 p) { double n = p.Norm(); return (-Mu / (n * n * n)) * p; }
        double h = tof / steps;
        for (int i = 0; i < steps; i++)
        {
            var k1r = v; var k1v = Acc(r);
            var k2r = v + (h / 2) * k1v; var k2v = Acc(r + (h / 2) * k1r);
            var k3r = v + (h / 2) * k2v; var k3v = Acc(r + (h / 2) * k2r);
            var k4r = v + h * k3v; var k4v = Acc(r + h * k3r);
            r = r + (h / 6) * (k1r + 2 * k2r + 2 * k3r + k4r);
            v = v + (h / 6) * (k1v + 2 * k2v + 2 * k3v + k4v);
        }
        return (r, v);
    }
}

public class KeplerTests
{
    [Fact]
    public void KeplerEquationResidualIsTiny()
    {
        var rng = new Random(42);
        for (int k = 0; k < 5000; k++)
        {
            double M = rng.NextDouble() * 20 - 10, e = rng.NextDouble() * 0.9;
            double E = Kepler.SolveKepler(M, e);
            double m = M % (2 * Math.PI); if (m < 0) m += 2 * Math.PI;
            Assert.True(Math.Abs(E - e * Math.Sin(E) - m) < 1e-12);
        }
    }

    [Fact]
    public void CircularOrbitGivesEqualAnomalies()
    {
        for (double M = 0; M < 6; M += 1) Assert.Equal(M, Kepler.SolveKepler(M, 0.0), 12);
    }

    [Fact]
    public void EphemerisConservesEnergyAndPlane()
    {
        var b = TestData.Belt; var rng = new Random(1);
        for (int k = 0; k < 500; k++)
        {
            int id = rng.Next(b.Count); double t = rng.NextDouble() * 1827;
            var (r, v) = b.Eph(id, t);
            double energy = v.Dot(v) / 2 - b.Mu / r.Norm();
            Assert.True(Math.Abs(energy / (-b.Mu / (2 * b.A[id])) - 1) < 1e-10);
            var h = r.Cross(v).Unit();
            Assert.True((h - b.HHat[id]).Norm() < 1e-10);
        }
    }

    [Fact]
    public void EphemerisIsPeriodic()
    {
        var b = TestData.Belt;
        for (int id = 0; id < 50; id++)
        {
            var r1 = b.Eph(id, 100).R;
            var r2 = b.Eph(id, 100 + b.PeriodDays[id]).R;
            Assert.True((r1 - r2).Norm() / r1.Norm() < 1e-8);
        }
    }

    [Fact]
    public void PropagateAgreesWithEphemeris()
    {
        var b = TestData.Belt;
        for (int id = 0; id < 30; id++)
        {
            var (r0, v0) = b.Eph(id, 50);
            Assert.True(Kepler.Propagate(r0, v0, 37.5 * Constants.Day2Sec, b.Mu, out var r, out var v));
            var (re, ve) = b.Eph(id, 87.5);
            Assert.True((r - re).Norm() / re.Norm() < 1e-9);
            Assert.True((v - ve).Norm() / ve.Norm() < 1e-9);
        }
    }
}

public class LambertTests
{
    [Fact]
    public void LambertArcReachesTargetUnderNumericalIntegration()
    {
        var b = TestData.Belt; var rng = new Random(7);
        for (int k = 0; k < 8; k++)
        {
            int i = rng.Next(b.Count), j = rng.Next(b.Count);
            double t0 = rng.NextDouble() * 1500, tofDays = 1 + rng.NextDouble() * 119;
            var r1 = b.Eph(i, t0).R; var r2 = b.Eph(j, t0 + tofDays).R;
            double tof = tofDays * Constants.Day2Sec;
            Assert.True(Lambert.Solve(r1, r2, tof, b.Mu, out var v1, out var v2));
            var (rf, vf) = TestData.IntegrateRk4(r1, v1, tof, 40000);
            Assert.True((rf - r2).Norm() / r2.Norm() < 1e-7, $"position error case {k}");
            Assert.True((vf - v2).Norm() / v2.Norm() < 1e-6, $"velocity error case {k}");
        }
    }

    [Fact]
    public void LambertArcReachesTargetUnderKeplerPropagation()
    {
        var b = TestData.Belt; var rng = new Random(11);
        int checkedCases = 0;
        for (int k = 0; k < 200 && checkedCases < 50; k++)
        {
            int i = rng.Next(b.Count), j = rng.Next(b.Count);
            double t0 = rng.NextDouble() * 1500, tofDays = 2 + rng.NextDouble() * 60;
            var r1 = b.Eph(i, t0).R; var r2 = b.Eph(j, t0 + tofDays).R;
            double tof = tofDays * Constants.Day2Sec;
            Assert.True(Lambert.Solve(r1, r2, tof, b.Mu, out var v1, out _));
            if (!Kepler.Propagate(r1, v1, tof, b.Mu, out var rf, out _)) continue;
            Assert.True((rf - r2).Norm() / r2.Norm() < 1e-8);
            checkedCases++;
        }
        Assert.True(checkedCases >= 30);
    }

    [Fact]
    public void LeavingAndRejoiningTheSameAsteroidIsFree()
    {
        Assert.True(Evaluator.TransferDv(TestData.Belt, 5, 100.0, 5, 103.0) < 1.0);
    }
}
