using System.Diagnostics;

namespace MiningBelt.Core;

public sealed record BeamParams
{
    public int BeamWidth { get; init; } = 60;
    public int NCandidates { get; init; } = 100;
    public int NFuelCand { get; init; } = 25;
    public int NPlatCand { get; init; } = 25;
    public double Slack { get; init; } = 2.5;
    public double BalSlack { get; init; } = 3.5;
    public double FuelSafe { get; init; } = 0.25;
    public double FuelRisk { get; init; } = 4.0;
    public double[] Waits { get; init; } = { 0, 8, 16, 28 };
    public double[] Tofs { get; init; } = { 6, 10, 14, 18, 23, 29, 36, 45, 56 };
    public double Target { get; init; } = 11.0;
    public double[] WMaterial { get; init; } = { 1, 1, 1 };
    public double? Rho { get; init; }
    public double FuelDayFactor { get; init; } = 1.2;
    public double DvDayFactor { get; init; } = 1.7;
    public int PerNode { get; init; } = 2;
    public int PerParent { get; init; } = 12;
    public double FuelMargin { get; init; } = 5e-4;
    public double Lead { get; init; } = 15.0;
    public double PhaseW { get; init; } = 0.25;
    public int NStarts { get; init; } = 300;
    public int RefineIters { get; init; } = 6;
    public int MaxDegreeOfParallelism { get; init; } = -1;
}

public sealed class State
{
    public int Ast;
    public double TArr;
    public double StayMin;
    public double FuelArr;
    public double M0, M1, M2;
    public State? Parent;
    public double Dv;
    public double ParentStay;
    public double Value;
    public int Depth;

    public double Score => Math.Min(M0, Math.Min(M1, M2));
    public double MaterialOf(int k) => k == 0 ? M0 : k == 1 ? M1 : M2;

    public IEnumerable<State> Chain()
    {
        for (var s = this; s != null; s = s.Parent) yield return s;
    }
}

public sealed record SearchProgress(int Depth, State? Top, State? Best, TimeSpan Elapsed);

public sealed class BeamSearch
{
    private static readonly (double Dw, double Dt)[] Dirs =
        { (1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1) };

    private readonly AsteroidBelt b;
    private readonly double rho;
    private readonly Dictionary<int, (Vec3[] R, double[] Rn)> cache = new();
    private readonly object cacheLock = new();

    public BeamParams Params { get; }
    public Action<SearchProgress>? OnProgress { get; set; }

    public BeamSearch(AsteroidBelt belt, BeamParams? parameters = null)
    {
        b = belt;
        Params = parameters ?? new BeamParams();
        rho = Params.Rho ?? Params.WMaterial.Sum() * Params.Target / Constants.MissionDays;
    }

    public double Value(double m0, double m1, double m2, double tReady, double fuel)
    {
        var p = Params;
        double mn = Math.Min(m0, Math.Min(m1, m2));
        double cap = Math.Min(p.Target, Math.Min(p.Target * tReady / Constants.MissionDays + p.Slack, mn + p.BalSlack));
        double useful = p.WMaterial[0] * Math.Min(m0, cap) + p.WMaterial[1] * Math.Min(m1, cap) + p.WMaterial[2] * Math.Min(m2, cap);
        double tEff = tReady + p.FuelDayFactor * Constants.TimeToMineFully * (1.0 - fuel);
        double low = Math.Max(0.0, p.FuelSafe - fuel);
        return useful - rho * tEff - p.FuelRisk * low * low;
    }

    public double MiningTime(int ast, double fuelArr)
    {
        double mass = b.Mass[ast];
        if (b.Material[ast] == 3)
        {
            double need = Math.Min(mass, Math.Max(0.0, 1.0 - fuelArr));
            return Math.Max(Constants.MinStay, Constants.TimeToMineFully * need);
        }
        return Math.Max(Constants.MinStay, Constants.TimeToMineFully * mass);
    }

