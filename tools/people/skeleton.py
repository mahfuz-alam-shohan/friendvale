"""The game's 33 bones, and how the source's 80 fold into them. All in Unity's axes: x right, y up, z forward."""
import numpy as np

def unity(p):                       # source: x to the person's left, y back, z up
    p = np.asarray(p, float)
    return np.stack([-p[..., 0], p[..., 2], -p[..., 1]], -1)
AXES = np.array([[-1., 0, 0], [0, 0, 1], [0, -1, 0]])

B = "Bip01 "
BONES = [("Hips", None, "Pelvis"), ("Spine", "Hips", "Spine"), ("Chest", "Spine", "Spine1"), ("UpperChest", "Chest", "Spine2"),
         ("Neck", "UpperChest", "Neck"), ("Head", "Neck", "Head"), ("Jaw", "Head", "MJaw"), ("EyeL", "Head", "LEye"), ("EyeR", "Head", "REye"),
         ("LidL", "Head", "LEyeBlinkTop"), ("LidR", "Head", "REyeBlinkTop")]
for s in "LR":
    BONES += [("Shoulder" + s, "UpperChest", s + " Clavicle"), ("Arm" + s, "Shoulder" + s, s + " UpperArm"), ("ForeArm" + s, "Arm" + s, s + " Forearm"),
              ("Hand" + s, "ForeArm" + s, s + " Hand"), ("Thumb" + s, "Hand" + s, s + " Finger0"), ("Fingers" + s, "Hand" + s, None), ("Tips" + s, "Fingers" + s, None)]
for s in "LR":
    BONES += [("Thigh" + s, "Hips", s + " Thigh"), ("Calf" + s, "Thigh" + s, s + " Calf"), ("Foot" + s, "Calf" + s, s + " Foot"), ("Toe" + s, "Foot" + s, s + " Toe0")]
NAMES = [b[0] for b in BONES]
INDEX = {n: i for i, n in enumerate(NAMES)}
PARENT = [-1 if b[1] is None else INDEX[b[1]] for b in BONES]

FOLD = {B + b[2]: INDEX[b[0]] for b in BONES if b[2]}
for s in "LR":
    for f in "1234":
        FOLD[f"{B}{s} Finger{f}"] = INDEX["Fingers" + s]
        FOLD[f"{B}{s} Finger{f}1"] = FOLD[f"{B}{s} Finger{f}2"] = INDEX["Tips" + s]
    FOLD[f"{B}{s} Finger01"] = FOLD[f"{B}{s} Finger02"] = INDEX["Thumb" + s]
for n in ("MBottomLip", "MTongue", "LMouthBottom", "RMouthBottom"):
    FOLD[B + n] = INDEX["Jaw"]
def fold(name):
    return FOLD.get(name, INDEX["Head"])      # the rest of the face moves with the head
def members(i):
    """Source bones whose turning a game bone copies (fingers: the mean of four)."""
    n, _, src = BONES[i]
    if src: return [B + src]
    s = n[-1]
    return [f"{B}{s} Finger{f}" + ("1" if n.startswith("Tips") else "") for f in "1234"]
def rest(source_bones):
    """Joint places of the game skeleton in the source's rest pose."""
    at = {b[0]: np.array(b[2])[:3, 3] for b in source_bones}
    return np.array([unity(np.mean([at[m] for m in members(i)], 0)) for i in range(len(BONES))])
