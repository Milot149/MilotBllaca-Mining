# Mine the Belt (ESA SpOC 2022) - DAA project

Beam search + Large Neighbourhood Search for https://optimize.esa.int/challenge/spoc-mining/About

**Result: J = min(gold, platinum, nickel) = 10.2255** (51 counted visits; 7th of 35 on the public leaderboard at the time of writing).

## Requirements
Python 3.8+, numpy, scipy (tests only), pytest (optional). pykep is only needed for `verify_with_pykep.py`.

## Files
| File | Purpose |
|---|---|
| `astro.py` | constants, data loading, Kepler propagation (vectorised) |
| `lambert.py` | Izzo's Lambert solver (vectorised port of pykep's) |
| `evaluator.py` | line-by-line port of the official fitness function |
| `optimizer.py` | beam search (heuristic value, candidate filter, batched Lambert, refinement) |
| `lns.py` | Large Neighbourhood Search (cut the tour, re-search the tail) |
| `solve.py` | full pipeline + feasibility checks, writes solution.json / submission.json |
| `submission.py` | submission file in ESA's format |
| `analyze.py` | time / fuel budget of a solution |
| `sweep.py`, `restarts.py` | parameter sweeps and random multi-start experiments |
| `verify_with_pykep.py` | re-score with ESA's official code |
| `tests/test_all.py` | 17 tests |
| `solution.json` | final tour: t_arr, t_m, ids, score |
| `submission.json` | ready to upload at https://optimize.esa.int/submit |

## Run
```
python -m pytest -q tests                       # 17 tests, < 1 s
python analyze.py solution.json                 # budget breakdown of the final tour
python solve.py --lns-minutes 0                 # beam search only (~30 s) -> 10.2093
python solve.py --start solution.json --lns-minutes 30 --seed 3   # try to improve further
```
`candidates.txt` is read from `./data/spoc/mining/` or from the folder of the code.

## Verify with the official evaluator
1. `conda install -c conda-forge pykep`
2. Save https://api.optimize.esa.int/media/problems/spoc-mining-mine-the-belt-1679404403080.py as `official_udp.py`
3. Put `candidates.txt` in `./data/spoc/mining/` (the official code reads it from there)
4. `python verify_with_pykep.py solution.json`

## C# version and dashboard
- `csharp/` - the same solver in C# (.NET 10, Visual Studio solution `MiningBelt.sln`): console app, web API, xUnit tests. See `csharp/README.md`.
- `web/` - React + TypeScript mission-control dashboard that talks to the C# API. See `web/README.md`.
- `start-dashboard.cmd` - double-click to start the API and the dashboard together.
- `results/` - tours written by the C# solver (the Python `solution.json` is never overwritten).
