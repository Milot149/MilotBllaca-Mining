import json
import os
import sys

import numpy as np
from scipy.integrate import solve_ivp

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
sys.path.insert(0, ROOT)

from astro import AsteroidBelt, solve_kepler, MU_TRAPPIST, DAY2SEC, MISSION_DAYS
from lambert import lambert
from evaluator import (fitness, example_solution, convert_to_chromosome,
                       transfer_dv)

BELT = AsteroidBelt()
RNG = np.random.default_rng(42)


def test_kepler_equation_residual():
    M = RNG.uniform(-10, 10, 5000)
    e = RNG.uniform(0, 0.9, 5000)
    E = solve_kepler(M, e)
    assert np.max(np.abs(E - e * np.sin(E) - np.mod(M, 2 * np.pi))) < 1e-12


def test_kepler_circular_is_identity():
    M = np.linspace(0, 6, 7)
    assert np.allclose(solve_kepler(M, np.zeros(7)), M)


def test_ephemeris_invariants():
    ids = RNG.integers(0, 10000, 500)
    t = RNG.uniform(0, 1827, 500)
    r, v = BELT.eph(ids, t)
    rn, vn = np.linalg.norm(r, axis=1), np.linalg.norm(v, axis=1)
    energy = vn ** 2 / 2 - MU_TRAPPIST / rn
    assert np.allclose(energy, -MU_TRAPPIST / (2 * BELT.a[ids]), rtol=1e-10)
    h = np.cross(r, v)
    h_hat = h / np.linalg.norm(h, axis=1)[:, None]
    assert np.allclose(h_hat, BELT.h_hat[ids], atol=1e-10)


def test_ephemeris_periodic():
    ids = RNG.integers(0, 10000, 50)
    r1, v1 = BELT.eph(ids, 100.0)
    r2, v2 = BELT.eph(ids, 100.0 + BELT.period_days[ids])
    assert np.allclose(r1, r2, rtol=1e-8, atol=1.0)


def _propagate(r, v, tof):
    def f(_, y):
        rr = y[:3]
        return np.concatenate([y[3:], -MU_TRAPPIST * rr / np.linalg.norm(rr) ** 3])
    sol = solve_ivp(f, (0, tof), np.concatenate([r, v]), rtol=1e-11, atol=1e-3, method="DOP853")
    return sol.y[:3, -1], sol.y[3:, -1]


def test_lambert_against_numerical_integration():
    for _ in range(25):
        i, j = RNG.integers(0, 10000, 2)
        t0 = RNG.uniform(0, 1500)
        tof_d = RNG.uniform(1, 120)
        r1, _ = BELT.eph(i, t0)
        r2, _ = BELT.eph(j, t0 + tof_d)
        v1, v2 = lambert(r1, r2, tof_d * DAY2SEC, MU_TRAPPIST)
        rf, vf = _propagate(r1, v1, tof_d * DAY2SEC)
        assert np.linalg.norm(rf - r2) / np.linalg.norm(r2) < 1e-7
        assert np.linalg.norm(vf - v2) / np.linalg.norm(v2) < 1e-6


def test_lambert_vectorised_equals_scalar():
    n = 40
    r1, _ = BELT.eph(RNG.integers(0, 10000, n), 10.0)
    r2, _ = BELT.eph(RNG.integers(0, 10000, n), 30.0)
    tof = RNG.uniform(1, 60, n) * DAY2SEC
    V1, V2 = lambert(r1, r2, tof, MU_TRAPPIST)
    for k in range(n):
        a, b = lambert(r1[k], r2[k], tof[k], MU_TRAPPIST)
        assert np.allclose(a, V1[k], rtol=1e-12) and np.allclose(b, V2[k], rtol=1e-12)


def test_same_orbit_short_hop_is_cheap():
    dv = transfer_dv(BELT, 5, 100.0, 5, 103.0)
    assert dv < 1.0


