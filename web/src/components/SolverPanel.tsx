import { useEffect, useRef, useState } from "react";
import { api, type JobView, type SolutionInfo, type SolveRequest } from "../api";

interface Props {
  solutions: SolutionInfo[];
  onFinished: (resultName: string) => void;
}

const DEFAULTS: SolveRequest = {
  beamWidth: 60, nCandidates: 100, dvDayFactor: 1.7, balSlack: 3.5,
  fuelDayFactor: 1.2, lnsMinutes: 0, seed: 1, startFrom: null,
};

const FIELDS: { key: keyof SolveRequest; label: string; hint: string; step: number; min: number; max: number }[] = [
  { key: "beamWidth", label: "Beam width", hint: "partial tours kept per level", step: 10, min: 1, max: 1000 },
  { key: "nCandidates", label: "Candidates", hint: "targets costed exactly per tour", step: 10, min: 10, max: 2000 },
  { key: "dvDayFactor", label: "Δv price", hint: "trades flight time against fuel per leg", step: 0.1, min: 0.5, max: 4 },
  { key: "balSlack", label: "Balance slack", hint: "how far a material may lead the minimum", step: 0.5, min: 0.5, max: 8 },
  { key: "fuelDayFactor", label: "Fuel price", hint: "cost of used fuel when ranking tours", step: 0.1, min: 0.5, max: 4 },
  { key: "lnsMinutes", label: "LNS minutes", hint: "0 = beam search only", step: 1, min: 0, max: 240 },
  { key: "seed", label: "LNS seed", hint: "changes the random repairs", step: 1, min: 0, max: 9999 },
];

export default function SolverPanel({ solutions, onFinished }: Props) {
  const [req, setReq] = useState<SolveRequest>(DEFAULTS);
  const [job, setJob] = useState<JobView | null>(null);
  const [error, setError] = useState<string | null>(null);
  const logRef = useRef<HTMLPreElement>(null);
  const running = job !== null && (job.status === "queued" || job.status === "running");

  useEffect(() => {
    if (!job || !running) return;
    const id = window.setInterval(async () => {
      try {
        const next = await api.job(job.id);
        setJob(next);
        if (next.status === "done" && next.resultName) onFinished(next.resultName);
      } catch (e) {
        setError((e as Error).message);
      }
    }, 700);
    return () => window.clearInterval(id);
  }, [job, running, onFinished]);

  useEffect(() => {
    if (logRef.current) logRef.current.scrollTop = logRef.current.scrollHeight;
  }, [job?.log.length]);

  const start = async () => {
    setError(null);
    try {
      setJob(await api.solve(req));
    } catch (e) {
      setError(`Could not start the run: ${(e as Error).message}`);
    }
  };

  return (
    <section className="panel solver" aria-labelledby="solver-title">
      <h2 id="solver-title">Run the solver</h2>
      <p className="panel-lead">Beam search on the C# API, optionally followed by LNS. The result appears in the tour list.</p>
      <div className="form-grid">
        {FIELDS.map((f) => (
          <label key={f.key} className="field">
            <span className="field-label">{f.label}</span>
            <input type="number" step={f.step} min={f.min} max={f.max} disabled={running}
                   value={req[f.key] as number}
                   onChange={(e) => setReq({ ...req, [f.key]: Number(e.target.value) })} />
            <span className="field-hint">{f.hint}</span>
          </label>
        ))}
        <label className="field">
          <span className="field-label">Start from</span>
          <select value={req.startFrom ?? ""} disabled={running}
                  onChange={(e) => setReq({ ...req, startFrom: e.target.value || null })}>
            <option value="">a fresh beam search</option>
            {solutions.map((s) => (
              <option key={s.name} value={s.name}>{s.label} ({s.score.toFixed(4)})</option>
            ))}
          </select>
          <span className="field-hint">LNS improves an existing tour</span>
        </label>
      </div>
      <div className="actions">
        {!running && <button className="primary" onClick={start}>Run solver</button>}
        {running && <button onClick={() => job && api.cancel(job.id)}>Stop run</button>}
        <button className="quiet" disabled={running} onClick={() => setReq(DEFAULTS)}>Reset to tuned values</button>
      </div>
      {error && <p className="error" role="alert">{error}</p>}
      {job && (
        <div className="job" aria-live="polite">
          <p className="job-status">
            <strong>{statusText(job)}</strong>
            <span>{job.elapsedSeconds.toFixed(1)} s</span>
            <span>{job.status === "done" ? "score" : "best so far"} {job.bestScore.toFixed(4)}</span>
          </p>
          <pre ref={logRef} className="log">{job.log.join("\n")}</pre>
        </div>
      )}
    </section>
  );
}

function statusText(job: JobView): string {
  switch (job.status) {
    case "queued": return "Starting";
    case "running": return job.phase === "LNS" ? "Improving with LNS" : `Searching, level ${job.depth}`;
    case "done": return `Finished: ${job.resultName}`;
    case "cancelled": return "Stopped";
    case "failed": return `Failed: ${job.error}`;
  }
}
