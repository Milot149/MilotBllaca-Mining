namespace MiningBelt.Core;

public static class Lambert
{
    public static bool Solve(Vec3 r1, Vec3 r2, double tof, double mu, out Vec3 v1, out Vec3 v2, bool cw = false)
    {
        double c = (r2 - r1).Norm();
        double R1 = r1.Norm(), R2 = r2.Norm();
        double s = (c + R1 + R2) / 2.0;
        Vec3 ir1 = r1 / R1, ir2 = r2 / R2;
        Vec3 ih = ir1.Cross(ir2);
        ih = ih / ih.Norm();
        double lambda2 = 1.0 - c / s;
        double lam = Math.Sqrt(lambda2);
        Vec3 it1, it2;
        if (ih.Z < 0)
        {
            lam = -lam;
            it1 = ir1.Cross(ih);
            it2 = ir2.Cross(ih);
        }
        else
        {
            it1 = ih.Cross(ir1);
            it2 = ih.Cross(ir2);
        }
        it1 = it1 / it1.Norm();
        it2 = it2 / it2.Norm();
        if (cw) { lam = -lam; it1 = -it1; it2 = -it2; }
        double lambda3 = lam * lambda2;
        double T = Math.Sqrt(2.0 * mu / (s * s * s)) * tof;

        double T00 = Math.Acos(lam) + lam * Math.Sqrt(1.0 - lambda2);
        double T1 = 2.0 / 3.0 * (1.0 - lambda3);
        double x0;
        if (T >= T00) x0 = -(T - T00) / (T - T00 + 4.0);
        else if (T <= T1) x0 = T1 * (T1 - T) / (2.0 / 5.0 * (1.0 - lambda2 * lambda3) * T) + 1.0;
        else x0 = Math.Pow(T / T00, 0.69314718055994529 / Math.Log(T1 / T00)) - 1.0;
        double x = Householder(T, x0, lam, 1e-5, 15);

        double gamma = Math.Sqrt(mu * s / 2.0);
        double rho = (R1 - R2) / c;
        double sigma = Math.Sqrt(1.0 - rho * rho);
        double y = Math.Sqrt(1.0 - lambda2 + lambda2 * x * x);
        double vr1 = gamma * ((lam * y - x) - rho * (lam * y + x)) / R1;
        double vr2 = -gamma * ((lam * y - x) + rho * (lam * y + x)) / R2;
        double vt = gamma * sigma * (y + lam * x);
        v1 = vr1 * ir1 + (vt / R1) * it1;
        v2 = vr2 * ir2 + (vt / R2) * it2;
        return v1.IsFinite && v2.IsFinite;
    }

    private static double Householder(double T, double x0, double lam, double eps, int iterMax)
    {
        int it = 0;
        double err = 1.0, x = x0;
        while (err > eps && it < iterMax)
        {
            double tof = X2Tof(x, lam);
            DTdx(x, tof, lam, out double DT, out double DDT, out double DDDT);
            double delta = tof - T;
            double DT2 = DT * DT;
            double xnew = x - delta * (DT2 - delta * DDT / 2.0) / (DT * (DT2 - delta * DDT) + DDDT * delta * delta / 6.0);
            err = Math.Abs(x - xnew);
            x = xnew;
            it++;
        }
        return x;
    }

    private static void DTdx(double x, double T, double lam, out double DT, out double DDT, out double DDDT)
    {
        double l2 = lam * lam, l3 = l2 * lam;
        double umx2 = 1.0 - x * x;
        double y = Math.Sqrt(1.0 - l2 * umx2);
        double y2 = y * y, y3 = y2 * y;
        DT = 1.0 / umx2 * (3.0 * T * x - 2.0 + 2.0 * l3 * x / y);
        DDT = 1.0 / umx2 * (3.0 * T + 5.0 * x * DT + 2.0 * (1.0 - l2) * l3 / y3);
        DDDT = 1.0 / umx2 * (7.0 * x * DDT + 8.0 * DT - 6.0 * (1.0 - l2) * l2 * l3 * x / y3 / y2);
    }

    internal static double X2Tof(double x, double lam, int N = 0)
    {
        const double battin = 0.01, lagrange = 0.2;
        double dist = Math.Abs(x - 1.0);
        if (dist < lagrange && dist > battin) return X2TofLagrange(x, lam, N);
        double K = lam * lam;
        double E = x * x - 1.0;
        double rho = Math.Abs(E);
        double z = Math.Sqrt(1.0 + K * E);
        if (dist < battin)
        {
            double eta = z - lam * x;
            double S1 = 0.5 * (1.0 - lam - x * eta);
            double Q = 4.0 / 3.0 * Hypergeometric(S1, 1e-11);
            double tof = (eta * eta * eta * Q + 4.0 * lam * eta) / 2.0;
            if (N > 0) tof += N * Math.PI / Math.Pow(rho, 1.5);
            return tof;
        }
        double yy = Math.Sqrt(rho);
        double g = x * z - lam * E;
        double d;
        if (E < 0) d = N * Math.PI + Math.Acos(Math.Clamp(g, -1.0, 1.0));
        else d = Math.Log(yy * (z - lam * x) + g);
        return (x - lam * z - d / yy) / E;
    }

    private static double X2TofLagrange(double x, double lam, int N)
    {
        double a = 1.0 / (1.0 - x * x);
        if (a > 0)
        {
            double alfa = 2.0 * Math.Acos(x);
            double beta = 2.0 * Math.Asin(Math.Sqrt(lam * lam / a));
            if (lam < 0) beta = -beta;
            return a * Math.Sqrt(a) * ((alfa - Math.Sin(alfa)) - (beta - Math.Sin(beta)) + 2.0 * Math.PI * N) / 2.0;
        }
        else
        {
            double alfa = 2.0 * Math.Acosh(x);
            double beta = 2.0 * Math.Asinh(Math.Sqrt(-lam * lam / a));
            if (lam < 0) beta = -beta;
            return -a * Math.Sqrt(-a) * ((beta - Math.Sinh(beta)) - (alfa - Math.Sinh(alfa))) / 2.0;
        }
    }

    private static double Hypergeometric(double z, double tol)
    {
        double Sj = 1.0, Cj = 1.0, err = 1.0;
        int j = 0;
        while (err > tol && j < 1000)
        {
            double Cj1 = Cj * (3.0 + j) * (1.0 + j) / (2.5 + j) * z / (j + 1);
            Sj += Cj1;
            err = Math.Abs(Cj1);
            Cj = Cj1;
            j++;
        }
        return Sj;
    }
}
