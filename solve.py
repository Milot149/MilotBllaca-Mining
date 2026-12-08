import argparse
import json
import time

import numpy as np

from astro import AsteroidBelt, MISSION_DAYS
from evaluator import convert_to_chromosome, fitness
from optimizer import BeamSearch, Params, state_to_solution
from lns import random_lns, score_of
from submission import create_submission


def check(belt, sol):
    t_arr, t_m, ids = sol["t_arr"], sol["t_m"], sol["ids"]
    assert len(set(ids)) == len(ids), "an asteroid is visited twice"
    assert all(a < b for a, b in zip(t_arr, t_arr[1:])), "arrivals not increasing"
    assert 0 <= t_arr[0] and t_arr[-1] <= MISSION_DAYS, "outside the mission window"
    assert all(1.0 - 1e-9 <= t <= 60.0 + 1e-9 for t in t_m), "stay outside [1, 60] days"
    x = convert_to_chromosome(t_arr + t_m + ids)
    f, info = fitness(belt, x)
    assert info["visited"] == len(ids) - 1, "a planned leg was cut (fuel/time)"
    assert f[1] == 0 and max(f[2:]) <= 1e-9, "UDP constraint violated"
    return -f[0], info, x


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--start", help="improve this solution.json instead of a fresh beam search")
    ap.add_argument("--lns-minutes", type=float, default=20.0)
    ap.add_argument("--seed", type=int, default=1)
    ap.add_argument("--out", default="solution.json")
    args = ap.parse_args()

    belt = AsteroidBelt()
    t0 = time.time()
    if args.start:
        sol = json.load(open(args.start))
        sol = dict(t_arr=sol["t_arr"], t_m=sol["t_m"], ids=sol["ids"])
        print(f"loaded {args.start}: score {score_of(belt, sol):.4f}")
    else:
        best = BeamSearch(belt, Params(verbose=True)).run()
        t_arr, t_m, ids = state_to_solution(belt, best)
        sol = dict(t_arr=t_arr, t_m=t_m, ids=ids)
        print(f"beam search: {score_of(belt, sol):.4f}  [{time.time()-t0:.0f}s]")

    if args.lns_minutes > 0:
        sol, _ = random_lns(belt, sol, seed=args.seed, time_limit=60 * args.lns_minutes)

    score, info, x = check(belt, sol)
    sol["score"] = score
    json.dump(sol, open(args.out, "w"), indent=1)
    create_submission("spoc-mining", "mine-the-belt", x, "submission.json",
                      "beam search + LNS", f"min material {score:.4f}")
    print(f"final score {score:.4f}  visits {info['visited']}  "
          f"materials {np.round(info['materials'], 3)}  -> {args.out}, submission.json")


if __name__ == "__main__":
    main()
