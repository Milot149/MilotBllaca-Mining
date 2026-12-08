using System.Globalization;

namespace MiningBelt.Core;

public sealed record Leg(int Ast, double TArr, double TM, double Tof, double Dv, double Fuel, int Mat, double Gain);

public sealed class FitnessResult
{
    public double Score { get; init; }
    public double EqConstraint { get; init; }
    public double MaxIneqConstraint { get; init; }
    public double[] IneqConstraints { get; init; } = Array.Empty<double>();
    public double[] Materials { get; init; } = new double[3];
    public double FuelCollected { get; init; }
    public int Visited { get; init; }
    public double MinFuel { get; init; }
    public List<Leg> Legs { get; init; } = new();
}

public static class Evaluator
{
    public static double TransferDv(AsteroidBelt b, int src, double tDep, int dst, double tArr)
    {
        var (r1, v1) = b.Eph(src, tDep);
        var (r2, v2) = b.Eph(dst, tArr);
        double tof = (tArr - tDep) * Constants.Day2Sec;
        if (!Lambert.Solve(r1, r2, tof, b.Mu, out var l1, out var l2)) return double.PositiveInfinity;
        return (v1 - l1).Norm() + (v2 - l2).Norm();
    }

    public static double[] ConvertToChromosome(IReadOnlyList<double> tArr, IReadOnlyList<double> tM,
                                               IReadOnlyList<int> ids, bool checkCorrectness = true)
    {
        int n = ids.Count;
        if (checkCorrectness)
        {
            if (tArr.Count != n || tM.Count != n) throw new ArgumentException("t_arr, t_m and ids must have equal length");
            if (new HashSet<int>(ids).Count != n) throw new ArgumentException("Asteroid IDs must be unique");
        }
        int N = Constants.NAsteroids;
        var chrom = new double[3 * N];
        var used = new HashSet<int>(ids);
        for (int i = 0; i < n; i++)
        {
            chrom[i] = tArr[i];
            chrom[N + i] = tM[i];
            chrom[2 * N + i] = ids[i];
        }
        int pos = 2 * N + n;
        for (int k = 0; k < N; k++) if (!used.Contains(k)) chrom[pos++] = k;
        return chrom;
    }

    public static FitnessResult Fitness(AsteroidBelt b, IReadOnlyList<double> x,
                                        double windowEnd = Constants.MissionDays, TextWriter? log = null)
    {
        double fuel = 1.0;
        int visited = 0;
        int n = x.Count / 3;
        var material = new double[4];
        var legs = new List<Leg>();
        log?.WriteLine("ID\tt0\tFuel \tDV \t  Material ID\t Prepared \t \tScore");

        for (int i = 1; i < n; i++)
        {
            int cur = (int)x[2 * n + i];
            int prev = (int)x[2 * n + i - 1];
            double tArr = x[i];

            if (tArr - x[0] > windowEnd) { log?.WriteLine("Mission window exceeded"); break; }
            double tof = tArr - x[i - 1] - x[n + i - 1];
            if (tof < Constants.MinTof) { log?.WriteLine("Time of flight too short or reached of chain."); break; }
            double dv = TransferDv(b, prev, x[i - 1] + x[n + i - 1], cur, tArr);
            fuel -= dv / Constants.DvPerFuel;
            if (!(fuel >= 0)) { log?.WriteLine("Out of fuel"); break; }

            int mat = b.Material[cur];
            double gain = Math.Min(b.Mass[cur], x[n + i] / Constants.TimeToMineFully);
            material[mat] += gain;
            if (mat == 3) fuel = Math.Min(1.0, fuel + gain);

            legs.Add(new Leg(cur, tArr, x[n + i], tof, dv, fuel, mat, gain));
            if (log != null)
            {
                string tank = Inv($"{material[0]:F2}|{material[1]:F2}|{material[2]:F2}");
                double score = Math.Min(material[0], Math.Min(material[1], material[2]));
                log.WriteLine(Inv($"{cur}\t{tArr,-4:F2}\t{fuel,-7:F2}\t{dv,-8:F2}\t{mat}\t {tank}\t\t{score:F2}"));
            }
            visited++;
        }

        double obj = Math.Min(material[0], Math.Min(material[1], material[2]));
        var head = new HashSet<int>();
        for (int k = 0; k < visited; k++) head.Add((int)x[2 * n + k]);
        double ec = head.Count - visited;
        var ic = new double[Math.Max(0, n - 1)];
        for (int i = 1; i < visited; i++) ic[i] = x[i - 1] + x[n + i - 1] - x[i];

        return new FitnessResult
        {
            Score = obj,
            EqConstraint = ec,
            IneqConstraints = ic,
            MaxIneqConstraint = ic.Length > 0 ? ic.Max() : 0.0,
            Materials = new[] { material[0], material[1], material[2] },
            FuelCollected = material[3],
            Visited = visited,
            MinFuel = legs.Count > 0 ? legs.Min(l => l.Fuel) : 1.0,
            Legs = legs,
        };
    }

    public static Solution ExampleSolution() => new()
    {
        TArr = new() { 0, 11.0, 45.98091676982585, 98.86574387748259, 144.3421379448264,
                       178.78720680368133, 198.49061810149578, 236.39180345018394, 268.4772894184571 },
        TM = new() { 0, 18.980916769828053, 22.88482710766111, 29.47639406736512, 17.445068858837555,
                     18.703411297804774, 19.901185348707877, 24.085485968277332, 17.543366859589646 },
        Ids = new() { 0, 1446, 5131, 4449, 8091, 1516, 151, 4905, 8490 },
    };

    public static readonly double[] OfficialExampleDv = { 5553.30, 805.87, 847.84, 716.05, 928.60, 4127.70, 3031.92, 4376.36 };
    public const double OfficialExampleScore = 0.5847788953;

    internal static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
