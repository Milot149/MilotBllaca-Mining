from __future__ import annotations

import numpy as np

_PI = np.pi


def _hypergeometric_f(z, tol=1e-11):
    z = np.asarray(z, dtype=float)
    Sj = np.ones_like(z)
    Cj = np.ones_like(z)
    active = np.ones(z.shape, dtype=bool)
    j = 0
    while np.any(active) and j < 1000:
        Cj1 = Cj * (3.0 + j) * (1.0 + j) / (2.5 + j) * z / (j + 1)
        Sj = np.where(active, Sj + Cj1, Sj)
        Cj = np.where(active, Cj1, Cj)
        active = active & (np.abs(Cj1) > tol)
        j += 1
    return Sj


def _x2tof(x, lam, N=0):
    battin, lagrange = 0.01, 0.2
    dist = np.abs(x - 1.0)
    tof = np.empty_like(x)

    m_lag = (dist < lagrange) & (dist > battin)
    if np.any(m_lag):
        xl, ll = x[m_lag], lam[m_lag]
        a = 1.0 / (1.0 - xl * xl)
        out = np.empty_like(xl)
        ell = a > 0
        if np.any(ell):
            ae, xe, le = a[ell], xl[ell], ll[ell]
            alfa = 2.0 * np.arccos(xe)
            beta = 2.0 * np.arcsin(np.sqrt(le * le / ae))
            beta = np.where(le < 0, -beta, beta)
            out[ell] = (ae * np.sqrt(ae) * ((alfa - np.sin(alfa)) - (beta - np.sin(beta))
                                             + 2.0 * _PI * N)) / 2.0
        hyp = ~ell
        if np.any(hyp):
            ah, xh, lh = a[hyp], xl[hyp], ll[hyp]
            alfa = 2.0 * np.arccosh(xh)
            beta = 2.0 * np.arcsinh(np.sqrt(-lh * lh / ah))
            beta = np.where(lh < 0, -beta, beta)
            out[hyp] = (-ah * np.sqrt(-ah) * ((beta - np.sinh(beta)) - (alfa - np.sinh(alfa)))) / 2.0
        tof[m_lag] = out

    rest = ~m_lag
    if np.any(rest):
        xr, lr = x[rest], lam[rest]
        K = lr * lr
        E = xr * xr - 1.0
        rho = np.abs(E)
        z = np.sqrt(1.0 + K * E)
        out = np.empty_like(xr)
        bat = np.abs(xr - 1.0) < battin
        if np.any(bat):
            eta = z[bat] - lr[bat] * xr[bat]
            S1 = 0.5 * (1.0 - lr[bat] - xr[bat] * eta)
            Q = 4.0 / 3.0 * _hypergeometric_f(S1, 1e-11)
            out[bat] = (eta ** 3 * Q + 4.0 * lr[bat] * eta) / 2.0 + N * _PI / rho[bat] ** 1.5
        lan = ~bat
        if np.any(lan):
            xs, ls, Es, zs, rs = xr[lan], lr[lan], E[lan], z[lan], rho[lan]
            y = np.sqrt(rs)
            g = xs * zs - ls * Es
            d = np.empty_like(xs)
            neg = Es < 0
            d[neg] = N * _PI + np.arccos(np.clip(g[neg], -1.0, 1.0))
            pos = ~neg
            if np.any(pos):
                f = y[pos] * (zs[pos] - ls[pos] * xs[pos])
                d[pos] = np.log(f + g[pos])
            out[lan] = (xs - ls * zs - d / y) / Es
        tof[rest] = out
    return tof


def _dTdx(x, T, lam):
    l2 = lam * lam
    l3 = l2 * lam
    umx2 = 1.0 - x * x
    y = np.sqrt(1.0 - l2 * umx2)
    y2 = y * y
    y3 = y2 * y
    DT = 1.0 / umx2 * (3.0 * T * x - 2.0 + 2.0 * l3 * x / y)
    DDT = 1.0 / umx2 * (3.0 * T + 5.0 * x * DT + 2.0 * (1.0 - l2) * l3 / y3)
    DDDT = 1.0 / umx2 * (7.0 * x * DDT + 8.0 * DT - 6.0 * (1.0 - l2) * l2 * l3 * x / y3 / y2)
    return DT, DDT, DDDT


