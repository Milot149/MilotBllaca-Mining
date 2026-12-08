import { useEffect, useMemo, useRef } from "react";
import { MATERIAL_COLORS, type Dataset, type MissionReport } from "../api";
import { shipAt, type Orbits } from "../mission";

interface Props {
  dataset: Dataset;
  orbits: Orbits;
  report: MissionReport | null;
  t: number;
  focusMaterial: number | null;
}

const VIEW_GM = 48;

export default function OrbitMap({ dataset, orbits, report, t, focusMaterial }: Props) {
  const canvasRef = useRef<HTMLCanvasElement>(null);
  const buffer = useMemo(() => new Float32Array(orbits.n * 2), [orbits]);
  const visited = useMemo(() => new Set(report ? [report.startAst, ...report.legs.map((l) => l.ast)] : []), [report]);

  useEffect(() => {
    const canvas = canvasRef.current;
    if (!canvas) return;
    const dpr = window.devicePixelRatio || 1;
    const size = canvas.clientWidth;
    if (canvas.width !== Math.round(size * dpr)) {
      canvas.width = Math.round(size * dpr);
      canvas.height = Math.round(size * dpr);
    }
    const ctx = canvas.getContext("2d")!;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    const s = size / (2 * VIEW_GM);
    const X = (gx: number) => size / 2 + gx * s;
    const Y = (gy: number) => size / 2 - gy * s;

    ctx.clearRect(0, 0, size, size);

    ctx.strokeStyle = "rgba(190, 175, 235, 0.10)";
    ctx.lineWidth = 1;
    for (let r = 10; r <= 50; r += 10) {
      ctx.beginPath();
      ctx.arc(size / 2, size / 2, r * s, 0, 2 * Math.PI);
      ctx.stroke();
    }

    const glow = ctx.createRadialGradient(size / 2, size / 2, 0, size / 2, size / 2, 46);
    glow.addColorStop(0, "rgba(255, 150, 90, 0.95)");
    glow.addColorStop(0.25, "rgba(255, 90, 60, 0.55)");
    glow.addColorStop(1, "rgba(255, 60, 60, 0)");
    ctx.fillStyle = glow;
    ctx.beginPath();
    ctx.arc(size / 2, size / 2, 46, 0, 2 * Math.PI);
    ctx.fill();

    orbits.all(t, buffer);
    for (let k = 0; k < orbits.n; k++) {
      const mat = dataset.material[k];
      const dim = focusMaterial !== null && focusMaterial !== mat;
      ctx.globalAlpha = dim ? 0.07 : mat === 1 ? 1 : 0.6;
      ctx.fillStyle = MATERIAL_COLORS[mat];
      const r = mat === 1 ? 2.2 : 1.5;
      ctx.fillRect(X(buffer[2 * k]) - r / 2, Y(buffer[2 * k + 1]) - r / 2, r, r);
    }
    ctx.globalAlpha = 1;

    if (!report) return;

    for (const L of report.legs) {
      const done = t >= L.tArr;
      const flying = t >= L.tDep && t < L.tArr;
      ctx.strokeStyle = done ? "rgba(244, 239, 255, 0.75)" : flying ? "#ffffff" : "rgba(244, 239, 255, 0.16)";
      ctx.lineWidth = flying ? 2 : 1.1;
      ctx.beginPath();
      L.path.forEach(([gx, gy], i) => (i === 0 ? ctx.moveTo(X(gx), Y(gy)) : ctx.lineTo(X(gx), Y(gy))));
      ctx.stroke();
    }

    for (const k of visited) {
      const [gx, gy] = orbits.position(k, t);
      ctx.strokeStyle = MATERIAL_COLORS[dataset.material[k]];
      ctx.lineWidth = 1.2;
      ctx.beginPath();
      ctx.arc(X(gx), Y(gy), 3.2, 0, 2 * Math.PI);
      ctx.stroke();
    }

    const ship = shipAt(report, orbits, t);
    ctx.fillStyle = "#ffffff";
    ctx.strokeStyle = "rgba(183, 156, 255, 0.9)";
    ctx.lineWidth = 2;
    ctx.beginPath();
    ctx.arc(X(ship.x), Y(ship.y), 5.5, 0, 2 * Math.PI);
    ctx.fill();
    ctx.stroke();
  }, [dataset, orbits, report, t, focusMaterial, buffer, visited]);

  return (
    <canvas
      ref={canvasRef}
      className="orbit-map"
      role="img"
      aria-label={`Map of the asteroid belt on day ${t.toFixed(0)}`}
    />
  );
}
