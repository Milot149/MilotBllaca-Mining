from __future__ import annotations

import os
import numpy as np

G = 6.67430e-11
SM = 1.989e30
MS = 8.98266512e-2 * SM
MU_TRAPPIST = G * MS
DAY2SEC = 86400.0
DV_PER_FUEL = 10000.0
TIME_TO_MINE_FULLY = 30.0
MISSION_DAYS = 1827.0
MAX_STAY = 60.0
MIN_STAY = 1.0
MIN_TOF = 0.1
N_AST = 10000

_HERE = os.path.dirname(os.path.abspath(__file__))
DEFAULT_DATA = next((p for p in (os.path.join(_HERE, "data", "spoc", "mining", "candidates.txt"),
                                 os.path.join(_HERE, "candidates.txt")) if os.path.exists(p)),
                    os.path.join(_HERE, "candidates.txt"))


class AsteroidBelt:

    def __init__(self, path: str = DEFAULT_DATA, mu: float = MU_TRAPPIST):
        data = np.loadtxt(path)
        if data.shape != (N_AST, 9):
            raise ValueError(f"unexpected data shape {data.shape}")
        self.mu = mu
        self.ids = data[:, 0].astype(int)
        self.a = data[:, 1]
        self.e = data[:, 2]
        self.i = data[:, 3]
        self.W = data[:, 4]
        self.w = data[:, 5]
        self.M0 = data[:, 6]
        self.mass = data[:, 7]
        self.material = data[:, 8].astype(int)

        self.n = np.sqrt(mu / self.a ** 3)
        self.b_over_a = np.sqrt(1.0 - self.e ** 2)
        cW, sW = np.cos(self.W), np.sin(self.W)
        cw, sw = np.cos(self.w), np.sin(self.w)
        ci, si = np.cos(self.i), np.sin(self.i)
        self.P = np.stack([cW * cw - sW * sw * ci,
                           sW * cw + cW * sw * ci,
                           sw * si], axis=1)
        self.Q = np.stack([-cW * sw - sW * cw * ci,
                           -sW * sw + cW * cw * ci,
                           cw * si], axis=1)
        self.h_hat = np.cross(self.P, self.Q)
        self.period_days = 2 * np.pi / self.n / DAY2SEC

    def eph(self, idx, t_days):
        idx = np.asarray(idx, dtype=int)
        t = np.asarray(t_days, dtype=float)
        idx, t = np.broadcast_arrays(idx, t)
        a = self.a[idx]
        e = self.e[idx]
        M = self.M0[idx] + self.n[idx] * (t * DAY2SEC)
        E = solve_kepler(M, e)
        cE, sE = np.cos(E), np.sin(E)
        ba = self.b_over_a[idx]
        x = a * (cE - e)
        y = a * ba * sE
        rmag = a * (1.0 - e * cE)
        k = np.sqrt(self.mu * a) / rmag
        vx = -k * sE
        vy = k * ba * cE
        P = self.P[idx]
        Q = self.Q[idx]
        r = x[..., None] * P + y[..., None] * Q
        v = vx[..., None] * P + vy[..., None] * Q
        return r, v


def solve_kepler(M, e, tol=1e-15, max_iter=30):
    M = np.mod(M, 2 * np.pi)
    E = M + e * np.sin(M)
    for _ in range(max_iter):
        f = E - e * np.sin(E) - M
        dE = f / (1.0 - e * np.cos(E))
        E = E - dE
        if np.all(np.abs(dE) < tol):
            break
    return E
