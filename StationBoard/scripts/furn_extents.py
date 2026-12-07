import bpy, math, json
from mathutils import Vector
out = []
for o in bpy.data.objects:
    if not (o.name.startswith("F_") and o.type == "MESH"): continue
    pts = [o.matrix_world @ Vector(c) for c in o.bound_box]
    angs = [math.degrees(math.atan2(p.x, p.y)) for p in pts]   # 0 = north(+Y), 90 = east
    rs = [math.hypot(p.x, p.y) for p in pts]
    c = o.matrix_world.translation
    out.append({"n": o.name, "az": round(math.degrees(math.atan2(c.x, c.y)),1), "r": round(math.hypot(c.x,c.y),2),
                "az_min": round(min(angs),1), "az_max": round(max(angs),1), "rmin": round(min(rs),2),
                "zmax": round(max(p.z for p in pts),2)})
out.sort(key=lambda d: d["az"])
print("FURN " + json.dumps(out))
