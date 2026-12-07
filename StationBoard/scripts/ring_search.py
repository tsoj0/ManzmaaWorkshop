import bpy, math, json, itertools
from mathutils import Vector
FLOOR = 0.14
exec(open(__file__.replace("ring_search.py", "ring_geom.py")).read())
furn = {}
for o in bpy.data.objects:
    if o.type != 'MESH' or not o.name.startswith("F_"): continue
    zmax = max((o.matrix_world @ Vector(c)).z for c in o.bound_box)
    if zmax < FLOOR + 0.05: continue
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    furn[o.name] = ([(bb[i].x, bb[i].y) for i in (0, 3, 7, 4)], zmax)
bed = bpy.data.objects["F_Bed_W"]
bbW = [bed.matrix_world @ Vector(c) for c in bed.bound_box]
bed_inner = min(abs(p.x) for p in bbW)          # west bed inner face distance from centre (x axis)
res = {"bed_inner_face": round(bed_inner, 3)}

def place(az, R, face=None):
    a = math.radians(az); cx, cy = R*math.sin(a), R*math.cos(a)
    f = math.radians(az if face is None else face)
    return (cx, cy, -f)

def eval_station(cx, cy, rz):
    b = rect(cx, cy, rz, -0.38, 0.38, -0.19, 0.16)
    z = rect(cx, cy, rz, -0.35, 0.35, -0.19-0.55, -0.19)
    bd = min(dist(b, p) for p, _ in furn.values())
    zd = min(dist(z, p) for p, h in furn.values() if h > FLOOR + 0.2)
    return b, bd, zd

# bed boards: parallel to the bed, back 5 cm off the bed's inner face, tangential +/- off
stations = {}
gap_back = 0.05
for side, sg in (("W", -1), ("E", 1)):
    xr = bed_inner - gap_back - 0.16          # board origin distance from centre along the bed axis
    for off, tag in ((-0.44, "a"), (0.44, "b")):
        # bed axis = +/-X in Blender; tangential = Y
        cx, cy = sg * xr, off
        rz = -math.radians(90 * sg)           # front (-Y local) faces the centre line
        stations[side + tag] = (cx, cy, rz)
# ring boards: search
cands = {}
for key, az0 in (("intro", -136), ("laying", -52), ("water", 52), ("ready", 136)):
    best = None
    for daz in range(-10, 11):
        for R in [1.95 + 0.01*i for i in range(21)]:
            cx, cy, rz = place(az0 + daz, R)
            b, bd, zd = eval_station(cx, cy, rz)
            if bd < 0.06 or zd < 0.02: continue
            score = min(bd, 0.25) + min(zd, 0.25) - 0.002*abs(daz)
            if best is None or score > best[0]:
                best = (score, az0 + daz, round(R, 2), round(bd, 3), round(zd, 3))
    cands[key] = best
res["ring"] = cands
for key, (sc, az, R, bd, zd) in cands.items():
    stations[key] = place(az, R)
out = {}
boards = {}
for k, (cx, cy, rz) in stations.items():
    b, bd, zd = eval_station(cx, cy, rz)
    boards[k] = b
    out[k] = {"x": round(cx, 3), "y": round(cy, 3), "polar_az": round(math.degrees(math.atan2(cx, cy)), 1),
              "polar_R": round(math.hypot(cx, cy), 3), "facing_az": round(-math.degrees(rz), 1),
              "board_clear": round(bd, 3), "stand_clear": round(zd, 3)}
res["stations"] = out
res["board_board"] = sorted((round(dist(boards[a], boards[b]), 3), a, b) for a, b in itertools.combinations(boards, 2))[:4]
door = [(-0.6,-2.95),(0.6,-2.95),(0.6,-1.2),(-0.6,-1.2)]
res["door"] = sorted((round(dist(boards[s], door), 3), s) for s in boards)[:2]
print("SEARCH " + json.dumps(res))
