using System.Globalization;

namespace MiningBelt.Core;

public sealed class AsteroidBelt
{
    public int Count { get; }
    public double Mu { get; }

    public readonly double[] A, E, Inc, Raan, ArgPeri, M0, Mass;
    public readonly int[] Material;
    public readonly double[] MeanMotion;
    public readonly double[] BOverA;
    public readonly double[] PeriodDays;
    public readonly Vec3[] P, Q, HHat;

    private AsteroidBelt(List<double[]> rows, double mu)
    {
        Count = rows.Count;
        Mu = mu;
        A = new double[Count]; E = new double[Count]; Inc = new double[Count]; Raan = new double[Count];
        ArgPeri = new double[Count]; M0 = new double[Count]; Mass = new double[Count]; Material = new int[Count];
        MeanMotion = new double[Count]; BOverA = new double[Count]; PeriodDays = new double[Count];
        P = new Vec3[Count]; Q = new Vec3[Count]; HHat = new Vec3[Count];

        for (int k = 0; k < Count; k++)
        {
            var r = rows[k];
            A[k] = r[1]; E[k] = r[2]; Inc[k] = r[3]; Raan[k] = r[4]; ArgPeri[k] = r[5]; M0[k] = r[6];
            Mass[k] = r[7]; Material[k] = (int)r[8];

            MeanMotion[k] = Math.Sqrt(mu / (A[k] * A[k] * A[k]));
            BOverA[k] = Math.Sqrt(1.0 - E[k] * E[k]);
            PeriodDays[k] = 2.0 * Math.PI / MeanMotion[k] / Constants.Day2Sec;

            double cW = Math.Cos(Raan[k]), sW = Math.Sin(Raan[k]);
            double cw = Math.Cos(ArgPeri[k]), sw = Math.Sin(ArgPeri[k]);
            double ci = Math.Cos(Inc[k]), si = Math.Sin(Inc[k]);
            P[k] = new Vec3(cW * cw - sW * sw * ci, sW * cw + cW * sw * ci, sw * si);
            Q[k] = new Vec3(-cW * sw - sW * cw * ci, -sW * sw + cW * cw * ci, cw * si);
            HHat[k] = P[k].Cross(Q[k]);
        }
    }

    public static AsteroidBelt Load(string? path = null, double mu = Constants.MuTrappist)
    {
        path ??= DataLocator.FindCandidates();
        var rows = new List<double[]>(Constants.NAsteroids);
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 9) throw new FormatException($"Expected 9 columns, got {parts.Length}: {line}");
            var v = new double[9];
            for (int c = 0; c < 9; c++) v[c] = double.Parse(parts[c], NumberStyles.Float, CultureInfo.InvariantCulture);
            rows.Add(v);
        }
        if (rows.Count != Constants.NAsteroids) throw new FormatException($"Expected 10000 asteroids, got {rows.Count}");
        return new AsteroidBelt(rows, mu);
    }

    public (Vec3 R, Vec3 V) Eph(int id, double tDays)
    {
        double a = A[id], e = E[id];
        double meanAnomaly = M0[id] + MeanMotion[id] * (tDays * Constants.Day2Sec);
        double ecc = Kepler.SolveKepler(meanAnomaly, e);
        double cE = Math.Cos(ecc), sE = Math.Sin(ecc), ba = BOverA[id];
        double x = a * (cE - e);
        double y = a * ba * sE;
        double rmag = a * (1.0 - e * cE);
        double k = Math.Sqrt(Mu * a) / rmag;
        double vx = -k * sE, vy = k * ba * cE;
        return (x * P[id] + y * Q[id], vx * P[id] + vy * Q[id]);
    }
}
