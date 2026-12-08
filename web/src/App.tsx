import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import {
  api, MATERIAL_COLORS, MATERIAL_NAMES, MISSION_DAYS,
  type Dataset, type MissionReport, type SolutionInfo, type Validation,
} from "./api";
import { Orbits, shipAt, stateAt } from "./mission";
import OrbitMap from "./components/OrbitMap";
import ScoreBars from "./components/ScoreBars";
import TimelineChart from "./components/TimelineChart";
import LegsTable from "./components/LegsTable";
import SolverPanel from "./components/SolverPanel";
import ValidationPanel from "./components/ValidationPanel";

type Conn = "connecting" | "online" | "offline";

export default function App() {
  const [conn, setConn] = useState<Conn>("connecting");
  const [dataset, setDataset] = useState<Dataset | null>(null);
  const [solutions, setSolutions] = useState<SolutionInfo[]>([]);
  const [selected, setSelected] = useState<string>("");
  const [report, setReport] = useState<MissionReport | null>(null);
  const [validation, setValidation] = useState<Validation | null>(null);
  const [t, setT] = useState(0);
  const [playing, setPlaying] = useState(false);
  const [focus, setFocus] = useState<number | null>(null);

  const orbits = useMemo(() => (dataset ? new Orbits(dataset) : null), [dataset]);

  const loadSolutions = useCallback(async (pick?: string) => {
    const list = await api.solutions();
    setSolutions(list);
    setSelected((cur) => pick ?? (cur || list[0]?.name || ""));
  }, []);

  useEffect(() => {
    (async () => {
      try {
        await api.health();
        const [ds, v] = await Promise.all([api.dataset(), api.validate()]);
        setDataset(ds);
        setValidation(v);
        await loadSolutions();
        setConn("online");
      } catch {
        setConn("offline");
      }
    })();
  }, [loadSolutions]);

  useEffect(() => {
    if (!selected) return;
    api.report(selected).then(setReport).catch(() => setReport(null));
  }, [selected]);

  const last = useRef<number | null>(null);
  useEffect(() => {
    if (!playing) { last.current = null; return; }
    let raf = 0;
    const step = (now: number) => {
      const dt = last.current === null ? 0 : (now - last.current) / 1000;
      last.current = now;
      setT((prev) => Math.min(prev + dt * 90, MISSION_DAYS + 30));
      raf = requestAnimationFrame(step);
    };
    raf = requestAnimationFrame(step);
    return () => cancelAnimationFrame(raf);
  }, [playing]);

  useEffect(() => {
    if (playing && t >= MISSION_DAYS + 30) setPlaying(false);
  }, [playing, t]);

  const ship = report && orbits ? shipAt(report, orbits, t) : null;
  const now = report ? stateAt(report, t) : null;
  const onFinished = useCallback((name: string) => { loadSolutions(name); }, [loadSolutions]);

  if (conn === "offline") return <Offline />;
  if (!dataset || !orbits) return <p className="loading">Connecting to the C# API…</p>;

  return (
    <div className="app">
      <header className="top">
        <div className="brand">
          <h1>Mine the Belt</h1>
          <p>One ship, 10,000 asteroids around TRAPPIST-1, 1,827 days.</p>
        </div>
        <label className="tour-pick">
          <span>Tour</span>
          <select value={selected} onChange={(e) => setSelected(e.target.value)}>
            {solutions.map((s) => (
              <option key={s.name} value={s.name}>{s.label}: J = {s.score.toFixed(4)}</option>
            ))}
          </select>
        </label>
        {report && (
          <a className="download" href={api.submissionUrl(report.name)} download>Download submission file</a>
        )}
      </header>

      <main>
        <section className="mission" aria-label="Mission map">
          <div className="map-col">
            <OrbitMap dataset={dataset} orbits={orbits} report={report} t={t} focusMaterial={focus} />
            <div className="scrubber">
              <button className="play" onClick={() => { if (t >= MISSION_DAYS) setT(0); setPlaying(!playing); }}
                      aria-label={playing ? "Pause" : "Play the mission"}>
                {playing ? "Pause" : "Play"}
              </button>
              <input type="range" min={0} max={MISSION_DAYS + 30} step={0.5} value={t}
                     aria-label="Mission day" onChange={(e) => { setPlaying(false); setT(Number(e.target.value)); }} />
              <output className="day">Day {t.toFixed(0)}</output>
            </div>
            <div className="filters" role="group" aria-label="Highlight a material">
              <button className={focus === null ? "chip-btn on" : "chip-btn"} onClick={() => setFocus(null)}>All asteroids</button>
              {MATERIAL_NAMES.map((n, k) => (
                <button key={n} className={focus === k ? "chip-btn on" : "chip-btn"} onClick={() => setFocus(focus === k ? null : k)}>
                  <span className="chip" style={{ background: MATERIAL_COLORS[k] }} />
                  {n} ({dataset.counts[k].toLocaleString()})
                </button>
              ))}
            </div>
          </div>

          <aside className="side">
            {report ? (
              <>
                <ScoreBars report={report} />
                <Budget report={report} />
                {ship && now && (
                  <div className="now">
                    <h2>Day {t.toFixed(0)}</h2>
                    <p>{shipText(report, ship)}</p>
                    <dl>
                      {[0, 1, 2].map((k) => (
                        <div key={k}><dt>{MATERIAL_NAMES[k]}</dt><dd>{now.m[k].toFixed(2)}</dd></div>
                      ))}
                      <div><dt>Tank</dt><dd>{(now.fuel * 100).toFixed(0)}%</dd></div>
                    </dl>
                  </div>
                )}
              </>
            ) : (
              <p className="muted">No tour found. Run the solver below, or put solution.json in the project folder.</p>
            )}
          </aside>
        </section>

        {report && (
          <section className="panel wide" aria-labelledby="timeline-title">
            <h2 id="timeline-title">Materials and fuel over the mission</h2>
            <p className="panel-lead">Click anywhere on the chart to move the ship to that day.</p>
            <TimelineChart report={report} t={t} onSeek={(d) => { setPlaying(false); setT(d); }} />
          </section>
        )}

        {report && (
          <section className="panel wide" aria-labelledby="legs-title">
            <h2 id="legs-title">The {report.visits} visits</h2>
            <LegsTable report={report} activeLeg={ship?.leg ?? -1} onSeek={(d) => { setPlaying(false); setT(d); }} />
          </section>
        )}

        <div className="two-col">
          <SolverPanel solutions={solutions} onFinished={onFinished} />
          {validation && <ValidationPanel v={validation} />}
        </div>
      </main>
    </div>
  );
}