    public double FuelAtDeparture(State s, double wait)
    {
        if (s.Parent != null && b.Material[s.Ast] == 3)
        {
            double gain = Math.Min(b.Mass[s.Ast], (s.StayMin + wait) / Constants.TimeToMineFully);
            return Math.Min(1.0, s.FuelArr + gain);
        }
        return s.FuelArr;
    }

    private (Vec3[] R, double[] Rn) Snapshot(double t)
    {
        int key = (int)Math.Round(t / 2.0);
        lock (cacheLock)
        {
            if (cache.TryGetValue(key, out var hit)) return hit;
        }
        var r = new Vec3[b.Count];
        var rn = new double[b.Count];
        for (int j = 0; j < b.Count; j++)
        {
            r[j] = b.Eph(j, key * 2.0).R;
            rn[j] = r[j].Norm();
        }
        lock (cacheLock)
        {
            cache.TryAdd(key, (r, rn));
            return cache[key];
        }
    }

    private int[] ProxyCandidates(State s, double tDep, bool[] visited, bool[] capped)
    {
        var p = Params;
        var (R, Rn) = Snapshot(tDep + p.Lead);
        Vec3 hs = b.HHat[s.Ast], rs = R[s.Ast];
        double aS = b.A[s.Ast], rnS = Rn[s.Ast];
        int n = b.Count;
        var cost = new double[n];
        for (int j = 0; j < n; j++)
        {
            int mat = b.Material[j];
            if (visited[j] || (mat < 3 && capped[mat])) { cost[j] = double.PositiveInfinity; continue; }
            double th = Math.Acos(Math.Clamp(b.HHat[j].Dot(hs), -1.0, 1.0));
            double da = (b.A[j] - aS) / (2.0 * aS);
            double ang = Math.Acos(Math.Clamp(R[j].Dot(rs) / (Rn[j] * rnS), -1.0, 1.0));
            double ph = p.PhaseW * ang;
            cost[j] = da * da + th * th + ph * ph;
        }
        var picks = new SortedSet<int>();
        TopK(cost, j => b.Material[j] != 3, p.NCandidates, picks);
        TopK(cost, j => b.Material[j] == 3, p.NFuelCand, picks);
        TopK(cost, j => b.Material[j] == 1, p.NPlatCand, picks);
        return picks.ToArray();
    }

    private static void TopK(double[] cost, Func<int, bool> keep, int k, SortedSet<int> into)
    {
        if (k <= 0) return;
        var heap = new PriorityQueue<int, double>(Comparer<double>.Create((x, y) => y.CompareTo(x)));
        for (int j = 0; j < cost.Length; j++)
        {
            if (!double.IsFinite(cost[j]) || !keep(j)) continue;
            heap.Enqueue(j, cost[j]);
            if (heap.Count > k) heap.Dequeue();
        }
        while (heap.Count > 0) into.Add(heap.Dequeue());
    }

    private State MakeChild(State s, int j, double wait, double tArr, double dv, double fuelArr)
    {
        int mat = b.Material[j];
        double stay = MiningTime(j, fuelArr);
        double m0 = s.M0, m1 = s.M1, m2 = s.M2, fuelAfter = fuelArr;
        double gain = Math.Min(b.Mass[j], stay / Constants.TimeToMineFully);
        if (mat == 0) m0 += gain;
        else if (mat == 1) m1 += gain;
        else if (mat == 2) m2 += gain;
        else fuelAfter = Math.Min(1.0, fuelArr + gain);
        var c = new State
        {
            Ast = j, TArr = tArr, StayMin = stay, FuelArr = fuelArr, M0 = m0, M1 = m1, M2 = m2,
            Parent = s, Dv = dv, ParentStay = s.StayMin + wait, Depth = s.Depth + 1,
        };
        c.Value = Value(m0, m1, m2, tArr + stay, fuelAfter);
        return c;
    }

