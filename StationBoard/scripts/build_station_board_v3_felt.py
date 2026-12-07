"""StationBoard v3: the v2 Mongolian painted-furniture board remade as a needle-felted wool toy.

Same size, same layout, same mount empties and same screen/title positions as v2, so the
Unity instructions still fit. What changes:
  - every part is soft and puffy (big rounded edges), frames are stuffed wool ropes,
    brass beads/knobs/studs become felt balls, ornaments are wool appliqué;
  - materials are matte wool with sheen: colour x T_Felt_Fibers, T_Felt_Fibers_Normal,
    UVs in world scale (1 UV unit = 0.15 m) so the fibres are the same size everywhere;
  - Board_Fuzz: a thin transparent shell of loose fibres around the felt parts (optional in Unity);
  - previews are lit like a storybook (low warm back light, soft sky, mint felt ground).

Writes StationBoard_v3_Felt.blend, StationBoard_v3_Felt.fbx and
Previews/StationBoard_v3_Felt_preview_*.png into the StationBoard folder.
Needs the textures from felt_textures.py (and T_Medallion_Placeholder from raster_svg.py).

usage: blender -b --factory-startup --python run.py -- build_station_board_v3_felt.py
       (set STATIONBOARD_OUT=/some/dir/ to write somewhere else)
"""
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, noise

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.environ.get("STATIONBOARD_OUT", ROOT).rstrip("/") + "/"
TEX = os.path.join(ROOT, "Textures") + "/"
os.makedirs(OUT + "Previews", exist_ok=True)
NAME = "StationBoard_v3_Felt"
info = {"warn": []}
rnd = random.Random(5)

# ================================================================ clean file
scene = bpy.context.scene
for s in list(bpy.data.scenes):
    if s != scene:
        bpy.data.scenes.remove(s)
bpy.data.batch_remove(list(bpy.data.objects))
for c in list(bpy.data.collections):
    bpy.data.collections.remove(c)
bpy.data.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)
scene.name = "StationBoard"
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
coll = bpy.data.collections.new("StationBoard")
scene.collection.children.link(coll)

# ================================================================ materials
def lin(h):
    h = h.lstrip('#')
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return tuple(out)

def _set(bsdf, key, val):
    try:
        bsdf.inputs[key].default_value = val
    except Exception as e:
        info["warn"].append("input %s: %s" % (key, e))

def _img(nt, png, noncolor=False, loc=(0, 0)):
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(TEX + png, check_existing=True)
    if noncolor:
        t.image.colorspace_settings.name = 'Non-Color'
    t.location = loc
    return t

def felt_mat(name, color_hex=None, base_png="T_Felt_Fibers.png", normal_png="T_Felt_Fibers_Normal.png",
             normal_strength=1.0, sheen=0.7):
    """Matte wool: base = colour x fibre tile (or an image), fibre normal map, sheen for the fuzzy rim."""
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf is None:
        nt.nodes.clear()
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        nt.links.new(bsdf.outputs[0], out.inputs[0])
    tint = lin(color_hex) if color_hex else (1.0, 1.0, 1.0)
    tex = _img(nt, base_png, loc=(-700, 300))
    if color_hex:
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.location = (-350, 300)
        mix.inputs[0].default_value = 1.0
        a = next(s for s in mix.inputs if s.identifier == "A_Color")
        b = next(s for s in mix.inputs if s.identifier == "B_Color")
        res = next(s for s in mix.outputs if s.identifier == "Result_Color")
        nt.links.new(tex.outputs["Color"], a)
        b.default_value = (*tint, 1.0)
        nt.links.new(res, bsdf.inputs["Base Color"])
    else:
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if normal_png:
        n = _img(nt, normal_png, noncolor=True, loc=(-700, -200))
        nm = nt.nodes.new("ShaderNodeNormalMap"); nm.location = (-350, -200)
        nm.inputs["Strength"].default_value = normal_strength
        nt.links.new(n.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    sheen_tint = tuple(0.65 * c + 0.35 for c in tint)
    _set(bsdf, "Roughness", 0.92)
    _set(bsdf, "Specular IOR Level", 0.25)
    _set(bsdf, "Sheen Weight", sheen)
    _set(bsdf, "Sheen Roughness", 0.35)
    _set(bsdf, "Sheen Tint", (*sheen_tint, 1.0))
    _set(bsdf, "Subsurface Weight", 0.25)
    _set(bsdf, "Subsurface Scale", 0.004)
    m.diffuse_color = (*tint, 1.0)
    m.roughness = 0.92
    m["felt_colour"] = color_hex or "#FFFFFF"
    return m

PAL = {"orange": "#D47A2C", "green": "#2E7A5A", "yellow": "#E9B44C", "cream": "#F2E8D6",
       "red": "#C23B40", "blue": "#4C8CC4"}
M_ORANGE = felt_mat("M_Felt_Orange", PAL["orange"])
M_GREEN = felt_mat("M_Felt_Green", PAL["green"])
M_YELLOW = felt_mat("M_Felt_Yellow", PAL["yellow"])
M_CREAM = felt_mat("M_Felt_Cream", PAL["cream"])
M_RED = felt_mat("M_Felt_Red", PAL["red"])
M_BLUE = felt_mat("M_Felt_Blue", PAL["blue"])
M_ORN = felt_mat("M_Felt_Ornament", None, "T_Felt_Ornament_Atlas.png", "T_Felt_Ornament_Atlas_Normal.png")
M_MED = felt_mat("M_Medallion", None, "T_Medallion_Placeholder.png", None)
M_SCREEN = bpy.data.materials.new("M_Screen")
M_SCREEN.diffuse_color = (0.035, 0.035, 0.035, 1.0)
try:
    M_SCREEN.use_nodes = True
    sb = M_SCREEN.node_tree.nodes["Principled BSDF"]
    sb.inputs["Base Color"].default_value = (0.035, 0.035, 0.035, 1.0)
    sb.inputs["Roughness"].default_value = 0.4
except Exception:
    pass
BALL_COLS = [M_CREAM, M_RED, M_BLUE, M_YELLOW]

EXPLICIT_UV = {"M_Felt_Ornament", "M_Medallion"}

# ================================================================ atlas UV helpers (same layout as v2)
ATLAS = 2048.0
REG = {"ugalz": (0, 0, 1024, 1024), "ulzii": (1024, 0, 1024, 1024), "tile": (0, 1024, 512, 512),
       "drawer": (512, 1024, 1024, 512), "column": (1792, 1024, 256, 1024),
       "alkhan": (0, 1536, 1792, 256), "dentil": (0, 1792, 1792, 256)}
INSET = 3.0

def px_uv(x, y):
    return (x / ATLAS, 1.0 - y / ATLAS)

def region_uv_rect(name, crop_w=None, inset=INSET):
    x, y, w, h = REG[name]
    if crop_w is not None:
        x += (w - crop_w) / 2; w = crop_w
    u0, v1 = px_uv(x + inset, y + inset)
    u1, v0 = px_uv(x + w - inset, y + h - inset)
    return u0, v0, u1, v1

# ================================================================ bmesh helpers
class MB:
    def __init__(self, name, mats):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.verify()
        self.mats = mats
    def mi(self, m):
        return self.mats.index(m)

def box(mb, mn, mx, mat, bevel=0.0, seg=2, bevel_mat=None):
    """Box; a big bevel with 2-3 segments makes it a soft felt slab."""
    mn, mx = Vector(mn), Vector(mx)
    s = mx - mn
    bevel = min(bevel, 0.49 * min(s))
    m4 = Matrix.Translation((mn + mx) / 2) @ Matrix.Diagonal((s.x, s.y, s.z, 1.0))
    bm = mb.bm
    verts = bmesh.ops.create_cube(bm, size=1.0, matrix=m4)['verts']
    for f in set(f for v in verts for f in v.link_faces):
        f.material_index = mb.mi(mat)
    if bevel > 0:
        edges = list(set(e for v in verts for e in v.link_edges))
        r = bmesh.ops.bevel(bm, geom=edges, offset=bevel, offset_type='OFFSET', segments=seg,
                            profile=0.5, affect='EDGES', clamp_overlap=True)
        for f in r['faces']:
            f.material_index = mb.mi(bevel_mat or mat)

def frame_of(axis_n):
    n = Vector(axis_n).normalized()
    up = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((0, 1, 0))
    right = up.cross(n).normalized()
    up = n.cross(right).normalized()
    return right, up

def quad(mb, corners, uvs, mat):
    bm = mb.bm
    vs = [bm.verts.new(c) for c in corners]
    f = bm.faces.new(vs)
    f.material_index = mb.mi(mat)
    for loop, uv in zip(f.loops, uvs):
        loop[mb.uv].uv = uv
    return f

def orn_quad(mb, center, normal, w, h, region, flipu=False, flipv=False, crop_w=None, mat=None):
    right, up = frame_of(normal)
    c = Vector(center)
    corners = [c - right * w / 2 - up * h / 2, c + right * w / 2 - up * h / 2,
               c + right * w / 2 + up * h / 2, c - right * w / 2 + up * h / 2]
    u0, v0, u1, v1 = region_uv_rect(region, crop_w)
    if flipu: u0, u1 = u1, u0
    if flipv: v0, v1 = v1, v0
    quad(mb, corners, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], mat or M_ORN)

