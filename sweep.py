import itertools
import json
import sys
import time
from multiprocessing import Pool

from astro import AsteroidBelt
from evaluator import convert_to_chromosome, fitness
from optimizer import BeamSearch, Params, state_to_solution

_belt = None


def _init():
    global _belt
    _belt = AsteroidBelt()


def run_one(cfg):
    p = Params(verbose=False, **cfg)
    t0 = time.time()
    best = BeamSearch(_belt, p).run()
    t_arr, t_m, ids = state_to_solution(_belt, best)
    f, info = fitness(_belt, convert_to_chromosome(t_arr + t_m + ids))
    return dict(cfg=cfg, score=-f[0], secs=time.time() - t0,
                sol=dict(t_arr=t_arr, t_m=t_m, ids=ids))


if __name__ == "__main__":
    B = int(sys.argv[1]) if len(sys.argv) > 1 else 60
    grid = json.loads(sys.argv[2]) if len(sys.argv) > 2 else \
        dict(dv_day_factor=[1.0, 1.5, 2.2], bal_slack=[1.0, 2.0], slack=[1.5, 3.0])
    cfgs = [dict(dict(beam_width=B, n_candidates=100), **dict(zip(grid, v)))
            for v in itertools.product(*grid.values())]
    out = []
    with Pool(2, initializer=_init) as pool:
        for r in pool.imap_unordered(run_one, cfgs):
            print(f"{r['score']:.4f}  {r['secs']:.0f}s  {r['cfg']}", flush=True)
            out.append(r)
    out.sort(key=lambda r: -r["score"])
    json.dump(out, open(sys.argv[3] if len(sys.argv) > 3 else f"sweep_B{B}.json", "w"))
