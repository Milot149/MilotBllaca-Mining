import json, sys
import numpy as np
from astro import AsteroidBelt
from evaluator import convert_to_chromosome, fitness

def breakdown(belt, sol):
    x = convert_to_chromosome(sol["t_arr"] + sol["t_m"] + sol["ids"])
    f, info = fitness(belt, x)
    legs = info["legs"]
    mats = np.array([l["mat"] for l in legs])
    tof = np.array([l["tof"] for l in legs]); dv = np.array([l["dv"] for l in legs])
    tm = np.array([l["t_m"] for l in legs]); gain = np.array([l["gain"] for l in legs])
    useful_mine = np.minimum(tm, 30 * gain)
    print(f"score {-f[0]:.4f}  visits {len(legs)}  materials {np.round(info['materials'],3)}")
    print(f"flight days {tof.sum():.0f}  mining days(material) {useful_mine[mats<3].sum():.0f}  "
          f"refuel days {useful_mine[mats==3].sum():.0f}  idle/wait days {(tm-useful_mine).sum():.0f}")
    print(f"total dv {dv.sum()/1000:.1f} km/s, mean/leg {dv.mean():.0f} m/s, median {np.median(dv):.0f}; "
          f"mean tof {tof.mean():.1f} d; fuel collected {info['fuel_collected']:.2f}")
    for k in range(4):
        s = mats == k
        print(f"  type {k}: visits {s.sum():2d} mass {gain[s].sum():.2f}  mean dv in {dv[s].mean() if s.any() else 0:.0f}")
    return info

if __name__ == "__main__":
    belt = AsteroidBelt()
    breakdown(belt, json.load(open(sys.argv[1])))
