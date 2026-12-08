from __future__ import annotations

import numpy as np

from astro import (AsteroidBelt, DV_PER_FUEL, TIME_TO_MINE_FULLY, MISSION_DAYS,
                   N_AST, DAY2SEC, MIN_TOF)
from lambert import lambert


def transfer_dv(belt: AsteroidBelt, src, t_dep, dst, t_arr):
    r1, v1 = belt.eph(src, t_dep)
    r2, v2 = belt.eph(dst, t_arr)
    tof = (np.asarray(t_arr, float) - np.asarray(t_dep, float)) * DAY2SEC
    l1, l2 = lambert(r1, r2, tof, belt.mu)
    return np.linalg.norm(v1 - l1, axis=-1) + np.linalg.norm(v2 - l2, axis=-1)


def convert_to_chromosome(solution, check_correctness=True):
    solution = list(solution)
    N = len(solution) // 3
    ast_ids = [int(a) for a in solution[2 * N:]]
    if check_correctness:
        assert len(solution) % 3 == 0, "solution length must be a multiple of 3"
        assert len(set(ast_ids)) == len(ast_ids), "asteroid ids must be unique"
    chrom = np.zeros(3 * N_AST, dtype=np.float64)
    chrom[:N] = solution[:N]
    chrom[N_AST:N_AST + N] = solution[N:2 * N]
    chrom[2 * N_AST:2 * N_AST + N] = ast_ids
    used = set(ast_ids)
    chrom[2 * N_AST + N:] = np.array([k for k in range(N_AST) if k not in used])
    return chrom


def fitness(belt: AsteroidBelt, x, mission_window=(0.0, MISSION_DAYS), verbose=False):
    x = np.asarray(x, dtype=float)
    fuel = 1.0
    visited = 0
    n = len(x) // 3
    t_arr = x[:n]
    t_m = x[n:2 * n]
    ids = x[2 * n:]
    material = [0.0] * 4
    legs = []
    if verbose:
        print("ID\tt0\tFuel \tDV \t  Material ID\t Prepared \t \tScore")
    for i in range(1, n):
        cur = int(ids[i])
        prev = int(ids[i - 1])
        if t_arr[i] - t_arr[0] > mission_window[1]:
            if verbose:
                print("Mission window exceeded")
            break
        tof = t_arr[i] - t_arr[i - 1] - t_m[i - 1]
        if tof < MIN_TOF:
            if verbose:
                print("Time of flight too short or reached of chain.")
            break
        dv = float(transfer_dv(belt, prev, t_arr[i - 1] + t_m[i - 1], cur, t_arr[i]))
        fuel = fuel - dv / DV_PER_FUEL
        if fuel < 0:
            if verbose:
                print("Out of fuel")
            break
        mat = int(belt.material[cur])
        gain = min(belt.mass[cur], t_m[i] / TIME_TO_MINE_FULLY)
        material[mat] += gain
        if mat == 3:
            fuel = min(1.0, fuel + gain)
        legs.append(dict(ast=cur, t_arr=t_arr[i], t_m=t_m[i], tof=tof, dv=dv,
                         fuel=fuel, mat=mat, gain=gain))
        if verbose:
            tank = f"{material[0]:.2f}|{material[1]:.2f}|{material[2]:.2f}"
            print(f"{cur}\t{t_arr[i]:<4.2f}\t{fuel:<7.2f}\t{dv:<8.2f}\t{mat}\t {tank}\t\t{min(material[:3]):.2f}")
        visited += 1
    obj = min(material[:3])
    ec = len(set(ids[:visited])) - len(ids[:visited])
    ic = [0.0] * (n - 1)
    for i in range(1, visited):
        ic[i] = t_arr[i - 1] + t_m[i - 1] - t_arr[i]
    info = dict(materials=material[:3], fuel_collected=material[3], legs=legs,
                visited=visited, min_fuel=min([l["fuel"] for l in legs], default=1.0))
    return [-obj, ec] + ic, info


def pretty(belt, x):
    fitness(belt, x, verbose=True)


def example_solution():
    t_arr = [0, 11.0, 45.98091676982585, 98.86574387748259, 144.3421379448264,
             178.78720680368133, 198.49061810149578, 236.39180345018394, 268.4772894184571]
    t_m = [0, 18.980916769828053, 22.88482710766111, 29.47639406736512, 17.445068858837555,
           18.703411297804774, 19.901185348707877, 24.085485968277332, 17.543366859589646]
    a = [0, 1446, 5131, 4449, 8091, 1516, 151, 4905, 8490]
    return convert_to_chromosome(t_arr + t_m + a)
