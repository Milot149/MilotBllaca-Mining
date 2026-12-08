import type { Validation } from "../api";

export default function ValidationPanel({ v }: { v: Validation }) {
  return (
    <section className="panel" aria-labelledby="validation-title">
      <h2 id="validation-title">Checked against ESA</h2>
      <p className={v.allMatch ? "panel-lead ok" : "panel-lead error"}>
        {v.allMatch
          ? `All ${v.legs.length} legs of ESA's example tour match the official Δv values, and the score is ${v.score.toFixed(4)} as published.`
          : "Our evaluator disagrees with ESA's example: check the Lambert solver and the data file."}
      </p>
      <table className="legs compact">
        <thead>
          <tr>
            <th scope="col">Leg</th>
            <th scope="col">Asteroid</th>
            <th scope="col" className="num">ESA Δv</th>
            <th scope="col" className="num">Ours</th>
            <th scope="col" className="num">Tank</th>
          </tr>
        </thead>
        <tbody>
          {v.legs.map((r) => (
            <tr key={r.leg}>
              <td>{r.leg}</td>
              <td>{r.asteroid}</td>
              <td className="num">{r.officialDv.toFixed(2)}</td>
              <td className={r.match ? "num ok" : "num error"}>{r.ourDv.toFixed(2)}</td>
              <td className="num">{(r.fuel * 100).toFixed(0)}%</td>
            </tr>
          ))}
        </tbody>
      </table>
    </section>
  );
}