function shipText(r: MissionReport, ship: NonNullable<ReturnType<typeof shipAt>>): string {
  if (ship.kind === "flying") {
    const leg = r.legs[ship.leg - 1];
    return `Flying to asteroid ${leg.ast} (${MATERIAL_NAMES[leg.material].toLowerCase()}), arriving on day ${leg.tArr.toFixed(0)}.`;
  }
  if (ship.leg === 0) return `At the starting asteroid ${r.startAst}, testing equipment.`;
  const leg = r.legs[ship.leg - 1];
  const verb = leg.material === 3 ? "refuelling at" : "preparing";
  return `${verb[0].toUpperCase()}${verb.slice(1)} asteroid ${leg.ast} (${MATERIAL_NAMES[leg.material].toLowerCase()}, mass ${leg.mass.toFixed(2)}).`;
}

function Budget({ report }: { report: MissionReport }) {
  const parts = [
    { label: "Mining", days: report.miningDays, cls: "mine" },
    { label: "Flying", days: report.flightDays, cls: "fly" },
    { label: "Refuelling", days: report.refuelDays, cls: "fuel" },
  ];
  const total = parts.reduce((s, p) => s + p.days, 0);
  return (
    <div className="budget">
      <h2>Where the days go</h2>
      <div className="budget-bar">
        {parts.map((p) => <span key={p.label} className={p.cls} style={{ flexGrow: p.days }} title={`${p.label}: ${p.days.toFixed(0)} days`} />)}
      </div>
      <dl className="budget-legend">
        {parts.map((p) => (
          <div key={p.label}><dt><span className={`dot ${p.cls}`} />{p.label}</dt><dd>{p.days.toFixed(0)} d ({((p.days / total) * 100).toFixed(0)}%)</dd></div>
        ))}
      </dl>
      <p className="muted">{report.visits} visits, {(report.totalDv / 1000).toFixed(1)} km/s of Δv in total, {report.meanDv.toFixed(0)} m/s per leg.</p>
    </div>
  );
}

function Offline() {
  return (
    <div className="offline">
      <h1>Mine the Belt</h1>
      <p>The dashboard can't reach the C# API at http://localhost:5080.</p>
      <ol>
        <li>In Visual Studio, right-click <strong>MiningBelt.Api</strong> and choose <strong>Set as Startup Project</strong>, then press the green Run button.</li>
        <li>Or, in a terminal in the <code>csharp</code> folder: <code>dotnet run --project src/MiningBelt.Api</code></li>
        <li>Then reload this page.</li>
      </ol>
    </div>
  );
}
