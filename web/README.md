# Mine the Belt: mission-control dashboard (React + Vite + TypeScript)

Shows a tour on a map of the TRAPPIST-1 belt and lets you start solver runs on the C# API.

- **Map**: all 10,000 asteroids coloured by material, the ship's transfer arcs, the ship itself.
  Drag the day slider or press Play to fly the mission (asteroid positions are computed in the
  browser from their orbital elements with Kepler's equation, so scrubbing is instant).
- **Score bars**: the three material totals; the score J is the shortest bar.
- **Where the days go**: mining, flying and refuelling share of the 1,827 days.
- **Timeline**: materials prepared and fuel in the tank over the mission (click to jump).
- **Visits table**: every leg with Δv, flight time, stay, gain and tank level.
- **Run the solver**: beam search and LNS on the C# API with live progress.
- **Checked against ESA**: ESA's example tour re-scored by our evaluator.

## Run

The C# API must be running on http://localhost:5080 (see `../csharp/README.md`). Then:

```
npm install      (first time only)
npm run dev      (opens on http://localhost:5173)
```

Or double-click `start-dashboard.cmd` in the Mining-Project folder: it starts both.

`npm run build` type-checks the code and writes a production build to `dist/`.

## Files

| File | Purpose |
|---|---|
| `src/api.ts` | Types matching the C# API's JSON, fetch helpers, material colours |
| `src/mission.ts` | Kepler propagation in TypeScript, ship position at a day, materials and fuel at a day |
| `src/App.tsx` | Page layout, data loading, playback |
| `src/components/OrbitMap.tsx` | Canvas map of the belt |
| `src/components/ScoreBars.tsx` | The max-min objective as three bars |
| `src/components/TimelineChart.tsx` | SVG chart of materials and fuel over time |
| `src/components/LegsTable.tsx` | Table of visits |
| `src/components/SolverPanel.tsx` | Form + progress of solver runs |
| `src/components/ValidationPanel.tsx` | Official example comparison |