    private List<State> ExpandState(State s, bool[] visited)
    {
        var p = Params;
        foreach (var q in s.Chain()) visited[q.Ast] = true;
        try
        {
            var capped = new bool[3];
            for (int k = 0; k < 3; k++) capped[k] = s.MaterialOf(k) >= p.Target;
            double tE = s.TArr + s.StayMin;
            int[] cand = ProxyCandidates(s, tE, visited, capped);
            double gamma = p.DvDayFactor * Constants.TimeToMineFully / Constants.DvPerFuel;
            var children = new List<State>(cand.Length);
            foreach (int j in cand)
            {
                double bestCost = double.PositiveInfinity, bw = 0, btau = 0, bdv = 0, bfa = 0;
                foreach (double w in p.Waits)
                {
                    if (s.StayMin + w > Constants.MaxStay) continue;
                    double fuelDep = FuelAtDeparture(s, w);
                    foreach (double tau in p.Tofs)
                    {
                        double dep = tE + w, arr = dep + tau;
                        if (arr > Constants.MissionDays) continue;
                        double dv = Evaluator.TransferDv(b, s.Ast, dep, j, arr);
                        double fa = fuelDep - dv / Constants.DvPerFuel;
                        if (!(fa >= p.FuelMargin)) continue;
                        double cost = w + tau + gamma * dv;
                        if (cost < bestCost) { bestCost = cost; bw = w; btau = tau; bdv = dv; bfa = fa; }
                    }
                }
                if (double.IsFinite(bestCost)) children.Add(MakeChild(s, j, bw, tE + bw + btau, bdv, bfa));
            }
            var kept = children.OrderByDescending(c => c.Value).Take(p.PerParent).ToList();
            if (p.RefineIters > 0)
                for (int i = 0; i < kept.Count; i++) kept[i] = Refine(kept[i], gamma);
            return kept;
        }
        finally
        {
            foreach (var q in s.Chain()) visited[q.Ast] = false;
        }
    }

    private State Refine(State c, double gamma)
    {
        var p = Params;
        var q = c.Parent!;
        double tE = q.TArr + q.StayMin, wmax = Constants.MaxStay - q.StayMin;
        double w = c.ParentStay - q.StayMin, tau = c.TArr - (tE + w), dvb = c.Dv;
        double best = w + tau + gamma * dvb, step = 2.0;
        for (int it = 0; it < p.RefineIters; it++)
        {
            double cb = double.PositiveInfinity, wb = 0, tb = 0, db = 0;
            foreach (var (dw, dt) in Dirs)
            {
                double W = Math.Clamp(w + step * dw, 0.0, wmax);
                double T = Math.Max(1.0, tau + step * dt);
                double dep = tE + W, arr = dep + T;
                if (arr > Constants.MissionDays) continue;
                double dv = Evaluator.TransferDv(b, q.Ast, dep, c.Ast, arr);
                if (!(FuelAtDeparture(q, W) - dv / Constants.DvPerFuel >= p.FuelMargin)) continue;
                double cost = W + T + gamma * dv;
                if (cost < cb) { cb = cost; wb = W; tb = T; db = dv; }
            }
            if (cb < best - 1e-9) { w = wb; tau = tb; dvb = db; best = cb; }
            else step *= 0.5;
        }
        double fa = FuelAtDeparture(q, w) - dvb / Constants.DvPerFuel;
        return MakeChild(q, c.Ast, w, tE + w + tau, dvb, fa);
    }

    private List<State> Select(List<State> children)
    {
        var p = Params;
        var outList = new List<State>(p.BeamWidth);
        var perNode = new Dictionary<int, int>();
        foreach (var c in children.OrderByDescending(c => c.Value))
        {
            perNode.TryGetValue(c.Ast, out int used);
            if (used >= p.PerNode) continue;
            perNode[c.Ast] = used + 1;
            outList.Add(c);
            if (outList.Count >= p.BeamWidth) break;
        }
        return outList;
    }

