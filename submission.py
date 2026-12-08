import json

import numpy as np


def create_submission(challenge_id, problem_id, x, fn_out="./submission.json", name="", description=""):
    d = {"decisionVector": np.asarray(x, dtype=float).tolist(),
         "problem": problem_id,
         "challenge": challenge_id,
         "name": name,
         "description": description}
    with open(fn_out, "wt") as fh:
        json.dump([d], fh, indent=6)
