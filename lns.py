import json
import sys
import time

import numpy as np

from astro import AsteroidBelt
from evaluator import convert_to_chromosome, fitness
from optimizer import BeamSearch, Params, state_to_solution, solution_to_state


def score_of(belt, sol):
    f, _ = fitness(belt, convert_to_chromosome(sol["t_arr"] + sol["t_m"] + sol["ids"]))
    return -f[0]


def random_variant(rng):
    return dict(beam_width=int(rng.choice([100, 150, 200])),
                n_candidates=int(rng.choice([100, 150, 200])),
                dv_day_factor=float(np.round(rng.uniform(1.3, 2.2), 2)),
                bal_slack=float(np.round(rng.uniform(2.0, 4.0), 2)),
                fuel_day_factor=float(np.round(rng.uniform(1.0, 1.8), 2)),
                per_node=int(rng.choice([1, 2, 3])),
                per_parent=int(rng.choice([8, 12, 20])))


def random_lns(belt, sol, seed=0, time_limit=1800, cut_range=(0.35, 0.95), log=print):
    rng = np.random.default_rng(seed)
    best = dict(sol)
    best_score = score_of(belt, best)
    log(f"start {best_score:.4f}")
    t0 = time.time()
    it = 0
    while time.time() - t0 < time_limit:
        it += 1
        n = len(best["ids"])
        k = max(1, int(rng.uniform(*cut_range) * (n - 1)))
        v = random_variant(rng)
        bs = BeamSearch(belt, Params(verbose=False, **v))
        res = bs.run(initial=[solution_to_state(bs, best, k)])
        t_arr, t_m, ids = state_to_solution(belt, res)
        cand = dict(t_arr=t_arr, t_m=t_m, ids=ids)
        sc = score_of(belt, cand)
        tag = ""
        if sc > best_score + 1e-9:
            best, best_score, tag = cand, sc, "  ** improved"
        log(f"it {it:3d} cut {k:3d}/{n} -> {sc:.4f} best {best_score:.4f} [{time.time()-t0:.0f}s] {v}{tag}")
    return best, best_score


def lns(belt, sol, variants, cuts_frac=(0.9, 0.8, 0.7, 0.6, 0.5), time_limit=1800, log=print):
    best = dict(sol)
    best_score = score_of(belt, best)
    log(f"start {best_score:.4f}")
    t0 = time.time()
    improved = True
    while improved and time.time() - t0 < time_limit:
        improved = False
        n = len(best["ids"])
        for frac in cuts_frac:
            k = max(1, int(round(frac * (n - 1))))
            for v in variants:
                if time.time() - t0 > time_limit:
                    break
                bs = BeamSearch(belt, Params(verbose=False, **v))
                st = solution_to_state(bs, best, k)
                res = bs.run(initial=[st])
                t_arr, t_m, ids = state_to_solution(belt, res)
                cand = dict(t_arr=t_arr, t_m=t_m, ids=ids)
                sc = score_of(belt, cand)
                log(f"  cut {k:3d}/{n}  {v}  -> {sc:.4f}  (best {best_score:.4f})  [{time.time()-t0:.0f}s]")
                if sc > best_score + 1e-9:
                    best, best_score, improved = cand, sc, True
                    log(f"  ** improved to {best_score:.4f}")
                    break
            if improved:
                break
    return best, best_score


if __name__ == "__main__":
    belt = AsteroidBelt()
    src = sys.argv[1]
    data = json.load(open(src))
    sol = data[0]["sol"] if isinstance(data, list) else data
    out = sys.argv[2] if len(sys.argv) > 2 else "solution_lns.json"
    tl = float(sys.argv[3]) if len(sys.argv) > 3 else 1800
    base = dict(beam_width=200, n_candidates=150, dv_day_factor=1.7, fuel_day_factor=1.2)
    variants = [dict(base, bal_slack=3.5), dict(base, bal_slack=2.5),
                dict(base, bal_slack=3.0, fuel_day_factor=1.5), dict(base, bal_slack=3.5, dv_day_factor=2.0)]
    seed = int(sys.argv[4]) if len(sys.argv) > 4 else -1
    if seed >= 0:
        best, sc = random_lns(belt, sol, seed=seed, time_limit=tl)
    else:
        best, sc = lns(belt, sol, variants, time_limit=tl)
    best["score"] = sc
    json.dump(best, open(out, "w"))
    print("final", sc)
