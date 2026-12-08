import json
import sys

import official_udp as off

path = sys.argv[1] if len(sys.argv) > 1 else "solution.json"
sol = json.load(open(path))
x = off.convert_to_chromosome(sol["t_arr"] + sol["t_m"] + sol["ids"])
f = off.udp.fitness(x)
off.udp.pretty(x)
print(f"\nofficial score J = {-f[0]:.6f}   (ours: {sol.get('score', float('nan')):.6f})")
print(f"equality constraint = {f[1]}   max inequality = {max(f[2:])}")
