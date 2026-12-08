import type { Dataset, MissionReport } from "./api";

const DAY = 86400;

function solveKepler(M: number, e: number): number {
  const twoPi = 2 * Math.PI;
  let m = M % twoPi;
  if (m < 0) m += twoPi;
  let E = m + e * Math.sin(m);
  for (let i = 0; i < 12; i++) {
    const dE = (E - e * Math.sin(E) - m) / (1 - e * Math.cos(E));
    E -= dE;
    if (Math.abs(dE) < 1e-12) break;
  }
  return E;
}

export class Orbits {
  readonly n: number;
  private px: Float64Array; private py: Float64Array;
  private qx: Float64Array; private qy: Float64Array;
  private motion: Float64Array; private ba: Float64Array;

  constructor(private ds: Dataset) {
    const N = ds.a.length;
    this.n = N;
    this.px = new Float64Array(N); this.py = new Float64Array(N);
    this.qx = new Float64Array(N); this.qy = new Float64Array(N);
    this.motion = new Float64Array(N); this.ba = new Float64Array(N);
    for (let k = 0; k < N; k++) {
      const cW = Math.cos(ds.raan[k]), sW = Math.sin(ds.raan[k]);
      const cw = Math.cos(ds.argPeri[k]), sw = Math.sin(ds.argPeri[k]);
      const ci = Math.cos(ds.inc[k]);
      this.px[k] = cW * cw - sW * sw * ci; this.py[k] = sW * cw + cW * sw * ci;
      this.qx[k] = -cW * sw - sW * cw * ci; this.qy[k] = -sW * sw + cW * cw * ci;
      this.motion[k] = Math.sqrt(ds.mu / ds.a[k] ** 3);
      this.ba[k] = Math.sqrt(1 - ds.e[k] ** 2);
    }
  }

  position(k: number, t: number): [number, number] {
    const a = this.ds.a[k], e = this.ds.e[k];
    const E = solveKepler(this.ds.m0[k] + this.motion[k] * t * DAY, e);
    const x = a * (Math.cos(E) - e), y = a * this.ba[k] * Math.sin(E);
    return [x * this.px[k] + y * this.qx[k], x * this.py[k] + y * this.qy[k]];
  }

  all(t: number, out: Float32Array): Float32Array {
    for (let k = 0; k < this.n; k++) {
      const [x, y] = this.position(k, t);
      out[2 * k] = x; out[2 * k + 1] = y;
    }
    return out;
  }
}

export type ShipState =
  | { kind: "docked"; leg: number; ast: number; x: number; y: number }
  | { kind: "flying"; leg: number; x: number; y: number };

export function shipAt(r: MissionReport, orbits: Orbits, t: number): ShipState {
  const legs = r.legs;
  if (legs.length === 0 || t < legs[0].tDep) {
    const [x, y] = orbits.position(r.startAst, t);
    return { kind: "docked", leg: 0, ast: r.startAst, x, y };
  }
  for (let i = 0; i < legs.length; i++) {
    const L = legs[i];
    if (t < L.tArr) {
      const f = Math.max(0, (t - L.tDep) / (L.tArr - L.tDep));
      const pts = L.path, s = f * (pts.length - 1);
      const k = Math.min(pts.length - 2, Math.floor(s)), u = s - k;
      return {
        kind: "flying", leg: L.index,
        x: pts[k][0] + u * (pts[k + 1][0] - pts[k][0]),
        y: pts[k][1] + u * (pts[k + 1][1] - pts[k][1]),
      };
    }
    const next = legs[i + 1];
    if (!next || t < next.tDep) {
      const [x, y] = orbits.position(L.ast, t);
      return { kind: "docked", leg: L.index, ast: L.ast, x, y };
    }
  }
  const last = legs[legs.length - 1];
  const [x, y] = orbits.position(last.ast, t);
  return { kind: "docked", leg: last.index, ast: last.ast, x, y };
}

export function stateAt(r: MissionReport, t: number): { m: number[]; fuel: number } {
  const m = [0, 0, 0];
  let fuel = 1;
  for (const L of r.legs) {
    if (t < L.tDep) break;
    fuel = L.fuelArr;
    if (t < L.tArr) { fuel = L.fuelArr; break; }
    const work = Math.min(L.tm, L.gain * 30);
    const f = work > 0 ? Math.min(1, (t - L.tArr) / work) : 1;
    if (L.material < 3) m[L.material] += f * L.gain;
    else fuel = L.fuelArr + f * (L.fuelAfter - L.fuelArr);
  }
  return { m, fuel };
}

export function timeline(r: MissionReport, step = 3): { t: number[]; m: number[][]; fuel: number[] } {
  const end = Math.max(r.missionEnd, 1827);
  const t: number[] = [], m: number[][] = [[], [], []], fuel: number[] = [];
  for (let d = 0; d <= end + step; d += step) {
    const s = stateAt(r, d);
    t.push(d);
    for (let k = 0; k < 3; k++) m[k].push(s.m[k]);
    fuel.push(s.fuel);
  }
  return { t, m, fuel };
}