OFFICIAL_DV = [5553.30, 805.87, 847.84, 716.05, 928.60, 4127.70, 3031.92, 4376.36]
OFFICIAL_FUEL = [0.44, 0.36, 0.28, 0.21, 0.74, 0.33, 0.83, 0.39]


def test_official_example_reproduced():
    f, info = fitness(BELT, example_solution())
    assert abs(-f[0] - 0.5847788953) < 1e-6
    assert [round(l["dv"], 2) for l in info["legs"]] == OFFICIAL_DV
    assert [round(l["fuel"], 2) for l in info["legs"]] == OFFICIAL_FUEL
    assert f[1] == 0 and max(f[2:]) <= 0


def _sol(t_arr, t_m, ids):
    return convert_to_chromosome(list(t_arr) + list(t_m) + list(ids))


def test_chromosome_is_permutation():
    x = example_solution()
    assert len(x) == 30000 and sorted(x[20000:].astype(int)) == list(range(10000))


def test_only_start_scores_zero():
    f, info = fitness(BELT, _sol([0.0], [0.0], [7]))
    assert -f[0] == 0 and info["visited"] == 0


def test_out_of_fuel_truncates_chain():
    f, info = fitness(BELT, _sol([0, 11.0, 60.0], [0, 18.98, 20], [0, 1446, 9000]))
    assert info["visited"] <= 2 and info["min_fuel"] >= 0


def test_window_exceeded_truncates():
    t = [0, 11.0, MISSION_DAYS + 5]
    f, info = fitness(BELT, _sol(t, [0, 18.98, 10], [0, 1446, 5131]))
    assert info["visited"] == 1


def test_short_tof_stops_chain():
    f, info = fitness(BELT, _sol([0, 11.0, 30.0], [0, 18.95, 5], [0, 1446, 5131]))
    assert info["visited"] == 1


def test_mining_is_capped_by_mass():
    f, info = fitness(BELT, _sol([0, 11.0], [0, 60.0], [0, 1446]))
    assert abs(info["materials"][0] - BELT.mass[1446]) < 1e-12


def test_duplicate_visit_violates_equality_constraint():
    x = np.zeros(30000)
    x[:4] = [0, 11.0, 20.0, 45.98]; x[10000:10004] = [0, 5.0, 9.98, 22.88]
    x[20000:20004] = [0, 1446, 1446, 5131]
    f, info = fitness(BELT, x)
    assert info["visited"] == 3 and f[1] == -1


def test_duplicate_in_last_position_not_detected_by_official_code():
    x = np.zeros(30000)
    x[:3] = [0, 11.0, 40.0]; x[10000:10003] = [0, 18.98, 5.0]
    x[20000:20003] = [0, 1446, 1446]
    f, _ = fitness(BELT, x)
    assert f[1] == 0


def check_solution(sol, min_score=0.0):
    t_arr, t_m, ids = sol["t_arr"], sol["t_m"], sol["ids"]
    assert len(set(ids)) == len(ids)
    assert all(t_arr[k] < t_arr[k + 1] for k in range(len(t_arr) - 1))
    assert all(0 <= t <= MISSION_DAYS for t in t_arr)
    assert all(1.0 - 1e-9 <= t <= 60.0 + 1e-9 for t in t_m)
    f, info = fitness(BELT, convert_to_chromosome(t_arr + t_m + ids))
    assert info["visited"] == len(ids) - 1, "every planned visit must count"
    assert f[1] == 0 and max(f[2:]) <= 1e-9
    assert info["min_fuel"] >= 0
    assert -f[0] >= min_score
    return -f[0]


def test_delivered_solution_is_feasible():
    path = os.path.join(ROOT, "solution.json")
    if not os.path.exists(path):
        return
    sol = json.load(open(path))
    assert check_solution(sol, min_score=sol.get("score", 0) - 1e-9) > 0


if __name__ == "__main__":
    import inspect
    fns = [f for n, f in sorted(globals().items()) if n.startswith("test_") and inspect.isfunction(f)]
    for f in fns:
        f()
        print("ok ", f.__name__)
    print(f"{len(fns)} tests passed")
