# Mine the Belt in C# (.NET 10)

The main solver of the project, plus a web API for the React dashboard. The Python prototype in the
parent folder runs the same algorithm and finds the same beam-search tour (J = 10.2093); C# is
about 10x faster because it is compiled and expands the states of each level in parallel.

## Projects (MiningBelt.sln)

| Project | What it is |
|---|---|
| `src/MiningBelt.Core` | Algorithms: data loading, Kepler propagation, Izzo Lambert solver, evaluator (port of the official fitness), beam search, LNS, mission report |
| `src/MiningBelt.Cli` | Console app `mining`: `demo`, `example`, `analyze [file]`, `solve [--lns-minutes M] [--seed S] [--start file] [--beam B]`, `lns [--minutes M] [--threads T] [--seed S] [--start file]` |
| `src/MiningBelt.Api` | ASP.NET Core minimal API on http://localhost:5080 for the dashboard |
| `tests/MiningBelt.Tests` | xUnit: physics checks, official example, edge cases, cross-check with the Python results |

`candidates.txt` is found automatically by walking up from the program to the Mining-Project folder.
C# results go to `Mining-Project/results/`: `solution_cs.json` (beam search), `solution_lns.json` (best after LNS),
each with a `submission_*.json` ready to upload. The Python `solution.json` is never overwritten.
Both implementations use the same `solution.json` format.

## In Visual Studio

1. Open `MiningBelt.sln`.
2. **Build > Build Solution**.
3. **Test > Run All Tests** (Test Explorer shows each test).
4. Press the green Run button: it runs the console `demo`. The dropdown next to it lets you pick
   another launch profile (official example, analyze the Python solution, solve + 5 min LNS).
5. To run the API: right-click **MiningBelt.Api > Set as Startup Project**, then Run.
   To run the API and the console together: right-click the solution > **Configure Startup Projects**.

## From a terminal

```
build-and-test.cmd                                   (build, tests, demo; logs in logs\)
run-lns.cmd [minutes]                                (parallel LNS, default 60 min -> ..\results\solution_lns.json)
dotnet run --project src/MiningBelt.Cli -c Release -- solve --lns-minutes 10 --seed 3
dotnet run --project src/MiningBelt.Api -c Release   (then start the dashboard in ../web)
```

## API endpoints

| Method | Path | Returns |
|---|---|---|
| GET | `/api/health` | status, number of asteroids, project folder |
| GET | `/api/dataset` | material, mass and orbital elements of all 10,000 asteroids |
| GET | `/api/solutions` | the tours available (Python solution.json and results/*.json) |
| GET | `/api/solutions/{name}` | full mission report: legs, budget, transfer arcs |
| GET | `/api/solutions/{name}/submission` | the 30,000-number submission file for optimize.esa.int |
| GET | `/api/validate` | ESA's example re-scored, next to the official values |
| POST | `/api/solve` | starts a background solver run, returns the job |
| GET | `/api/jobs/{id}` | progress of a run (level, best score, log) |
| POST | `/api/jobs/{id}/cancel` | stops a run |

## Python vs C#

| | Python | C# |
|---|---|---|
| Lambert solver | vectorised NumPy (batch of ~300,000 per call) | scalar, plain loops |
| Parallelism | none (one core) | `Parallel.For` over the states of a level; LNS: one worker per core |
| Beam search (B = 60) | 25.5 s | about 2.5 s |
| Result | 10.2093 | 10.2093 (same tour) |