def _householder(T, x0, lam, eps=1e-5, iter_max=15):
    x = x0.copy()
    active = np.ones(x.shape, dtype=bool)
    it = 0
    while np.any(active) and it < iter_max:
        xa, Ta, la = x[active], T[active], lam[active]
        tof = _x2tof(xa, la)
        DT, DDT, DDDT = _dTdx(xa, tof, la)
        delta = tof - Ta
        DT2 = DT * DT
        xnew = xa - delta * (DT2 - delta * DDT / 2.0) / (DT * (DT2 - delta * DDT) + DDDT * delta * delta / 6.0)
        err = np.abs(xa - xnew)
        x[active] = xnew
        idx = np.flatnonzero(active)
        active[idx[err <= eps]] = False
        it += 1
    return x


def lambert(r1, r2, tof, mu, cw=False):
    r1 = np.asarray(r1, dtype=float)
    r2 = np.asarray(r2, dtype=float)
    tof = np.asarray(tof, dtype=float)
    r1, r2 = np.broadcast_arrays(r1, r2)
    shape = np.broadcast_shapes(r1.shape[:-1], tof.shape)
    r1 = np.broadcast_to(r1, shape + (3,)).reshape(-1, 3)
    r2 = np.broadcast_to(r2, shape + (3,)).reshape(-1, 3)
    tof = np.broadcast_to(tof, shape).reshape(-1)

    c = np.linalg.norm(r2 - r1, axis=1)
    R1 = np.linalg.norm(r1, axis=1)
    R2 = np.linalg.norm(r2, axis=1)
    s = (c + R1 + R2) / 2.0
    ir1 = r1 / R1[:, None]
    ir2 = r2 / R2[:, None]
    ih = np.cross(ir1, ir2)
    ih /= np.linalg.norm(ih, axis=1)[:, None]
    lambda2 = 1.0 - c / s
    lam = np.sqrt(lambda2)
    big = ih[:, 2] < 0
    lam = np.where(big, -lam, lam)
    it1 = np.where(big[:, None], np.cross(ir1, ih), np.cross(ih, ir1))
    it2 = np.where(big[:, None], np.cross(ir2, ih), np.cross(ih, ir2))
    it1 /= np.linalg.norm(it1, axis=1)[:, None]
    it2 /= np.linalg.norm(it2, axis=1)[:, None]
    if cw:
        lam = -lam
        it1 = -it1
        it2 = -it2
    lambda3 = lam * lambda2
    T = np.sqrt(2.0 * mu / s ** 3) * tof

    T00 = np.arccos(lam) + lam * np.sqrt(1.0 - lambda2)
    T1 = 2.0 / 3.0 * (1.0 - lambda3)
    x0 = np.empty_like(T)
    m1 = T >= T00
    m2 = (~m1) & (T <= T1)
    m3 = ~(m1 | m2)
    x0[m1] = -(T[m1] - T00[m1]) / (T[m1] - T00[m1] + 4.0)
    x0[m2] = T1[m2] * (T1[m2] - T[m2]) / (2.0 / 5.0 * (1.0 - lambda2[m2] * lambda3[m2]) * T[m2]) + 1.0
    x0[m3] = (T[m3] / T00[m3]) ** (0.69314718055994529 / np.log(T1[m3] / T00[m3])) - 1.0
    x = _householder(T, x0, lam)

    gamma = np.sqrt(mu * s / 2.0)
    rho = (R1 - R2) / c
    sigma = np.sqrt(1.0 - rho * rho)
    y = np.sqrt(1.0 - lambda2 + lambda2 * x * x)
    vr1 = gamma * ((lam * y - x) - rho * (lam * y + x)) / R1
    vr2 = -gamma * ((lam * y - x) + rho * (lam * y + x)) / R2
    vt = gamma * sigma * (y + lam * x)
    vt1 = vt / R1
    vt2 = vt / R2
    v1 = vr1[:, None] * ir1 + vt1[:, None] * it1
    v2 = vr2[:, None] * ir2 + vt2[:, None] * it2
    return v1.reshape(shape + (3,)), v2.reshape(shape + (3,))
