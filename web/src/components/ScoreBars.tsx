import { LEADERBOARD_BEST, MATERIAL_COLORS, MATERIAL_NAMES, type MissionReport } from "../api";

export default function ScoreBars({ report }: { report: MissionReport }) {
  const max = 12;
  const pct = (v: number) => `${(Math.min(v, max) / max) * 100}%`;
  const minIndex = report.materials.indexOf(Math.min(...report.materials));
  return (
    <div className="score">
      <p className="score-value">
        <span className="score-j">J = {report.score.toFixed(4)}</span>
        <span className="score-note">the smallest of the three totals decides the score</span>
      </p>
      <div className="bars" role="list">
        {report.materials.map((v, k) => (
          <div className="bar-row" role="listitem" key={k}>
            <span className="bar-name">{MATERIAL_NAMES[k]}</span>
            <div className="bar-track">
              <div className="bar-fill" style={{ width: pct(v), background: MATERIAL_COLORS[k] }} />
              <div className="bar-min" style={{ left: pct(report.score) }} />
              <div className="bar-best" style={{ left: pct(LEADERBOARD_BEST) }} />
            </div>
            <span className={k === minIndex ? "bar-num is-min" : "bar-num"}>{v.toFixed(2)}</span>
          </div>
        ))}
      </div>
      <p className="score-legend">
        <span className="legend-min" /> J, the score
        <span className="legend-best" /> leaderboard best {LEADERBOARD_BEST}
      </p>
    </div>
  );
}
