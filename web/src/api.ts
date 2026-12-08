export interface Dataset {
  mu: number;
  material: number[];
  mass: number[];
  a: number[];
  e: number[];
  inc: number[];
  raan: number[];
  argPeri: number[];
  m0: number[];
  counts: number[];
  totalMass: number[];
}

export interface LegView {
  index: number;
  ast: number;
  material: number;
  mass: number;
  tDep: number;
  tArr: number;
  tm: number;
  tof: number;
  dv: number;
  fuelArr: number;
  fuelAfter: number;
  gain: number;
  cumulative: number[];
  path: number[][];
}

export interface MaterialStat {
  material: number;
  visits: number;
  mass: number;
  meanDv: number;
}

export interface MissionReport {
  name: string;
  score: number;
  materials: number[];
  fuelCollected: number;
  visits: number;
  totalDv: number;
  meanDv: number;
  flightDays: number;
  miningDays: number;
  refuelDays: number;
  missionEnd: number;
  startAst: number;
  startTArr: number;
  startStay: number;
  startPos: number[];
  legs: LegView[];
  byMaterial: MaterialStat[];
  eqConstraint: number;
  maxIneqConstraint: number;
  minFuel: number;
}

export interface SolutionInfo {
  name: string;
  label: string;
  score: number;
  visits: number;
  modified: string;
}

export interface ValidationRow {
  leg: number;
  asteroid: number;
  officialDv: number;
  ourDv: number;
  match: boolean;
  fuel: number;
}

export interface Validation {
  score: number;
  officialScore: number;
  allMatch: boolean;
  legs: ValidationRow[];
}

export interface SolveRequest {
  beamWidth: number;
  nCandidates: number;
  dvDayFactor: number;
  balSlack: number;
  fuelDayFactor: number;
  lnsMinutes: number;
  seed: number;
  startFrom: string | null;
}

export interface JobView {
  id: string;
  status: "queued" | "running" | "done" | "failed" | "cancelled";
  phase: string;
  depth: number;
  bestScore: number;
  elapsedSeconds: number;
  resultName: string | null;
  error: string | null;
  log: string[];
  request: SolveRequest;
}

export interface Health {
  ok: boolean;
  asteroids: number;
  projectRoot: string;
  cores: number;
}

async function get<T>(url: string): Promise<T> {
  const res = await fetch(url);
  if (!res.ok) throw new Error(`${url} answered ${res.status}`);
  return (await res.json()) as T;
}

async function post<T>(url: string, body?: unknown): Promise<T> {
  const res = await fetch(url, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!res.ok) throw new Error(`${url} answered ${res.status}`);
  return (await res.json()) as T;
}

export const api = {
  health: () => get<Health>("/api/health"),
  dataset: () => get<Dataset>("/api/dataset"),
  solutions: () => get<SolutionInfo[]>("/api/solutions"),
  report: (name: string) => get<MissionReport>(`/api/solutions/${encodeURIComponent(name)}`),
  validate: () => get<Validation>("/api/validate"),
  solve: (req: SolveRequest) => post<JobView>("/api/solve", req),
  job: (id: string) => get<JobView>(`/api/jobs/${encodeURIComponent(id)}`),
  cancel: (id: string) => post<JobView>(`/api/jobs/${encodeURIComponent(id)}/cancel`),
  submissionUrl: (name: string) => `/api/solutions/${encodeURIComponent(name)}/submission`,
};

export const MATERIAL_NAMES = ["Gold", "Platinum", "Nickel", "Propellant"];
export const MATERIAL_COLORS = ["#E5B94E", "#C3CFEF", "#6CC4A1", "#58C3F0"];
export const LEADERBOARD_BEST = 10.825;
export const MISSION_DAYS = 1827;
