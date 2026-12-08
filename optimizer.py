from __future__ import annotations

import time
from dataclasses import dataclass, replace

import numpy as np

from astro import (AsteroidBelt, DV_PER_FUEL, TIME_TO_MINE_FULLY, MISSION_DAYS,
                   MAX_STAY, MIN_STAY)
from evaluator import transfer_dv, convert_to_chromosome, fitness


@dataclass
class Params:
    beam_width: int = 60
    n_candidates: int = 100
    n_fuel_cand: int = 25
    n_plat_cand: int = 25
    slack: float = 2.5
    bal_slack: float = 3.5
    fuel_safe: float = 0.25
    fuel_risk: float = 4.0
    waits: tuple = (0.0, 8.0, 16.0, 28.0)
    tofs: tuple = (6., 10., 14., 18., 23., 29., 36., 45., 56.)
    target: float = 11.0
    w_material: tuple = (1.0, 1.0, 1.0)
    rho: float = None
    fuel_day_factor: float = 1.2
    dv_day_factor: float = 1.7
    per_node: int = 2
    per_parent: int = 12
    fuel_margin: float = 5e-4
    lead: float = 15.0
    phase_w: float = 0.25
    n_starts: int = 300
    seed: int = 0
    refine_iters: int = 6
    verbose: bool = True


@dataclass
class State:
    ast: int
    t_arr: float
    stay_min: float
    fuel_arr: float
    m: tuple
    visited: frozenset
    parent: "State" = None
    dv: float = 0.0
    value: float = 0.0
    parent_stay: float = 0.0

    @property
    def score(self):
        return min(self.m)