def strip(mb, p0, along, up, length, height, region, cells_in_region, mat=None):
    p0, A, U = Vector(p0), Vector(along).normalized(), Vector(up).normalized()
    u0, v0, u1, v1 = region_uv_rect(region, inset=0.0)
    vin = INSET / ATLAS
    v0 += vin; v1 -= vin
    chunk = cells_in_region * height
    s = 0.0
    while s < length - 1e-6:
        e = min(s + chunk, length)
        frac = (e - s) / chunk
        ua, ub = u0 + vin, u0 + (u1 - u0) * frac - vin
        bl = p0 + A * s; br = p0 + A * e
        quad(mb, [bl, br, br + U * height, bl + U * height], [(ua, v0), (ub, v0), (ub, v1), (ua, v1)], mat or M_ORN)
        s = e

def ball(mb, c, r, mat, seg=7, rings=5, squash=(1, 1, 1), lump=0.07):
    """Felt ball: a low uv-sphere, slightly lumpy and squashed so no two look the same."""
    c = Vector(c)
    m4 = Matrix.Translation(c) @ Matrix.Diagonal((*squash, 1.0))
    res = bmesh.ops.create_uvsphere(mb.bm, u_segments=seg, v_segments=rings, radius=r, matrix=m4)
    off = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), rnd.uniform(0, 50)))
    for v in res['verts']:
        d = v.co - c
        if d.length > 1e-9:
            v.co = c + d * (1.0 + lump * noise.noise(d.normalized() * 1.6 + off))
    for f in set(f for v in res['verts'] for f in v.link_faces):
        f.material_index = mb.mi(mat)

def revolve(mb, p0, d, prof, mat, segs=10):
    bm = mb.bm
    D = Vector(d).normalized()
    e1 = D.orthogonal().normalized(); e2 = D.cross(e1)
    rings = []
    for t, r in prof:
        c = Vector(p0) + D * t
        if r <= 1e-9:
            rings.append([bm.verts.new(c)])
        else:
            rings.append([bm.verts.new(c + r * (math.cos(a) * e1 + math.sin(a) * e2))
                          for a in (2 * math.pi * i / segs for i in range(segs))])
    mi = mb.mi(mat)
    for A, B in zip(rings, rings[1:]):
        for i in range(segs):
            j = (i + 1) % segs
            if len(A) == 1 and len(B) == 1:
                continue
            if len(A) == 1:
                f = bm.faces.new((A[0], B[j], B[i]))
            elif len(B) == 1:
                f = bm.faces.new((A[i], A[j], B[0]))
            else:
                f = bm.faces.new((A[i], A[j], B[j], B[i]))
            f.material_index = mi

def rope(mb, pts, r, mat, segs=6, closed=False, up=None, wobble=0.10, freq=22.0):
    """Stuffed wool rope along a polyline. Radius wobbles a little (hand-rolled).
    Open ropes get rounded end caps. `up` keeps the cross-section frame steady on planar paths."""
    bm = mb.bm
    P = [Vector(p) for p in pts]
    n = len(P)
    T = []
    for i in range(n):
        if closed:
            t = P[(i + 1) % n] - P[(i - 1) % n]
        else:
            t = P[min(i + 1, n - 1)] - P[max(i - 1, 0)]
        T.append(t.normalized())
    N0 = Vector(up) if up is not None else T[0].orthogonal()
    N0 = (N0 - T[0] * N0.dot(T[0])).normalized()
    Ns = [N0]
    for i in range(1, n):
        v = Ns[-1] - T[i] * Ns[-1].dot(T[i])
        Ns.append(v.normalized())
    off = Vector((rnd.uniform(0, 50), rnd.uniform(0, 50), rnd.uniform(0, 50)))
    angs = [2 * math.pi * k / segs for k in range(segs)]
    rings, radii = [], []
    for i in range(n):
        B = T[i].cross(Ns[i])
        rr = r * (1.0 + wobble * noise.noise(P[i] * freq + off))
        radii.append(rr)
        rings.append([bm.verts.new(P[i] + rr * (math.cos(a) * Ns[i] + math.sin(a) * B)) for a in angs])
    mi = mb.mi(mat)
    pairs = list(zip(rings, rings[1:]))
    if closed:
        pairs.append((rings[-1], rings[0]))
    for A, Bq in pairs:
        for k in range(segs):
            l = (k + 1) % segs
            bm.faces.new((A[k], A[l], Bq[l], Bq[k])).material_index = mi
    if not closed:
        for idx, sgn in ((0, -1.0), (n - 1, 1.0)):
            ring = rings[idx]
            Bv = T[idx].cross(Ns[idx])
            mid = [bm.verts.new(P[idx] + T[idx] * sgn * radii[idx] * 0.55 +
                                radii[idx] * 0.75 * (math.cos(a) * Ns[idx] + math.sin(a) * Bv)) for a in angs]
            tip = bm.verts.new(P[idx] + T[idx] * sgn * radii[idx] * 0.85)
            for k in range(segs):
                l = (k + 1) % segs
                if sgn > 0:
                    bm.faces.new((ring[k], ring[l], mid[l], mid[k])).material_index = mi
                    bm.faces.new((mid[k], mid[l], tip)).material_index = mi
                else:
                    bm.faces.new((ring[l], ring[k], mid[k], mid[l])).material_index = mi
                    bm.faces.new((mid[l], mid[k], tip)).material_index = mi

