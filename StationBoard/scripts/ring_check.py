import bpy, math, json, itertools
from mathutils import Vector
FLOOR = 0.14
LAYOUT = [("intro",-136,2.05),("shearing",-105,1.72),("beating",-75,1.72),("laying",-49,2.05),
          ("water",49,2.05),("rolling",75,1.72),("horsedrag",105,1.72),("ready",136,2.05)]
def rect(cx, cy, rz, x0, x1, y0, y1):
    c, s = math.cos(rz), math.sin(rz)
    return [(cx + x*c - y*s, cy + x*s + y*c) for x, y in ((x0,y0),(x1,y0),(x1,y1),(x0,y1))]
def sat(A, B, margin=0.0):
    for P in (A, B):
        for i in range(4):
            p, q = P[i], P[(i+1)%4]
            ax = (-(q[1]-p[1]), q[0]-p[0]); l = math.hypot(*ax); ax = (ax[0]/l, ax[1]/l)
            a = [v[0]*ax[0]+v[1]*ax[1] for v in A]; b = [v[0]*ax[0]+v[1]*ax[1] for v in B]
            if max(a) + margin < min(b) or max(b) + margin < min(a): return False
    return True
def dist(A, B):
    # min distance between convex quads (vertex-edge brute force)
    def pe(p, a, b):
        ab = (b[0]-a[0], b[1]-a[1]); t = max(0, min(1, ((p[0]-a[0])*ab[0]+(p[1]-a[1])*ab[1])/(ab[0]**2+ab[1]**2)))
        return math.hypot(p[0]-a[0]-t*ab[0], p[1]-a[1]-t*ab[1])
    if sat(A, B): return 0.0
    return min(min(pe(p, Q[i], Q[(i+1)%4]) for p in P for i in range(4)) for P, Q in ((A,B),(B,A)))
furn = {}
for o in bpy.data.objects:
    if o.type != 'MESH' or not o.name.startswith("F_"): continue
    zmax = max((o.matrix_world @ Vector(c)).z for c in o.bound_box)
    if zmax < FLOOR + 0.05: continue       # rugs
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    pts = [(bb[i].x, bb[i].y) for i in (0, 3, 7, 4)]   # bottom face loop of bound_box
    furn[o.name] = (pts, zmax)
boards, zones, out = {}, {}, []
for sid, az, R in LAYOUT:
    a = math.radians(az); cx, cy = R*math.sin(a), R*math.cos(a); rz = -a
    boards[sid] = rect(cx, cy, rz, -0.38, 0.38, -0.19, 0.16)
    zones[sid] = rect(cx, cy, rz, -0.40, 0.40, -0.19-0.65, -0.19)   # where the player stands
for sid, az, R in LAYOUT:
    near = sorted((round(dist(boards[sid], p), 3), n) for n, (p, z) in furn.items())[:2]
    zone_hits = sorted((round(dist(zones[sid], p), 3), n) for n, (p, z) in furn.items() if z > FLOOR + 0.2)[:2]
    out.append({"id": sid, "az": az, "R": R, "board_nearest": near, "standzone_nearest": zone_hits})
bb_pairs = sorted((round(dist(boards[a], boards[b]), 3), a, b) for a, b in itertools.combinations(boards, 2))[:4]
# door corridor: x in [-0.6, 0.6], y < -1.2 (Blender, door at -Y)
door = [(-0.6,-2.95),(0.6,-2.95),(0.6,-1.2),(-0.6,-1.2)]
door_d = sorted((round(dist(boards[s], door), 3), s) for s in boards)[:2]
print("RING " + json.dumps({"stations": out, "board_board_min": bb_pairs, "door_corridor_min": door_d}))