class BeamSearch:
    def __init__(self, belt: AsteroidBelt, params: Params = None):
        self.b = belt
        self.p = replace(params) if params is not None else Params()
        if self.p.rho is None:
            self.p.rho = sum(self.p.w_material) * self.p.target / MISSION_DAYS
        self.all_ids = np.arange(len(belt.a))
        self._cache = {}

    def value(self, m, t_ready, fuel):
        p = self.p
        cap = min(p.target, p.target * t_ready / MISSION_DAYS + p.slack, min(m) + p.bal_slack)
        useful = sum(w * min(mk, cap) for w, mk in zip(p.w_material, m))
        t_eff = t_ready + p.fuel_day_factor * TIME_TO_MINE_FULLY * (1.0 - fuel)
        risk = p.fuel_risk * max(0.0, p.fuel_safe - fuel) ** 2
        return useful - p.rho * t_eff - risk

    def mining_time(self, ast, fuel_arr):
        mass = self.b.mass[ast]
        if self.b.material[ast] == 3:
            need = min(mass, max(0.0, 1.0 - fuel_arr))
            return max(MIN_STAY, TIME_TO_MINE_FULLY * need)
        return max(MIN_STAY, TIME_TO_MINE_FULLY * mass)

    def _snapshot(self, t):
        key = int(round(t / 2.0))
        cache = self._cache
        if key not in cache:
            if len(cache) > 400:
                cache.clear()
            r, _ = self.b.eph(self.all_ids, key * 2.0)
            cache[key] = (r, np.linalg.norm(r, axis=1))
        return cache[key]

    def proxy_candidates(self, s: State, t_dep: float, useful_mask):
        b, p = self.b, self.p
        th = np.arccos(np.clip(b.h_hat @ b.h_hat[s.ast], -1.0, 1.0))
        da = (b.a - b.a[s.ast]) / (2.0 * b.a[s.ast])
        r_all, rn = self._snapshot(t_dep + p.lead)
        rs = r_all[s.ast]
        cosang = (r_all @ rs) / (rn * rn[s.ast])
        ang = np.arccos(np.clip(cosang, -1.0, 1.0))
        cost = da * da + th * th + (p.phase_w * ang) ** 2
        cost[~useful_mask] = np.inf
        if s.visited:
            cost[list(s.visited)] = np.inf
        picks = []
        for mask, k in ((b.material != 3, p.n_candidates),
                        (b.material == 3, p.n_fuel_cand),
                        (b.material == 1, p.n_plat_cand)):
            c = np.where(mask, cost, np.inf)
            k = min(k, int(np.isfinite(c).sum()))
            if k > 0:
                picks.append(np.argpartition(c, k - 1)[:k])
        if not picks:
            return np.empty(0, dtype=int)
        return np.unique(np.concatenate(picks))

    def expand_level(self, beam):
        b, p = self.b, self.p
        src, dst, tdep, tarr, owner, waitv = [], [], [], [], [], []
        waits = np.array(p.waits)
        tofs = np.array(p.tofs)
        for si, s in enumerate(beam):
            useful = np.ones(len(b.a), dtype=bool)
            for k in range(3):
                if s.m[k] >= p.target:
                    useful &= b.material != k
            t_e = s.t_arr + s.stay_min
            cand = self.proxy_candidates(s, t_e, useful)
            if cand.size == 0:
                continue
            w_ok = waits[s.stay_min + waits <= MAX_STAY]
            W, T, C = np.meshgrid(w_ok, tofs, cand, indexing="ij")
            dep = t_e + W.ravel()
            arr = dep + T.ravel()
            ok = arr <= MISSION_DAYS
            n = int(ok.sum())
            if n == 0:
                continue
            src.append(np.full(n, s.ast)); dst.append(C.ravel()[ok])
            tdep.append(dep[ok]); tarr.append(arr[ok]); owner.append(np.full(n, si))
            waitv.append(W.ravel()[ok])
        if not src:
            return []
        src = np.concatenate(src); dst = np.concatenate(dst)
        tdep = np.concatenate(tdep); tarr = np.concatenate(tarr)
        owner = np.concatenate(owner); waitv = np.concatenate(waitv)
        dv = transfer_dv(b, src, tdep, dst, tarr)

        fuel_dep = np.empty_like(dv)
        for si, s in enumerate(beam):
            sel = owner == si
            if not np.any(sel):
                continue
            if b.material[s.ast] == 3 and s.parent is not None:
                stays = s.stay_min + waitv[sel]
                gain = np.minimum(b.mass[s.ast], stays / TIME_TO_MINE_FULLY)
                fuel_dep[sel] = np.minimum(1.0, s.fuel_arr + gain)
            else:
                fuel_dep[sel] = s.fuel_arr
        fuel_arr = fuel_dep - dv / DV_PER_FUEL
        feasible = fuel_arr >= p.fuel_margin
        cost = waitv + (tarr - tdep) + p.dv_day_factor * TIME_TO_MINE_FULLY * dv / DV_PER_FUEL
        cost[~feasible] = np.inf

        order = np.lexsort((cost, dst, owner))
        o_s, d_s, c_s = owner[order], dst[order], cost[order]
        first = np.ones(len(order), dtype=bool)
        first[1:] = (o_s[1:] != o_s[:-1]) | (d_s[1:] != d_s[:-1])
        pick = order[first & np.isfinite(c_s)]

        prelim = []
        for k in pick:
            s = beam[owner[k]]
            child = self._make_child(s, int(dst[k]), float(waitv[k]), float(tdep[k]),
                                     float(tarr[k]), float(dv[k]), float(fuel_arr[k]))
            prelim.append(child)
        by_parent = {}
        for c in prelim:
            by_parent.setdefault(id(c.parent), []).append(c)
        kept = []
        for lst in by_parent.values():
            lst.sort(key=lambda c: -c.value)
            kept.extend(lst[:p.per_parent])
        if p.refine_iters > 0 and kept:
            kept = self.refine_children(kept)
        return kept

    def _make_child(self, s, j, wait, t_dep, t_arr, dv, fuel_arr):
        b = self.b
        mat = b.material[j]
        stay = self.mining_time(j, fuel_arr)
        m = list(s.m)
        if mat < 3:
            m[mat] += min(b.mass[j], stay / TIME_TO_MINE_FULLY)
            fuel_after = fuel_arr
        else:
            fuel_after = min(1.0, fuel_arr + min(b.mass[j], stay / TIME_TO_MINE_FULLY))
        child = State(ast=j, t_arr=t_arr, stay_min=stay, fuel_arr=fuel_arr,
                      m=tuple(m), visited=s.visited | {j}, parent=s, dv=dv,
                      parent_stay=s.stay_min + wait)
        child.value = self.value(m, t_arr + stay, fuel_after)
        return child

    def _fuel_at_departure(self, s, wait):
        b = self.b
        wait = np.asarray(wait, float)
        if s.parent is not None and b.material[s.ast] == 3:
            gain = np.minimum(b.mass[s.ast], (s.stay_min + wait) / TIME_TO_MINE_FULLY)
            return np.minimum(1.0, s.fuel_arr + gain)
        return np.full(wait.shape, s.fuel_arr)

    def refine_children(self, kids):
        b, p = self.b, self.p
        n = len(kids)
        par = [c.parent for c in kids]
        src = np.array([q.ast for q in par]); dst = np.array([c.ast for c in kids])
        t_e = np.array([q.t_arr + q.stay_min for q in par])
        wmax = np.array([MAX_STAY - q.stay_min for q in par])
        w = np.array([c.parent_stay - q.stay_min for c, q in zip(kids, par)])
        tau = np.array([c.t_arr for c in kids]) - (t_e + w)
        dvb = np.array([c.dv for c in kids])
        gamma = p.dv_day_factor * TIME_TO_MINE_FULLY / DV_PER_FUEL
        best_cost = w + tau + gamma * dvb
        step = np.full(n, 2.0)
        dirs = np.array([(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, -1), (1, -1), (-1, 1)], float)
        fuel0 = [self._fuel_at_departure(q, 0.0) for q in par]
        for _ in range(p.refine_iters):
            W = np.clip(w[:, None] + step[:, None] * dirs[None, :, 0], 0.0, wmax[:, None])
            T = np.maximum(1.0, tau[:, None] + step[:, None] * dirs[None, :, 1])
            dep = t_e[:, None] + W
            arr = dep + T
            dvn = transfer_dv(b, np.repeat(src, 8), dep.ravel(), np.repeat(dst, 8), arr.ravel()).reshape(n, 8)
            fdep = np.stack([self._fuel_at_departure(q, W[i]) for i, q in enumerate(par)])
            ok = (fdep - dvn / DV_PER_FUEL >= p.fuel_margin) & (arr <= MISSION_DAYS)
            cost = np.where(ok, W + T + gamma * dvn, np.inf)
            j = np.argmin(cost, axis=1)
            cbest = cost[np.arange(n), j]
            better = cbest < best_cost - 1e-9
            w = np.where(better, W[np.arange(n), j], w)
            tau = np.where(better, T[np.arange(n), j], tau)
            dvb = np.where(better, dvn[np.arange(n), j], dvb)
            best_cost = np.where(better, cbest, best_cost)
            step = np.where(better, step, step * 0.5)
        out = []
        for i, (c, q) in enumerate(zip(kids, par)):
            fa = float(self._fuel_at_departure(q, w[i]) - dvb[i] / DV_PER_FUEL)
            out.append(self._make_child(q, c.ast, float(w[i]), float(t_e[i] + w[i]),
                                        float(t_e[i] + w[i] + tau[i]), float(dvb[i]), fa))
        return out

    def select(self, children):
        p = self.p
        children.sort(key=lambda c: -c.value)
        out, per_node = [], {}
        for c in children:
            if per_node.get(c.ast, 0) >= p.per_node:
                continue
            per_node[c.ast] = per_node.get(c.ast, 0) + 1
            out.append(c)
            if len(out) >= p.beam_width:
                break
        return out

    def initial_beam(self):
        b, p = self.b, self.p
        rng = np.random.default_rng(p.seed)
        val = b.mass.copy()
        val[b.material == 1] += 1.0
        val[b.material == 3] = 0
        targets = np.argsort(-val)[:p.n_starts]
        r0, _ = b.eph(self.all_ids, p.lead)
        rn = np.linalg.norm(r0, axis=1)
        starts = []
        used = set()
        for j in targets:
            th = np.arccos(np.clip(b.h_hat @ b.h_hat[j], -1, 1))
            da = (b.a - b.a[j]) / (2 * b.a[j])
            ang = np.arccos(np.clip((r0 @ r0[j]) / (rn * rn[j]), -1, 1))
            cost = da * da + th * th + (p.phase_w * ang) ** 2
            cost[j] = np.inf
            cost[b.material == 1] = np.inf
            for s in np.argsort(cost)[:3]:
                if int(s) not in used:
                    used.add(int(s)); starts.append(int(s)); break
        beam = [State(ast=s, t_arr=0.0, stay_min=MIN_STAY, fuel_arr=1.0, m=(0.0, 0.0, 0.0),
                      visited=frozenset([s])) for s in starts]
        return beam

    def run(self, initial=None):
        t0 = time.time()
        beam = list(initial) if initial else self.initial_beam()
        best = max(beam, key=lambda s: s.score) if initial else None
        depth = 0
        while beam:
            children = self.expand_level(beam)
            for c in children:
                if best is None or c.score > best.score:
                    best = c
            beam = self.select(children)
            depth += 1
            if self.p.verbose and beam:
                top = beam[0]
                print(f"depth {depth:3d}  t={top.t_arr:7.1f}  m={tuple(round(x,2) for x in top.m)} "
                      f"fuel={top.fuel_arr:.2f} V={top.value:.2f}  best={best.score:.3f}  "
                      f"[{time.time()-t0:.0f}s]", flush=True)
        return best