    public List<State> InitialBeam()
    {
        var p = Params;
        int n = b.Count;
        var r0 = new Vec3[n];
        var rn = new double[n];
        for (int j = 0; j < n; j++) { r0[j] = b.Eph(j, p.Lead).R; rn[j] = r0[j].Norm(); }
        var val = new double[n];
        for (int j = 0; j < n; j++)
            val[j] = b.Material[j] == 3 ? 0.0 : b.Mass[j] + (b.Material[j] == 1 ? 1.0 : 0.0);
        var targets = Enumerable.Range(0, n).OrderByDescending(j => val[j]).Take(p.NStarts);
        var used = new HashSet<int>();
        var starts = new List<State>();
        var cost = new double[n];
        foreach (int t in targets)
        {
            for (int j = 0; j < n; j++)
            {
                if (j == t || b.Material[j] == 1) { cost[j] = double.PositiveInfinity; continue; }
                double th = Math.Acos(Math.Clamp(b.HHat[j].Dot(b.HHat[t]), -1.0, 1.0));
                double da = (b.A[j] - b.A[t]) / (2.0 * b.A[t]);
                double ang = Math.Acos(Math.Clamp(r0[j].Dot(r0[t]) / (rn[j] * rn[t]), -1.0, 1.0));
                cost[j] = da * da + th * th + (p.PhaseW * ang) * (p.PhaseW * ang);
            }
            var best3 = new SortedSet<int>();
            TopK(cost, _ => true, 3, best3);
            foreach (int s in best3.OrderBy(j => cost[j]))
            {
                if (used.Add(s))
                {
                    starts.Add(new State { Ast = s, TArr = 0.0, StayMin = Constants.MinStay, FuelArr = 1.0 });
                    break;
                }
            }
        }
        return starts;
    }

    public State Run(IReadOnlyList<State>? initial = null, CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        bool seeded = initial is { Count: > 0 };
        var beam = seeded ? initial!.ToList() : InitialBeam();
        State? best = seeded ? beam.MaxBy(s => s.Score) : null;
        int depth = 0;
        var options = new ParallelOptions { MaxDegreeOfParallelism = Params.MaxDegreeOfParallelism, CancellationToken = ct };
        while (beam.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            lock (cacheLock) { if (cache.Count > 400) cache.Clear(); }
            var results = new List<State>[beam.Count];
            var current = beam;
            Parallel.For(0, current.Count, options,
                () => new bool[b.Count],
                (i, _, buffer) => { results[i] = ExpandState(current[i], buffer); return buffer; },
                _ => { });
            var children = new List<State>();
            foreach (var r in results) children.AddRange(r);
            foreach (var c in children)
                if (best == null || c.Score > best.Score) best = c;
            beam = Select(children);
            depth++;
            OnProgress?.Invoke(new SearchProgress(depth, beam.Count > 0 ? beam[0] : null, best, sw.Elapsed));
        }
        return best ?? throw new InvalidOperationException("the search produced no feasible state");
    }

    public static Solution StateToSolution(State s)
    {
        var chain = s.Chain().Reverse().ToList();
        var sol = new Solution();
        for (int k = 0; k < chain.Count; k++)
        {
            sol.Ids.Add(chain[k].Ast);
            sol.TArr.Add(chain[k].TArr);
            sol.TM.Add(k + 1 < chain.Count ? chain[k + 1].ParentStay : chain[k].StayMin);
        }
        return sol;
    }

    public State SolutionToState(Solution sol, int k)
    {
        var f = Evaluator.Fitness(b, sol.ToChromosome());
        var st = new State { Ast = sol.Ids[0], TArr = sol.TArr[0], StayMin = Constants.MinStay, FuelArr = 1.0 };
        double m0 = 0, m1 = 0, m2 = 0;
        for (int i = 1; i <= k; i++)
        {
            var leg = f.Legs[i - 1];
            double fa = leg.Fuel - (leg.Mat == 3 ? leg.Gain : 0.0);
            if (leg.Mat == 0) m0 += leg.Gain; else if (leg.Mat == 1) m1 += leg.Gain; else if (leg.Mat == 2) m2 += leg.Gain;
            st = new State
            {
                Ast = leg.Ast, TArr = sol.TArr[i], StayMin = MiningTime(leg.Ast, fa), FuelArr = fa,
                M0 = m0, M1 = m1, M2 = m2, Parent = st, Dv = leg.Dv, ParentStay = sol.TM[i - 1], Depth = i,
            };
        }
        return st;
    }
}