def rrect_path(cx, cz, hw, hh, rad, y, n_corner=4, step=0.09):
    """Closed rounded rectangle in the XZ plane at depth y (counter-clockwise seen from -Y)."""
    pts = []
    corners = [(cx + hw - rad, cz - hh + rad, -90), (cx + hw - rad, cz + hh - rad, 0),
               (cx - hw + rad, cz + hh - rad, 90), (cx - hw + rad, cz - hh + rad, 180)]
    for k, (ccx, ccz, a0) in enumerate(corners):
        for i in range(n_corner + 1):
            a = math.radians(a0 + 90 * i / n_corner)
            pts.append(Vector((ccx + rad * math.cos(a), y, ccz + rad * math.sin(a))))
        nxt = corners[(k + 1) % 4]
        a1 = math.radians(a0 + 90)
        p_end = Vector((ccx + rad * math.cos(a1), y, ccz + rad * math.sin(a1)))
        a2 = math.radians(nxt[2])
        p_next = Vector((nxt[0] + rad * math.cos(a2), y, nxt[1] + rad * math.sin(a2)))
        L = (p_next - p_end).length
        m = int(L // step)
        for j in range(1, m + 1):
            pts.append(p_end.lerp(p_next, j / (m + 1)))
    out = []
    for p in pts:
        if not out or (p - out[-1]).length > 1e-5:
            out.append(p)
    if len(out) > 1 and (out[0] - out[-1]).length <= 1e-5:
        out.pop()
    return out

def fillet(pts, rad, n=3, step=0.09):
    """Round the corners of an open polyline and add points along long straights."""
    P = [Vector(p) for p in pts]
    core = [P[0]]
    for i in range(1, len(P) - 1):
        a, b, c = P[i - 1], P[i], P[i + 1]
        p1 = b + (a - b).normalized() * rad; p2 = b + (c - b).normalized() * rad
        core += [p1 * (1 - t) ** 2 + b * 2 * (1 - t) * t + p2 * t * t for t in (k / n for k in range(n + 1))]
    core.append(P[-1])
    out = [core[0]]
    for a, b in zip(core, core[1:]):
        m = max(1, int((b - a).length // step))
        out += [a.lerp(b, k / m) for k in range(1, m + 1)]
    return out

def pillow(mb, c, n, r, thick, dome, front_mat, side_mat, uv_center=(0.5, 0.5), uv_radius=(0.5, 0.5), segs=20):
    """Stuffed felt disc: domed front (planar-mapped texture), rounded edge, flat back."""
    bm = mb.bm
    N = Vector(n).normalized()
    right, up = frame_of(N)
    C = Vector(c)
    prof = [(dome, 0.0), (dome * 0.86, 0.55), (dome * 0.45, 0.88), (0.0, 1.0),
            (-thick * 0.7, 0.97), (-thick, 0.80), (-thick, 0.0)]           # (height along N, radius / r)
    rings = []
    for h, rf in prof:
        if rf == 0.0:
            rings.append([bm.verts.new(C + N * h)])
        else:
            rings.append([bm.verts.new(C + N * h + r * rf * (math.cos(a) * right + math.sin(a) * up))
                          for a in (2 * math.pi * i / segs for i in range(segs))])
    fmi, smi = mb.mi(front_mat), mb.mi(side_mat)
    def uv_of(v):
        d = v.co - C
        return (uv_center[0] + d.dot(right) / r * uv_radius[0], uv_center[1] + d.dot(up) / r * uv_radius[1])
    for ri, (A, Bq) in enumerate(zip(rings, rings[1:])):
        front = ri < 3
        for i in range(segs):
            j = (i + 1) % segs
            if len(A) == 1:
                f = bm.faces.new((A[0], Bq[i], Bq[j]))
            elif len(Bq) == 1:
                f = bm.faces.new((A[j], A[i], Bq[0]))
            else:
                f = bm.faces.new((A[i], Bq[i], Bq[j], A[j]))
            f.material_index = fmi if front else smi
            if front:
                for loop in f.loops:
                    loop[mb.uv].uv = uv_of(loop.vert)

def ribbon2d(pts, widths):
    n = len(pts)
    L, R = [], []
    for i in range(n):
        x, y = pts[i]
        if i == 0:
            dx, dy = pts[1][0] - x, pts[1][1] - y; m = 1.0
        elif i == n - 1:
            dx, dy = x - pts[i - 1][0], y - pts[i - 1][1]; m = 1.0
        else:
            d0 = (x - pts[i - 1][0], y - pts[i - 1][1]); d1 = (pts[i + 1][0] - x, pts[i + 1][1] - y)
            l0 = math.hypot(*d0); l1 = math.hypot(*d1)
            dx, dy = d0[0] / l0 + d1[0] / l1, d0[1] / l0 + d1[1] / l1
            l = math.hypot(dx, dy)
            m = min(1.0 / max(d0[0] / l0 * dx / l + d0[1] / l0 * dy / l, 0.4), 2.5)
        l = math.hypot(dx, dy)
        nx, ny = -dy / l, dx / l
        w = widths[i] / 2 * m
        L.append((x + nx * w, y + ny * w)); R.append((x - nx * w, y - ny * w))
    return L + R[::-1]

def prism(mb, prof, plane, a0, a1, mat, bevel=0.0, seg=1, bevel_mat=None):
    bm = mb.bm
    def P(p, a):
        return Vector((a, p[0], p[1])) if plane == 'YZ' else Vector((p[0], a, p[1]))
    v0 = [bm.verts.new(P(p, a0)) for p in prof]
    v1 = [bm.verts.new(P(p, a1)) for p in prof]
    n = len(prof)
    faces = [bm.faces.new(v0[::-1]), bm.faces.new(v1)]
    caps = list(faces)
    for i in range(n):
        j = (i + 1) % n
        faces.append(bm.faces.new((v0[i], v0[j], v1[j], v1[i])))
    for f in faces:
        f.material_index = mb.mi(mat)
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    if bevel > 0:
        edges = [e for f in caps for e in f.edges]
        r = bmesh.ops.bevel(bm, geom=edges, offset=bevel, offset_type='OFFSET', segments=seg,
                            profile=0.5, affect='EDGES', clamp_overlap=True)
        for f in r['faces']:
            f.material_index = mb.mi(bevel_mat or mat)

def finish(mb, parent, smooth_angle=65):
    bm = mb.bm
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    big = [f for f in bm.faces if len(f.verts) > 4]
    if big:
        bmesh.ops.triangulate(bm, faces=big, quad_method='BEAUTY', ngon_method='EAR_CLIP')
    me = bpy.data.meshes.new(mb.name)
    bm.to_mesh(me)
    bm.free()
    for m in mb.mats:
        me.materials.append(m)
    try:
        me.shade_smooth()
        me.set_sharp_from_angle(angle=math.radians(smooth_angle))
    except Exception as e:
        info["warn"].append("smooth:" + str(e))
    ob = bpy.data.objects.new(mb.name, me)
    coll.objects.link(ob)
    ob.parent = parent
    return ob

def empty(name, loc, parent, size=0.05, kind='ARROWS'):
    e = bpy.data.objects.new(name, None)
    e.empty_display_type = kind
    e.empty_display_size = size
    e.location = loc
    coll.objects.link(e)
    e.parent = parent
    return e

# ================================================================ layout (metres, same as v2)
FY = -0.03
BY = 0.07
W2 = 0.36
SX, SZ0, SZ1 = 0.30, 1.18, 1.52
SCREEN_Y = -0.04
Z_PLINTH = 0.14
Z_BEAD0, Z_BEAD1 = 1.015, 1.05
Z_DRAW0, Z_DRAW1 = 1.05, 1.15
Z_LEDGE = 1.165
Z_CORN0, Z_CORN1 = 1.575, 1.605
NICHE_X = 0.338
COL_X, COL_Y, COL_R = 0.345, -0.10, 0.016
XZ_UP = Vector((0, -1, 0))        # rope frame hint for ropes lying in the front (XZ) plane

root = empty("StationBoard", (0, 0, 0), None, size=0.25, kind='PLAIN_AXES')
empties = {}

# ================================================================ Board_Frame
mb = MB("Board_Frame", [M_ORANGE, M_GREEN, M_YELLOW, M_CREAM, M_RED, M_BLUE, M_ORN, M_MED])
# body: one soft orange felt slab
box(mb, (-W2, FY, Z_PLINTH), (W2, BY, Z_CORN0), M_ORANGE, 0.034, 3)
# niche: yellow felt back, puffy orange side pillars
box(mb, (-0.334, FY - 0.006, Z_LEDGE), (0.334, FY + 0.004, Z_CORN0 - 0.004), M_YELLOW, 0.004, 2)
for s in (-1, 1):
    x0, x1 = sorted((s * 0.318, s * 0.364))
    box(mb, (x0, -0.088, Z_LEDGE), (x1, FY + 0.012, Z_CORN0), M_ORANGE, 0.014, 2)
# niche floor ledge
box(mb, (-0.37, -0.125, Z_DRAW1), (0.37, FY + 0.004, Z_LEDGE), M_ORANGE, 0.0065, 2)
# screen frame: a green wool rope around the screen, a thin cream cord just inside it
SR = 0.0135
rope(mb, rrect_path(0, (SZ0 + SZ1) / 2, SX + SR, (SZ1 - SZ0) / 2 + SR, 0.028, SCREEN_Y - 0.004, 4, 0.08),
     SR, M_GREEN, segs=7, closed=True, up=XZ_UP, wobble=0.08)

# --- felt-ball garland on a green band (was the brass bead row)
box(mb, (-W2 + 0.018, FY - 0.013, Z_BEAD0), (W2 - 0.018, FY + 0.004, Z_BEAD1), M_GREEN, 0.006, 2)
bead_h = Z_BEAD1 - Z_BEAD0
strip(mb, (-W2 + 0.026, FY - 0.0135, Z_BEAD0 + 0.006), (1, 0, 0), (0, 0, 1), 2 * W2 - 0.052, bead_h - 0.012,
      "dentil", 1792 / 256.0)
n_balls = 19
for i in range(n_balls):
    x = -W2 + 0.04 + (2 * W2 - 0.08) * i / (n_balls - 1)
    ball(mb, (x, FY - 0.017, Z_BEAD0 + bead_h * 0.62), 0.0105, BALL_COLS[i % 4], seg=7, rings=5,
         squash=(1, 0.85, 0.95))

# --- framed panels: green felt field, yellow wool-rope border, felt tiles on the corners
PF = FY - 0.012                  # front face of the green panel fields
def framed_panel(x_half, z0, z1, fw, bottom_tiles=True):
    box(mb, (-x_half + 0.003, PF, z0 + 0.003), (x_half - 0.003, FY + 0.004, z1 - 0.003), M_GREEN, 0.0075, 3)
    rr = fw * 0.36
    rope(mb, rrect_path(0, (z0 + z1) / 2, x_half - fw / 2, (z1 - z0) / 2 - fw / 2, 0.02, PF, 3, 0.1),
         rr, M_YELLOW, segs=6, closed=True, up=XZ_UP, wobble=0.12)
    ts = fw + 0.014
    for x in (-x_half + fw / 2, x_half - fw / 2):
        for z in ((z0 + fw / 2, z1 - fw / 2) if bottom_tiles else (z1 - fw / 2,)):
            box(mb, (x - ts / 2, PF - rr - 0.008, z - ts / 2), (x + ts / 2, PF, z + ts / 2),
                M_BLUE, 0.0045, 1)
            orn_quad(mb, (x, PF - rr - 0.0085, z), (0, -1, 0), ts - 0.008, ts - 0.008, "tile")
    return (-x_half + fw, z0 + fw, x_half - fw, z1 - fw)

LP = framed_panel(0.31, 0.17, 0.445, 0.03)
fx0, fz0, fx1, fz1 = LP
cs = (fz1 - fz0) / 2 - 0.002
yq = PF - 0.0005
for sx_, flipu in ((-1, False), (1, True)):
    for top, flipv in ((True, False), (False, True)):
        cx = (fx0 + cs / 2) if sx_ < 0 else (fx1 - cs / 2)
        cz = (fz1 - cs / 2) if top else (fz0 + cs / 2)
        orn_quad(mb, (cx, yq, cz), (0, -1, 0), cs, cs, "ugalz", flipu=flipu, flipv=flipv)
# medallion: stuffed felt cushion (M_Medallion on its face) inside a cream wool ring
med_c = Vector((0, PF, (fz0 + fz1) / 2))
med_r = 0.074
pillow(mb, med_c, (0, -1, 0), med_r, 0.004, 0.011, M_MED, M_GREEN, segs=24)
rope(mb, rrect_path(0, med_c.z, med_r + 0.006, med_r + 0.006, med_r + 0.006, med_c.y - 0.002, 6, 1.0),
     0.0075, M_CREAM, segs=6, closed=True, up=XZ_UP, wobble=0.12)

framed_panel(0.31, 0.475, 0.995, 0.025, bottom_tiles=False)

# little felt balls where the brass studs were
for x in (-W2 + 0.025, W2 - 0.025):
    for k, z in enumerate((0.46, 1.003)):
        ball(mb, (x, FY - 0.003, z), 0.0085, (M_CREAM, M_BLUE)[k], seg=6, rings=4, squash=(1, 0.7, 1))

# side medallion (+X side): ulzii felt cushion, cream rim, wool-wrapped ring
SM_C = Vector((W2, 0.02, 0.80))
pillow(mb, SM_C + Vector((0.004, 0, 0)), (1, 0, 0), 0.036, 0.009, 0.008, M_ORN, M_YELLOW,
       uv_center=px_uv(1024 + 512, 512), uv_radius=(470 / ATLAS, 470 / ATLAS), segs=18)
revolve(mb, SM_C + Vector((0.006, 0, 0)), (1, 0, 0),
        [(0, 0.0), (0, 0.010), (0.008, 0.0105), (0.016, 0.0075), (0.021, 0.0055), (0.024, 0.0)], M_CREAM, 8)
pivot = SM_C + Vector((0.026, 0, 0))
th = math.radians(25)
Zr = Vector((-math.sin(th), 0, math.cos(th)))
ringN = Zr.cross(Vector((0, 1, 0))).normalized()
RR = 0.026
ring_c = pivot - Zr * (RR - 0.004)
ring_pts = []
e1 = Zr; e2 = ringN.cross(Zr).normalized()
for i in range(16):
    a = 2 * math.pi * i / 16
    ring_pts.append(ring_c + RR * (math.cos(a) * e1 + math.sin(a) * e2))
rope(mb, ring_pts, 0.0062, M_CREAM, segs=6, closed=True, up=ringN, wobble=0.10)
empties["Mount_Ring"] = tuple(ring_c - Zr * RR)

ob_frame = finish(mb, root)

# ================================================================ Board_Columns (rolled felt, vine appliqué, felt buns)
mb = MB("Board_Columns", [M_ORN, M_YELLOW])
cz0, cz1 = Z_LEDGE + 0.012, Z_CORN0 - 0.012
u0, v0, u1, v1 = region_uv_rect("column")
SEG = 10
for s in (-1, 1):
    cx = s * COL_X
    bm = mb.bm
    rings = []
    for z in (cz0, cz1):
        rings.append([bm.verts.new((cx + COL_R * math.cos(2 * math.pi * i / SEG),
                                    COL_Y + COL_R * math.sin(2 * math.pi * i / SEG), z)) for i in range(SEG)])
    for i in range(SEG):
        j = (i + 1) % SEG
        f = bm.faces.new((rings[0][i], rings[0][j], rings[1][j], rings[1][i]))
        f.material_index = 0
        ua = u0 + (u1 - u0) * (i / SEG); ub = u0 + (u1 - u0) * ((i + 1) / SEG)
        for loop, uv in zip(f.loops, ((ua, v0), (ub, v0), (ub, v1), (ua, v1))):
            loop[mb.uv].uv = uv
    bun = [(0, 0.0), (0, 0.021), (0.007, 0.0235), (0.014, 0.020), (0.019, 0.012), (0.021, 0.0)]
    revolve(mb, (cx, COL_Y, Z_LEDGE), (0, 0, 1), bun, M_YELLOW, 10)
    revolve(mb, (cx, COL_Y, Z_CORN0), (0, 0, -1), bun, M_YELLOW, 10)
ob_cols = finish(mb, root, smooth_angle=70)

# ================================================================ Board_Cornice
mb = MB("Board_Cornice", [M_GREEN, M_YELLOW, M_CREAM, M_RED, M_ORN])
CX = 0.37
box(mb, (-CX, -0.13, Z_CORN0), (CX, BY + 0.005, Z_CORN1), M_GREEN, 0.0055, 2)
fas_h = Z_CORN1 - Z_CORN0 - 0.011
strip(mb, (-CX + 0.008, -0.1306, Z_CORN0 + 0.0055), (1, 0, 0), (0, 0, 1), 2 * (CX - 0.008), fas_h, "alkhan", 7)
# puffy sloped roof
prism(mb, [(-0.13, Z_CORN1 - 0.004), (BY + 0.005, Z_CORN1 - 0.004), (BY + 0.005, 1.645), (-0.13, 1.618)], 'YZ',
      -0.355, 0.355, M_GREEN, 0.008, 2)
# yellow wool eave with curled-up ends
EZ, EY = 1.612, -0.134
def curl(sign):
    pts = []
    c = (0.35, EZ + 0.03)
    n = 14
    for i in range(n + 1):
        t = i / n
        a = math.radians(-90 + 270 * t)
        r = 0.03 + (0.012 - 0.03) * t
        pts.append(Vector((sign * (c[0] + r * math.cos(a)), EY, c[1] + r * math.sin(a))))
    return pts
path = [p for p in reversed(curl(-1))] + [Vector((-0.18, EY, EZ)), Vector((0.0, EY, EZ)), Vector((0.18, EY, EZ))] + curl(1)
rope(mb, path, 0.0095, M_YELLOW, segs=7, up=Vector((0, -1, 0)), wobble=0.12)
# crest: ulzii cushion with a cream rim, on a felt bun, a red felt ball on top
CR_C = Vector((0, -0.114, 1.657))
CR_R = 0.033
revolve(mb, (0, -0.112, 1.616), (0, 0, 1), [(0, 0.0), (0, 0.017), (0.006, 0.016), (0.012, 0.009), (0.015, 0.0)],
        M_YELLOW, 10)
pillow(mb, CR_C, (0, -1, 0), CR_R, 0.009, 0.007, M_ORN, M_YELLOW,
       uv_center=px_uv(1024 + 512, 512), uv_radius=(470 / ATLAS, 470 / ATLAS), segs=18)
rope(mb, rrect_path(0, CR_C.z, CR_R + 0.004, CR_R + 0.004, CR_R + 0.004, CR_C.y - 0.001, 5, 1.0),
     0.0055, M_CREAM, segs=6, closed=True, up=XZ_UP, wobble=0.12)
ball(mb, (0, -0.110, CR_C.z + CR_R + 0.012), 0.0085, M_RED, seg=7, rings=5)
ob_corn = finish(mb, root)

# ================================================================ Board_Stand (green felt plinth)
mb = MB("Board_Stand", [M_GREEN, M_YELLOW, M_ORN])
PX, PY0, PY1 = 0.38, -0.19, 0.16
box(mb, (-PX, PY0, 0.108), (PX, PY1, Z_PLINTH + 0.004), M_GREEN, 0.012, 2)

def foot_profile(L, H=0.112, foot=0.075, step=0.018, arch=0.05):
    h = L / 2
    pts = [(-h, 0.0), (-h + foot, 0.0), (-h + foot, step), (-h + foot + 0.012, step)]
    for i in range(1, 6):
        a = math.radians(90 * i / 5)
        pts.append((-h + foot + 0.012 + 0.035 * math.sin(a), step + (arch - step) * (1 - math.cos(a))))
    pts.append((-0.04, arch))
    for i in range(1, 6):
        a = math.pi * i / 6
        pts.append((-0.04 * math.cos(a), arch - 0.012 * math.sin(a)))
    pts.append((0.04, arch))
    right_side = [(-x, z) for x, z in reversed(pts)]
    return pts + right_side + [(h, H), (-h, H)]

# side feet sit 2 mm inside the front/back feet: coplanar overlapping faces z-fight in Unity
# and render black in Cycles
prism(mb, foot_profile(2 * PX - 0.01), 'XZ', PY0 + 0.005, PY0 + 0.03, M_GREEN, 0.003, 1)
prism(mb, foot_profile(2 * PX - 0.01), 'XZ', PY1 - 0.03, PY1 - 0.005, M_GREEN, 0.003, 1)
side_prof = [(y + (PY0 + PY1) / 2, z) for y, z in foot_profile(PY1 - PY0 - 0.014)]
prism(mb, side_prof, 'YZ', -PX + 0.007, -PX + 0.03, M_GREEN, 0.003, 1)
prism(mb, side_prof, 'YZ', PX - 0.03, PX - 0.007, M_GREEN, 0.003, 1)
bh, bz = 0.034, 0.064
strip(mb, (-PX + 0.034, PY0 + 0.0045, bz), (1, 0, 0), (0, 0, 1), 2 * PX - 0.068, bh, "alkhan", 7)
strip(mb, (PX - 0.0065, PY0 + 0.034, bz), (0, 1, 0), (0, 0, 1), PY1 - PY0 - 0.068, bh, "alkhan", 7)
strip(mb, (-PX + 0.0065, PY1 - 0.034, bz), (0, -1, 0), (0, 0, 1), PY1 - PY0 - 0.068, bh, "alkhan", 7)
# yellow wool cord along the top edge (front and sides)
cord = [Vector((-PX - 0.002, PY1 - 0.03, 0.108)), Vector((-PX - 0.002, PY0 - 0.002, 0.108)),
        Vector((PX + 0.002, PY0 - 0.002, 0.108)), Vector((PX + 0.002, PY1 - 0.03, 0.108))]
rope(mb, fillet(cord, 0.03, 3), 0.0065, M_YELLOW, segs=6, up=Vector((0, 0, 1)), wobble=0.12)
ob_stand = finish(mb, root)

# ================================================================ Screen (unchanged)
me = bpy.data.meshes.new("Screen")
hw, hh = SX, (SZ1 - SZ0) / 2
me.from_pydata([(-hw, 0, -hh), (hw, 0, -hh), (hw, 0, hh), (-hw, 0, hh)], [], [(0, 1, 2, 3)])
uvl = me.uv_layers.new(name="UVMap")
for li, (u, v) in enumerate([(0, 0), (1, 0), (1, 1), (0, 1)]):
    uvl.data[li].uv = (u, v)
me.materials.append(M_SCREEN)
ob_screen = bpy.data.objects.new("Screen", me)
ob_screen.location = (0, SCREEN_Y, (SZ0 + SZ1) / 2)
coll.objects.link(ob_screen)
ob_screen.parent = root

# ================================================================ TitlePlate (felt drawer band)
mb = MB("TitlePlate", [M_ORANGE, M_YELLOW, M_GREEN, M_RED, M_CREAM, M_ORN])
DY = -0.06
box(mb, (-W2 + 0.006, DY, Z_DRAW0), (W2 - 0.006, FY + 0.004, Z_DRAW1), M_ORANGE, 0.013, 3)
# title field: yellow felt cushion, its face stays at DY - 0.004 like v2 (the TMP text sits there)
box(mb, (-0.235, DY - 0.004, Z_DRAW0 + 0.014), (0.235, DY + 0.003, Z_DRAW1 - 0.014), M_YELLOW, 0.0035, 2)
ep_w, ep_h = 0.09, 0.074
for s in (-1, 1):
    cx = s * 0.292
    zc = (Z_DRAW0 + Z_DRAW1) / 2
    box(mb, (cx - ep_w / 2 - 0.005, DY - 0.005, zc - ep_h / 2 - 0.005),
        (cx + ep_w / 2 + 0.005, DY + 0.003, zc + ep_h / 2 + 0.005), M_GREEN, 0.0035, 2)
    orn_quad(mb, (cx, DY - 0.0055, zc), (0, -1, 0), ep_w, ep_h, "drawer", flipu=(s > 0), crop_w=512 * ep_w / ep_h)
    ball(mb, (cx, DY - 0.014, zc), 0.0115, M_CREAM if s < 0 else M_RED, seg=8, rings=5, squash=(1, 0.85, 1))
ob_title = finish(mb, root)

# ================================================================ ToolShelf
mb = MB("ToolShelf", [M_ORANGE, M_GREEN, M_YELLOW, M_CREAM, M_RED, M_BLUE])
SH_Z = 0.60
box(mb, (-0.275, -0.18, SH_Z - 0.025), (0.275, FY + 0.004, SH_Z), M_ORANGE, 0.0095, 2)
box(mb, (-0.275, -0.181, SH_Z - 0.004), (0.275, -0.167, SH_Z + 0.035), M_GREEN, 0.0065, 2)
# cream wool cord along the front edge of the ledge, felt balls on the ends
rope(mb, [Vector((x, -0.1815, SH_Z - 0.0125)) for x in (-0.262, -0.17, -0.08, 0.0, 0.08, 0.17, 0.262)],
     0.0068, M_CREAM, segs=6, up=Vector((0, 0, 1)), wobble=0.14)
for x, m in ((-0.272, M_RED), (0.272, M_BLUE)):
    ball(mb, (x, -0.181, SH_Z - 0.0125), 0.011, m, seg=7, rings=5)
def bracket_profile():
    pts = [(FY + 0.004, SH_Z - 0.025), (-0.15, SH_Z - 0.025), (-0.15, SH_Z - 0.04), (-0.138, SH_Z - 0.04)]
    for i in range(1, 9):
        t = i / 8
        y = -0.138 + (FY + 0.004 + 0.138) * t
        z = (SH_Z - 0.04) - 0.088 * math.sin(t * math.pi / 2) ** 1.4 + 0.006 * math.sin(t * math.pi * 3)
        pts.append((y, z))
    return pts
for x in (-0.2, 0.2):
    prism(mb, bracket_profile(), 'YZ', x - 0.012, x + 0.012, M_GREEN, 0.004, 1)
# rolled felt pegs with felt-ball caps
tilt = math.radians(12)
pdir = Vector((0, -math.cos(tilt), math.sin(tilt)))
peg_prof = [(0, 0.0175), (0.010, 0.0180), (0.020, 0.0125), (0.045, 0.0112), (0.070, 0.0118), (0.094, 0.0105)]
for x, tag, m in ((-0.13, "L", M_YELLOW), (0.13, "R", M_BLUE)):
    p0 = Vector((x, FY + 0.004, 0.78))
    revolve(mb, p0, pdir, peg_prof, M_ORANGE, 9)
    ball(mb, p0 + pdir * 0.101, 0.0145, m, seg=8, rings=5)
    empties["Mount_Peg_" + tag] = tuple(p0 + pdir * 0.075)
# wool-wrapped hooks (cradle for the long stick): a green rope along the v2 hook centreline
STICK = Vector((0, -0.0765, 0.935))
STICK_R = 0.015
HOOK_W = 0.018                                   # rope diameter = v2 hook width, so the cradle is unchanged
def hook_path(cx):
    yc, zc = STICK.y, STICK.z
    yw = FY - 0.012
    r = abs(yc - yw)
    path = [(yw, zc + 0.05), (yw, zc + 0.02), (yw, zc)]
    for i in range(1, 13):
        a = math.radians(-180 * i / 12)
        path.append((yc + r * math.cos(a), zc + r * math.sin(a)))
    path.append((yc - r - 0.004, zc + 0.012))
    path.append((yc - r - 0.010, zc + 0.022))
    return [Vector((cx, y, z)) for y, z in path]
for cx in (-0.27, 0.27):
    rope(mb, hook_path(cx), HOOK_W / 2, M_GREEN, segs=7, up=Vector((1, 0, 0)), wobble=0.06)
ob_shelf = finish(mb, root)

# ================================================================ empties (same places as v2)
empties["Mount_Shelf_Center"] = (0, (FY - 0.167) / 2, SH_Z)
HOOK_INNER = abs(STICK.y - (FY - 0.012)) - HOOK_W / 2
empties["Mount_Cradle"] = (0.0, STICK.y, STICK.z - HOOK_INNER + STICK_R)
for name in ("Mount_Shelf_Center", "Mount_Peg_L", "Mount_Peg_R", "Mount_Cradle", "Mount_Ring"):
    empty(name, empties[name], root)
info["empties"] = {k: [round(c, 4) for c in v] for k, v in empties.items()}

# ================================================================ UVs
# Felt colours: world-scale box projection, 1 UV unit = 0.15 m (one T_Felt_Fibers tile).
# Ornament / medallion faces keep their explicit atlas UVs.
UV_TILE = float(os.environ.get('STATIONBOARD_UVTILE', '0.15'))
mesh_obs = [ob_frame, ob_cols, ob_corn, ob_stand, ob_title, ob_shelf]
for ob in mesh_obs:
    me = ob.data
    uvl = me.uv_layers.active
    explicit = {i for i, m in enumerate(me.materials) if m.name in EXPLICIT_UV}
    for p in me.polygons:
        if p.material_index in explicit:
            continue
        n = p.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            if ax == 0:
                u, v = (co.y if n.x > 0 else -co.y), co.z
            elif ax == 1:
                u, v = (-co.x if n.y > 0 else co.x), co.z
            else:
                u, v = co.x, (co.y if n.z > 0 else -co.y)
            uvl.data[li].uv = (u / UV_TILE, v / UV_TILE)

# ================================================================ Board_Fuzz: thin shell of loose fibres
# A copy of the felt surfaces pushed out 2.2 mm along the smooth vertex normals. Its colour is the
# wool colour of the part underneath (vertex colour "FeltColor", linear), its alpha is T_Felt_Fuzz,
# strongest where the surface turns away from the viewer -> soft, glowing fuzzy outline like
# needle felt. Transparent, casts no shadow. Ornament/medallion faces are left out.
FUZZ_OFFSET = 0.003
def fuzz_material():
    m = bpy.data.materials.new("M_Felt_Fuzz")
    try:
        m.use_nodes = True
    except Exception:
        pass
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    attr = nt.nodes.new("ShaderNodeAttribute"); attr.attribute_name = "FeltColor"
    msk = _img(nt, "T_Felt_Fuzz.png", noncolor=True, loc=(-900, -100))
    lw = nt.nodes.new("ShaderNodeLayerWeight"); lw.inputs["Blend"].default_value = 0.5
    pw = nt.nodes.new("ShaderNodeMath"); pw.operation = 'POWER'; pw.inputs[1].default_value = 1.2
    ma = nt.nodes.new("ShaderNodeMath"); ma.operation = 'MULTIPLY_ADD'
    ma.inputs[1].default_value = 1.1; ma.inputs[2].default_value = 0.12
    mul = nt.nodes.new("ShaderNodeMath"); mul.operation = 'MULTIPLY'; mul.use_clamp = True
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    _set(bsdf, "Roughness", 1.0); _set(bsdf, "Sheen Weight", 0.5); _set(bsdf, "Sheen Roughness", 0.3)
    _set(bsdf, "Specular IOR Level", 0.1)
    tl = nt.nodes.new("ShaderNodeBsdfTranslucent")                 # back-lit glow of loose fibres
    lit = nt.nodes.new("ShaderNodeMixShader"); lit.inputs[0].default_value = 0.45
    tr = nt.nodes.new("ShaderNodeBsdfTransparent")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(attr.outputs["Color"], tl.inputs["Color"])
    nt.links.new(bsdf.outputs[0], lit.inputs[1])
    nt.links.new(tl.outputs[0], lit.inputs[2])
    nt.links.new(lw.outputs["Facing"], pw.inputs[0])
    nt.links.new(pw.outputs[0], ma.inputs[0])
    nt.links.new(ma.outputs[0], mul.inputs[0])
    nt.links.new(msk.outputs["Color"], mul.inputs[1])
    nt.links.new(mul.outputs[0], mix.inputs[0])
    nt.links.new(tr.outputs[0], mix.inputs[1])
    nt.links.new(lit.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    try:
        m.surface_render_method = 'BLENDED'
    except Exception:
        pass
    m.diffuse_color = (1, 1, 1, 0.3)
    return m

M_FUZZ = fuzz_material()
fverts, ffaces, fuvs, fcols = [], [], [], []
for ob in mesh_obs:
    me = ob.data
    bm = bmesh.new(); bm.from_mesh(me)
    bm.verts.ensure_lookup_table(); bm.verts.index_update()
    bm.normal_update()
    uvl = bm.loops.layers.uv.active
    mats = me.materials
    base = len(fverts)
    for v in bm.verts:
        fverts.append(tuple(v.co + v.normal * FUZZ_OFFSET))
    for f in bm.faces:
        m = mats[f.material_index]
        if m.name in EXPLICIT_UV:
            continue
        c = lin(m["felt_colour"])
        ffaces.append([base + l.vert.index for l in f.loops])
        for l in f.loops:
            fuvs.append(tuple(l[uvl].uv)); fcols.append((*c, 1.0))
    bm.free()
fme = bpy.data.meshes.new("Board_Fuzz")
fme.from_pydata(fverts, [], ffaces)
fuv = fme.uv_layers.new(name="UVMap")
fuv.data.foreach_set("uv", [x for uv in fuvs for x in uv])
fca = fme.color_attributes.new("FeltColor", 'FLOAT_COLOR', 'CORNER')
fca.data.foreach_set("color", [x for c in fcols for x in c])
bm = bmesh.new(); bm.from_mesh(fme)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
bm.to_mesh(fme); bm.free()
fme.materials.append(M_FUZZ)
try:
    fme.shade_smooth()
except Exception:
    pass
ob_fuzz = bpy.data.objects.new("Board_Fuzz", fme)
coll.objects.link(ob_fuzz)
ob_fuzz.parent = root
ob_fuzz.visible_shadow = False
if os.environ.get("STATIONBOARD_FUZZ", "1") == "0":
    ob_fuzz.hide_render = True

# ================================================================ stats
vl = bpy.context.view_layer
vl.update()
tris, ngons = {}, {}
bbmin = Vector((9, 9, 9)); bbmax = Vector((-9, -9, -9))
for ob in mesh_obs + [ob_screen, ob_fuzz]:
    m = ob.data
    m.calc_loop_triangles()
    tris[ob.name] = len(m.loop_triangles)
    ngons[ob.name] = sum(1 for p in m.polygons if len(p.vertices) > 4)
    for v in m.vertices:
        w = ob.matrix_world @ v.co
        bbmin = Vector(map(min, bbmin, w)); bbmax = Vector(map(max, bbmax, w))
info["tris"] = tris
info["tris_total"] = sum(tris.values())
info["tris_board_without_fuzz"] = info["tris_total"] - tris["Board_Fuzz"]
info["ngons"] = ngons
info["bbox_min"] = [round(x, 4) for x in bbmin]
info["bbox_max"] = [round(x, 4) for x in bbmax]
info["dims_m"] = [round(x, 4) for x in (bbmax - bbmin)]
info["screen_normal_world"] = [round(x, 3) for x in ob_screen.matrix_world.to_3x3() @ ob_screen.data.polygons[0].normal]
info["materials"] = sorted(m.name for m in bpy.data.materials if m.users)

# ================================================================ storybook preview scene (not exported)
pv = bpy.data.collections.new("Preview")
scene.collection.children.link(pv)
def add_cam(name, loc, target, lens, fstop=5.6):
    d = bpy.data.cameras.new(name); d.lens = lens
    o = bpy.data.objects.new(name, d); pv.objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    d.dof.use_dof = True
    d.dof.focus_distance = (Vector(target) - Vector(loc)).length
    d.dof.aperture_fstop = fstop
    return o
cam_front = add_cam("Cam_Front", (0, -3.3, 0.88), (0, 0, 0.88), 50, 2.2)
cam_34 = add_cam("Cam_34", (1.25, -2.3, 1.35), (0, -0.05, 0.86), 45, 2.2)
cam_tool = add_cam("Cam_ToolZone", (0.42, -0.95, 0.98), (0, -0.07, 0.76), 38, 2.8)

def add_light(name, kind, energy, color, loc=None, aim=None, direction=None, size=None, angle=None):
    d = bpy.data.lights.new(name, kind); d.energy = energy; d.color = color
    if size is not None: d.size = size
    if angle is not None: d.angle = math.radians(angle)
    o = bpy.data.objects.new(name, d); pv.objects.link(o)
    if loc is not None: o.location = loc
    vec = Vector(direction) if direction is not None else Vector(aim) - Vector(loc)
    o.rotation_euler = vec.to_track_quat('-Z', 'Y').to_euler()
    return o
# low golden sun behind-left: the rim glow; warm soft key from the front-right; cool sky fill
add_light("PreviewSun", 'SUN', 8.5, (1.0, 0.74, 0.45), direction=(-0.55, -0.75, -0.38), angle=6)
add_light("PreviewKey", 'AREA', 170, (1.0, 0.92, 0.82), loc=(1.5, -2.4, 1.9), aim=(0, 0, 0.85), size=2.4)
add_light("PreviewFill", 'AREA', 70, (0.80, 0.90, 1.0), loc=(-2.0, -1.6, 1.2), aim=(0, 0, 0.8), size=2.0)

# mint felt ground
G = 20.0
fme = bpy.data.meshes.new("PreviewGround")
fme.from_pydata([(-G, -G, 0), (G, -G, 0), (G, G, 0), (-G, G, 0)], [], [(0, 1, 2, 3)])
fuv = fme.uv_layers.new(name="UVMap")
for li, (u, v) in enumerate([(0, 0), (1, 0), (1, 1), (0, 1)]):
    fuv.data[li].uv = (u * 2 * G / 0.5, v * 2 * G / 0.5)
fme.materials.append(felt_mat("M_PreviewGround", "#8FCBAA", sheen=0.6))
fl = bpy.data.objects.new("PreviewGround", fme); pv.objects.link(fl)

# world: soft sky light; the camera sees a peach-to-blue storybook gradient
world = bpy.data.worlds.new("PreviewWorld"); scene.world = world
try:
    world.use_nodes = True
except Exception:
    pass
wnt = world.node_tree
wnt.nodes.clear()
wout = wnt.nodes.new("ShaderNodeOutputWorld")
bg_light = wnt.nodes.new("ShaderNodeBackground")
bg_light.inputs[0].default_value = (*lin("#C9DDEA"), 1); bg_light.inputs[1].default_value = 0.55
bg_cam = wnt.nodes.new("ShaderNodeBackground"); bg_cam.inputs[1].default_value = 1.0
tc = wnt.nodes.new("ShaderNodeTexCoord")
sep = wnt.nodes.new("ShaderNodeSeparateXYZ")
ramp = wnt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.55; ramp.color_ramp.elements[0].color = (*lin("#FAD2A2"), 1)
ramp.color_ramp.elements[1].position = 1.0; ramp.color_ramp.elements[1].color = (*lin("#A9D6E6"), 1)
lp = wnt.nodes.new("ShaderNodeLightPath")
mix = wnt.nodes.new("ShaderNodeMixShader")
wnt.links.new(tc.outputs["Window"], sep.inputs[0])
wnt.links.new(sep.outputs["Y"], ramp.inputs[0])
wnt.links.new(ramp.outputs["Color"], bg_cam.inputs[0])
wnt.links.new(lp.outputs["Is Camera Ray"], mix.inputs[0])
wnt.links.new(bg_light.outputs[0], mix.inputs[1])
wnt.links.new(bg_cam.outputs[0], mix.inputs[2])
wnt.links.new(mix.outputs[0], wout.inputs[0])

r = scene.render
r.engine = 'CYCLES'
info["engine"] = r.engine
cy = scene.cycles
cy.samples = int(os.environ.get("STATIONBOARD_SAMPLES", "96"))
cy.use_denoising = True
try:
    if os.environ.get("STATIONBOARD_CPU"):
        raise RuntimeError("CPU requested")
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for dev_type in ('METAL', 'OPTIX', 'CUDA', 'HIP', 'ONEAPI'):
        try:
            prefs.compute_device_type = dev_type
            prefs.get_devices()
            gpus = [d for d in prefs.devices if d.type == dev_type]
            if gpus:
                for d in prefs.devices:
                    d.use = d.type == dev_type
                cy.device = 'GPU'
                info["device"] = dev_type
                break
        except Exception:
            continue
except Exception as e:
    info["warn"].append("gpu: " + str(e))
try:
    scene.view_settings.view_transform = 'AgX'
    for look in ('AgX - Punchy', 'Punchy'):
        try:
            scene.view_settings.look = look
            break
        except Exception:
            pass
except Exception:
    scene.view_settings.view_transform = 'Standard'
info["view"] = [scene.view_settings.view_transform, scene.view_settings.look]
# soft bloom, like the glow in the storybook reference (Blender 5 compositor node group)
try:
    comp = bpy.data.node_groups.new("PreviewComp", "CompositorNodeTree")
    comp.interface.new_socket(name="Image", in_out='OUTPUT', socket_type='NodeSocketColor')
    rl = comp.nodes.new("CompositorNodeRLayers")
    gl = comp.nodes.new("CompositorNodeGlare")
    for v in ('Bloom', 'BLOOM', 'Fog Glow'):
        try:
            gl.inputs["Type"].default_value = v
            break
        except Exception:
            pass
    gl.inputs["Highlights Threshold"].default_value = 0.55
    gl.inputs["Strength"].default_value = 0.4
    gl.inputs["Size"].default_value = 0.7
    go = comp.nodes.new("NodeGroupOutput")
    comp.links.new(rl.outputs["Image"], gl.inputs["Image"])
    comp.links.new(gl.outputs["Image"], go.inputs[0])
    scene.compositing_node_group = comp
    info["bloom"] = gl.inputs["Type"].default_value
except Exception as e:
    info["warn"].append("bloom: " + str(e)[:120])
r.image_settings.file_format = 'PNG'
r.resolution_percentage = 100
scene.camera = cam_34
r.resolution_x, r.resolution_y = 1200, 1500

# ================================================================ save
bpy.ops.wm.save_as_mainfile(filepath=OUT + NAME + ".blend", relative_remap=True)
try:
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile()
except Exception as e:
    info["warn"].append("relpaths: " + str(e))
info["image_paths"] = sorted(im.filepath for im in bpy.data.images if im.filepath)

# ================================================================ export FBX
for o in scene.objects:
    o.select_set(False)
exp = [root] + list(root.children_recursive)
for o in exp:
    o.select_set(True)
vl.objects.active = root
bpy.ops.export_scene.fbx(
    filepath=OUT + NAME + ".fbx", use_selection=True,
    object_types={'EMPTY', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    bake_anim=False, embed_textures=False, path_mode='RELATIVE',
    add_leaf_bones=False, mesh_smooth_type='FACE', use_mesh_modifiers=True, colors_type='LINEAR')
info["exported"] = sorted(o.name for o in exp)

# ================================================================ renders
shots = [("front", cam_front, 1200, 1500), ("34", cam_34, 1200, 1500), ("toolzone", cam_tool, 1500, 1200)]
only = os.environ.get("STATIONBOARD_SHOTS")
if only:
    shots = [s for s in shots if s[0] in only.split(",")]
info["render"] = {}
for tag, cam, rx, ry in shots:
    scene.camera = cam
    r.resolution_x, r.resolution_y = rx, ry
    r.filepath = OUT + "Previews/%s_preview_%s.png" % (NAME, tag)
    try:
        bpy.ops.render.render(write_still=True)
        info["render"][tag] = "ok (%s)" % cy.device
    except Exception as e:
        if cy.device == 'GPU':                      # e.g. Metal out of memory -> retry on the CPU
            cy.device = 'CPU'
            try:
                bpy.ops.render.render(write_still=True)
                info["render"][tag] = "ok (CPU fallback)"
            except Exception as e2:
                info["render"][tag] = "FAILED " + str(e2)[:200]
        else:
            info["render"][tag] = "FAILED " + str(e)[:200]
scene.camera = cam_34
bpy.ops.wm.save_mainfile()

result = info
