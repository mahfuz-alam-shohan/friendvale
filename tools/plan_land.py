"""Writes the hills, woods and meadows around the town and villages into map.json (safe to run again)."""
import json, os
PATH = os.path.join(os.path.dirname(__file__), "../Assets/_Friendvale/Data/World/map.json")
m = json.load(open(PATH))
T = lambda **k: [dict(species=s, perHectare=n) for s, n in k.items()]
trees = dict(
    meadow=T(oak=.8, maple=.6, linden=.5, birch=.8, bush=3), wildflowers=T(oak=.4, linden=.3, bush=1), oakwood=T(oak=52, linden=16, birch=8, bush=30, fern=70),
    birchgrove=T(birch=62, oak=4, bush=16, fern=30), pinehills=T(pine=84, birch=4, fern=36, bush=8), pinebirch=T(pine=40, birch=28, poplar=3, bush=14, fern=30),
    rockyhill=T(pine=7, birch=2, bush=10), farmland=T(poplar=1.5, oak=.5, bush=2), drymeadow=T(oak=2, poplar=1, bush=5), mixwood=T(maple=26, linden=22, oak=20, birch=10, bush=26, fern=50))
kinds = {k["id"]: k for k in m["landKinds"]}
if "mixwood" not in kinds:
    m["landKinds"].append(dict(id="mixwood", ground=dict(grass=.4, dry=.05, forest=1, rock=0), trees=[], grass=.3, flowers=[dict(color="white", density=.1), dict(color="purple", density=.06)], rocksPerHectare=1))
for k in m["landKinds"]: k["trees"] = trees[k["id"]]
# id, name, kind, x, z, radius, edge, lift
new = [(10, "Beacon Hill", "pinehills", 1330, 1190, 110, 50, 22), (11, "Long Wood", "mixwood", 755, 1230, 110, 45, 12), (12, "Fir Slopes", "pinehills", 1085, 1500, 95, 45, 24),
       (13, "South Wood", "mixwood", 1080, 640, 75, 30, 8), (14, "Sunny Down", "wildflowers", 1300, 750, 85, 45, 11), (15, "High Pines", "pinehills", 750, 1470, 125, 60, 30),
       (16, "Eagle Hill", "rockyhill", 1560, 1250, 130, 70, 38), (17, "West Ridge", "pinehills", 330, 1010, 120, 60, 30), (18, "Deep Wood", "mixwood", 760, 350, 130, 60, 22),
       (19, "Far Pines", "pinehills", 1385, 560, 125, 60, 28), (20, "Lone Hill", "rockyhill", 1190, 150, 130, 70, 36), (21, "Corner Ridge", "pinehills", 200, 210, 140, 60, 34),
       (22, "Vale Wood", "mixwood", 1850, 760, 110, 50, 20), (23, "East Ridge", "pinehills", 1930, 1370, 105, 50, 34), (24, "Old Coppice", "oakwood", 690, 1850, 130, 55, 20),
       (25, "North Ridge", "pinehills", 1300, 1850, 150, 60, 34), (26, "Pinewood Edge", "pinehills", 310, 1620, 85, 40, 20), (27, "Westing Wood", "mixwood", 110, 1080, 90, 40, 20)]
have = {a["id"]: a for a in m["lands"]}
for a in new:
    d = dict(zip(("id", "name", "kind", "x", "z", "radius", "edge", "lift"), a))
    if d["id"] in have: have[d["id"]].update(d)
    else: m["lands"].append(d)
json.dump(m, open(PATH, "w"), indent=1)
