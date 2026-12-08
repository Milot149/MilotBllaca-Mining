import json
import sys
import time
from multiprocessing import Pool

import numpy as np

from sweep import _init, run_one


def sample(rng):
    return dict(beam_width=int(rng.choice([60, 80])),
                n_candidates=int(rng.choice([100, 150])),
                dv_day_factor=float(np.round(rng.uniform(1.4, 2.1), 2)),
                bal_slack=float(np.round(rng.uniform(2.5, 4.5), 2)),
                fuel_day_factor=float(np.round(rng.uniform(1.0, 1.6), 2)),
                per_node=int(rng.choice([1, 2, 3])),
                phase_w=float(rng.choice([0.2, 0.25, 0.3])),
                lead=float(rng.choice([10.0, 15.0, 20.0])),
                n_starts=int(rng.choice([200, 300, 500])))


if __name__ == "__main__":
    minutes, seed, out = float(sys.argv[1]), int(sys.argv[2]), sys.argv[3]
    rng = np.random.default_rng(seed)
    t0, results = time.time(), []
    with Pool(2, initializer=_init) as pool:
        pending = [pool.apply_async(run_one, (sample(rng),)) for _ in range(2)]
        while pending:
            r = pending.pop(0).get()
            results.append(r)
            print(f"{len(results):3d} {r['score']:.4f} {r['secs']:.0f}s {r['cfg']}", flush=True)
            if time.time() - t0 < 60 * minutes:
                pending.append(pool.apply_async(run_one, (sample(rng),)))
    results.sort(key=lambda r: -r["score"])
    json.dump(results, open(out, "w"))
    print("best", results[0]["score"], results[0]["cfg"])
