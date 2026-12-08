namespace MiningBelt.Core;

public sealed record LegView(
    int Index, int Ast, int Material, double Mass,
    double TDep, double TArr, double TM, double Tof, double Dv,
    double FuelArr, double FuelAfter, double Gain, double[] Cumulative,
    double[][] Path);

public sealed record MaterialStat(int Material, int Visits, double Mass, double MeanDv);

public sealed record MissionReport(
    string Name, double Score, double[] Materials, double FuelCollected, int Visits,
    double TotalDv, double MeanDv, double FlightDays, double MiningDays, double RefuelDays, double MissionEnd,
    int StartAst, double StartTArr, double StartStay, double[] StartPos,
    List<LegView> Legs, List<MaterialStat> ByMaterial,
    double EqConstraint, double MaxIneqConstraint, double MinFuel)
{
    public static MissionReport Build(AsteroidBelt b, Solution s, string name, int pathPoints = 32)
    {
        var f = Evaluator.Fitness(b, s.ToChromosome());
        var legs = new List<LegView>();
        double c0 = 0, c1 = 0, c2 = 0, flight = 0, mining = 0, refuel = 0;
        for (int i = 0; i < f.Legs.Count; i++)
        {
            var leg = f.Legs[i];
            int prev = s.Ids[i];
            double tDep = s.TArr[i] + s.TM[i];
            if (leg.Mat == 0) c0 += leg.Gain; else if (leg.Mat == 1) c1 += leg.Gain; else if (leg.Mat == 2) c2 += leg.Gain;
            double fuelArr = leg.Mat == 3 ? leg.Fuel - leg.Gain : leg.Fuel;
            flight += leg.Tof;
            double working = Math.Min(leg.TM, leg.Gain * Constants.TimeToMineFully);
            if (leg.Mat == 3) refuel += working; else mining += working;
            legs.Add(new LegView(i + 1, leg.Ast, leg.Mat, b.Mass[leg.Ast], tDep, leg.TArr, leg.TM, leg.Tof, leg.Dv,
                fuelArr, leg.Fuel, leg.Gain, new[] { c0, c1, c2 }, Arc(b, prev, tDep, leg.Ast, leg.TArr, pathPoints)));
        }
        var byMat = Enumerable.Range(0, 4).Select(k =>
        {
            var ls = f.Legs.Where(l => l.Mat == k).ToList();
            return new MaterialStat(k, ls.Count, ls.Sum(l => l.Gain), ls.Count > 0 ? ls.Average(l => l.Dv) : 0.0);
        }).ToList();
        var start = b.Eph(s.Ids[0], s.TArr[0]).R;
        double totalDv = f.Legs.Sum(l => l.Dv);
        var last = f.Legs.Count > 0 ? f.Legs[^1] : null;
        return new MissionReport(name, f.Score, f.Materials, f.FuelCollected, f.Visited,
            totalDv, f.Legs.Count > 0 ? totalDv / f.Legs.Count : 0, flight, mining, refuel,
            last != null ? last.TArr + last.TM : s.TArr[0],
            s.Ids[0], s.TArr[0], s.TM[0], new[] { R(start.X / 1e9), R(start.Y / 1e9) },
            legs, byMat, f.EqConstraint, f.MaxIneqConstraint, f.MinFuel);
    }

    public static double[][] Arc(AsteroidBelt b, int src, double tDep, int dst, double tArr, int points)
    {
        var (r1, _) = b.Eph(src, tDep);
        var (r2, _) = b.Eph(dst, tArr);
        double tof = (tArr - tDep) * Constants.Day2Sec;
        var pts = new double[points + 1][];
        bool ok = Lambert.Solve(r1, r2, tof, b.Mu, out var v1, out _);
        for (int k = 0; k <= points; k++)
        {
            double frac = (double)k / points;
            Vec3 r;
            if (!ok || !Kepler.Propagate(r1, v1, frac * tof, b.Mu, out r, out _)) r = r1 + frac * (r2 - r1);
            pts[k] = new[] { R(r.X / 1e9), R(r.Y / 1e9) };
        }
        return pts;
    }

    private static double R(double v) => Math.Round(v, 3);
}
