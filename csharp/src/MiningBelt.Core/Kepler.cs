namespace MiningBelt.Core;

public static class Kepler
{
    public static double SolveKepler(double meanAnomaly, double e, double tol = 1e-15, int maxIter = 30)
    {
        const double twoPi = 2.0 * Math.PI;
        double m = meanAnomaly % twoPi;
        if (m < 0) m += twoPi;
        double ecc = m + e * Math.Sin(m);
        for (int i = 0; i < maxIter; i++)
        {
            double f = ecc - e * Math.Sin(ecc) - m;
            double dE = f / (1.0 - e * Math.Cos(ecc));
            ecc -= dE;
            if (Math.Abs(dE) < tol) break;
        }
        return ecc;
    }

    public static bool Propagate(Vec3 r0, Vec3 v0, double dt, double mu, out Vec3 r, out Vec3 v)
    {
        double r0n = r0.Norm();
        double a = 1.0 / (2.0 / r0n - v0.Dot(v0) / mu);
        if (!(a > 0) || !double.IsFinite(a)) { r = r0; v = v0; return false; }
        double sqrtA = Math.Sqrt(a);
        double n = Math.Sqrt(mu / (a * a * a));
        double sigma0 = r0.Dot(v0) / Math.Sqrt(mu);
        double k1 = sigma0 / sqrtA, k2 = 1.0 - r0n / a;
        double target = n * dt;
        double bound = 2.0 * Math.Abs(k1) + Math.Abs(k2) + 1.0;
        double lo = target - bound, hi = target + bound, dE = target;
        for (int i = 0; i < 200; i++)
        {
            double s = Math.Sin(dE), c = Math.Cos(dE);
            double f = dE + k1 * (1.0 - c) - k2 * s - target;
            if (f > 0) hi = dE; else lo = dE;
            double df = 1.0 + k1 * s - k2 * c;
            double next = dE - f / df;
            if (!(next > lo && next < hi)) next = 0.5 * (lo + hi);
            if (Math.Abs(next - dE) < 1e-14 * Math.Max(1.0, Math.Abs(dE))) { dE = next; break; }
            dE = next;
        }
        double sE = Math.Sin(dE), cE = Math.Cos(dE);
        double fl = 1.0 - a / r0n * (1.0 - cE);
        double gl = dt - Math.Sqrt(a * a * a / mu) * (dE - sE);
        r = fl * r0 + gl * v0;
        double rn = r.Norm();
        double fdot = -Math.Sqrt(mu * a) / (rn * r0n) * sE;
        double gdot = 1.0 - a / rn * (1.0 - cE);
        v = fdot * r0 + gdot * v0;
        return true;
    }
}
