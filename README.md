# Mine the Belt (ESA SpOC 2022) - DAA project

A C# (.NET 10) solver for ESA's "Mine the Belt" challenge: https://optimize.esa.int/challenge/spoc-mining/About
Beam search builds a mining tour, then a parallel Large Neighbourhood Search improves it.
A React dashboard shows the tour, and a Python prototype cross-checks every number.

**Result: J = min(gold, platinum, nickel) = 10.2408** (C#, `results/solution_lns.json`, submission in `results/submission_solution_lns.json`).

## Repository layout

| Folder | What it is |
|---|---|
| `csharp/` | **The solver.** Visual Studio solution `MiningBelt.sln`: core library, console app, web API, xUnit tests. See `csharp/README.md`. |
| `web/` | React + TypeScript dashboard for the C# API (orbit map, timeline, legs, run the solver). See `web/README.md`. |
| `results/` | Tours and submission files written by the C# solver. |
| `*.py`, `tests/` in the root | The Python prototype of the same algorithm, kept as an independent cross-check. |
| `candidates.txt` | ESA's data: 10,000 asteroids (orbit, mass, material). |

## Run (C#)

Double-click in `csharp/`:

| Script | What it does |
|---|---|
| `build-and-test.cmd` | builds, runs the 22 tests, validates ESA's example, runs the beam search (logs in `csharp/logs/`) |
| `run-lns.cmd` | parallel LNS for 60 minutes; every improvement is saved at once to `results/solution_lns.json` |

Or from a terminal in `csharp/`:
```
dotnet test MiningBelt.sln -c Release
dotnet run --project src/MiningBelt.Cli -c Release -- example        (official example -> VALIDATED)
dotnet run --project src/MiningBelt.Cli -c Release -- solve          (beam search, ~3 s -> 10.2093)
dotnet run --project src/MiningBelt.Cli -c Release -- lns --minutes 60
dotnet run --project src/MiningBelt.Cli -c Release -- analyze ..\results\solution_lns.json
```
Dashboard: double-click `start-dashboard.cmd` in this folder (starts the API and the React app).

## How it works

1. **Physics** (`Kepler.cs`, `Lambert.cs`): asteroids move on Kepler orbits; the cost of flying from one to another in a given time comes from Izzo's Lambert solver.
2. **Evaluator** (`Evaluator.cs`): a line-by-line port of ESA's official fitness function. It reproduces ESA's example exactly (score 0.5848).
3. **Beam search** (`BeamSearch.cs`): builds the tour one visit at a time and keeps the best few hundred partial tours at each step, scored by a value function that balances the three materials, time and fuel. The states of each step are expanded on all CPU cores (`Parallel.For`).
4. **Parallel LNS** (`Lns.cs`): cut the best tour at a random visit, re-run the beam search on the tail with random settings, keep the result if it is better. One independent worker per core.

## Python prototype (cross-check)

The same algorithm was first written in Python (`astro.py`, `lambert.py`, `evaluator.py`, `optimizer.py`, `lns.py`, `solve.py`, 17 tests in `tests/`).
It finds the **same beam-search tour (10.2093)**, about 10x slower (25.5 s vs 2.5 s). Two independent implementations
agreeing on every leg is the main evidence that the evaluator and the search are correct.
`verify_with_pykep.py` re-scores a tour with ESA's own Python code (pykep).
```
python -m pytest -q tests
python solve.py --lns-minutes 0
```