def state_to_solution(belt, s: State):
    chain = []
    while s is not None:
        chain.append(s)
        s = s.parent
    chain.reverse()
    t_arr, t_m, ids = [], [], []
    for k, st in enumerate(chain):
        ids.append(st.ast)
        t_arr.append(st.t_arr)
        if k + 1 < len(chain):
            t_m.append(chain[k + 1].parent_stay)
        else:
            t_m.append(st.stay_min)
    return t_arr, t_m, ids


def solution_to_state(bs: BeamSearch, sol, k):
    belt = bs.b
    x = convert_to_chromosome(sol["t_arr"] + sol["t_m"] + sol["ids"])
    _, info = fitness(belt, x)
    legs = info["legs"]
    ids, t_arr, t_m = sol["ids"], sol["t_arr"], sol["t_m"]
    st = State(ast=int(ids[0]), t_arr=float(t_arr[0]), stay_min=MIN_STAY, fuel_arr=1.0,
               m=(0.0, 0.0, 0.0), visited=frozenset([int(ids[0])]))
    m = [0.0, 0.0, 0.0]
    for i in range(1, k + 1):
        leg = legs[i - 1]
        j = leg["ast"]
        fa = leg["fuel"] - (leg["gain"] if leg["mat"] == 3 else 0.0)
        if leg["mat"] < 3:
            m[leg["mat"]] += leg["gain"]
        nxt = State(ast=j, t_arr=float(t_arr[i]), stay_min=bs.mining_time(j, fa), fuel_arr=fa,
                    m=tuple(m), visited=st.visited | {j}, parent=st, dv=leg["dv"],
                    parent_stay=float(t_m[i - 1]))
        st = nxt
    return st
