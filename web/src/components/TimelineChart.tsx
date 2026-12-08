import { useMemo, useRef } from "react";
import { MATERIAL_COLORS, MATERIAL_NAMES, MISSION_DAYS, type MissionReport } from "../api";
import { timeline } from "../mission";

interface Props {
  report: MissionReport;
  t: number;
  onSeek: (t: number) => void;
}

const W = 760, H = 276, L = 48, R = 24, TOP = 14, MID = 168, BOTTOM = 248;

export default function TimelineChart({ report, t, onSeek }: Props) {
  const svgRef = useRef<SVGSVGElement>(null);
  const data = useMemo(() => timeline(report), [report]);
  const end = Math.max(data.t[data.t.length - 1], MISSION_DAYS);
  const x = (d: number) => L + (d / end) * (W - L - R);
  const yM = (v: number) => MID - (v / 12) * (MID - TOP);
  const yF = (f: number) => BOTTOM - f * (BOTTOM - MID - 34);
  const line = (vals: number[], y: (v: number) => number) =>
    vals.map((v, i) => `${i ? "L" : "M"}${x(data.t[i]).toFixed(1)},${y(v).toFixed(1)}`).join("");
  const fuelArea = `${line(data.fuel, yF)}L${x(data.t[data.t.length - 1])},${BOTTOM}L${x(0)},${BOTTOM}Z`;

  const seek = (ev: React.MouseEvent<SVGSVGElement>) => {
    const box = svgRef.current!.getBoundingClientRect();
    const px = ((ev.clientX - box.left) / box.width) * W;
    onSeek(Math.max(0, Math.min(end, ((px - L) / (W - L - R)) * end)));
  };

  return (
    <svg ref={svgRef} viewBox={`0 0 ${W} ${H}`} className="timeline" onClick={seek}
         role="img" aria-label="Materials prepared and fuel in the tank over the mission">
      {[0, 3, 6, 9, 12].map((v) => (
        <g key={v}>
          <line x1={L} x2={W - R} y1={yM(v)} y2={yM(v)} className="grid" />
          <text x={L - 8} y={yM(v) + 4} className="tick" textAnchor="end">{v}</text>
        </g>
      ))}
      <line x1={L} x2={W - R} y1={yM(report.score)} y2={yM(report.score)} className="score-line" />
      <text x={W - R} y={yM(report.score) - 6} className="tick" textAnchor="end">J = {report.score.toFixed(2)}</text>
      {[0, 1, 2].map((k) => (
        <path key={k} d={line(data.m[k], yM)} fill="none" stroke={MATERIAL_COLORS[k]} strokeWidth={2}>
          <title>{MATERIAL_NAMES[k]}</title>
        </path>
      ))}
      <path d={fuelArea} fill={MATERIAL_COLORS[3]} fillOpacity={0.18} stroke={MATERIAL_COLORS[3]} strokeWidth={1.2} />
      <text x={L - 8} y={yF(1) + 4} className="tick" textAnchor="end">full</text>
      <text x={L - 8} y={BOTTOM} className="tick" textAnchor="end">empty</text>
      {[0, 365, 730, 1095, 1461, 1827].map((d) => (
        <text key={d} x={x(d)} y={H - 6} className="tick" textAnchor={d === 0 ? "start" : d === 1827 ? "end" : "middle"}>day {d}</text>
      ))}
      <line x1={x(t)} x2={x(t)} y1={TOP - 6} y2={BOTTOM} className="cursor" />
    </svg>
  );
}
