import { MATERIAL_COLORS, MATERIAL_NAMES, type MissionReport } from "../api";

interface Props {
  report: MissionReport;
  activeLeg: number;
  onSeek: (t: number) => void;
}

export default function LegsTable({ report, activeLeg, onSeek }: Props) {
  return (
    <div className="table-wrap">
      <table className="legs">
        <thead>
          <tr>
            <th scope="col">Visit</th>
            <th scope="col">Asteroid</th>
            <th scope="col">Material</th>
            <th scope="col" className="num">Arrives (day)</th>
            <th scope="col" className="num">Flight (d)</th>
            <th scope="col" className="num">Δv (m/s)</th>
            <th scope="col" className="num">Stay (d)</th>
            <th scope="col" className="num">Gained</th>
            <th scope="col" className="num">Tank after</th>
          </tr>
        </thead>
        <tbody>
          <tr className={activeLeg === 0 ? "active" : undefined} tabIndex={0}
              onClick={() => onSeek(report.startTArr)} onKeyDown={(e) => e.key === "Enter" && onSeek(report.startTArr)}>
            <td>start</td>
            <td>{report.startAst}</td>
            <td className="muted">starting point, not counted</td>
            <td className="num">{report.startTArr.toFixed(1)}</td>
            <td className="num">–</td>
            <td className="num">–</td>
            <td className="num">{report.startStay.toFixed(1)}</td>
            <td className="num">–</td>
            <td className="num">100%</td>
          </tr>
          {report.legs.map((l) => (
            <tr key={l.index} className={activeLeg === l.index ? "active" : undefined} tabIndex={0}
                onClick={() => onSeek(l.tArr + 0.01)} onKeyDown={(e) => e.key === "Enter" && onSeek(l.tArr + 0.01)}>
              <td>{l.index}</td>
              <td>{l.ast}</td>
              <td>
                <span className="chip" style={{ background: MATERIAL_COLORS[l.material] }} />
                {MATERIAL_NAMES[l.material]}
              </td>
              <td className="num">{l.tArr.toFixed(1)}</td>
              <td className="num">{l.tof.toFixed(1)}</td>
              <td className="num">{l.dv.toFixed(0)}</td>
              <td className="num">{l.tm.toFixed(1)}</td>
              <td className="num">{l.gain.toFixed(2)}</td>
              <td className="num">{(l.fuelAfter * 100).toFixed(0)}%</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
