"""StationBoard v2: Mongolian painted-furniture style station board.
Writes StationBoard_v2.blend, StationBoard_v2.fbx and Previews/StationBoard_v2_preview_*.png
into the StationBoard folder (the parent of this scripts folder). Needs the textures in
StationBoard/Textures (made by ornament_svg.py + raster_svg.py).

usage: blender -b --factory-startup --python run.py -- build_station_board_v2.py
       (set STATIONBOARD_OUT=/some/dir/ to write somewhere else)
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
OUT = os.environ.get("STATIONBOARD_OUT", ROOT).rstrip("/") + "/"
TEX = os.path.join(ROOT, "Textures") + "/"
os.makedirs(OUT + "Previews", exist_ok=True)
info = {"warn": []}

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

def make_mat(name, color, rough, metal=0.0):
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
    bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    m.diffuse_color = (*color, 1.0)
    m.roughness = rough
    m.metallic = metal
    return m

def add_tex(m, color_png, normal_png=None, normal_strength=1.0):
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(TEX + color_png, check_existing=True)
    t.location = (-500, 250)
    nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    if normal_png:
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(TEX + normal_png, check_existing=True)
        n.image.colorspace_settings.name = 'Non-Color'
        n.location = (-700, -200)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = normal_strength
        nm.location = (-350, -200)
        nt.links.new(n.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])

M_HONEY = make_mat("M_Wood_Honey", lin("#A85E1C"), 0.26)        # varnished, slightly glossy
M_GREEN = make_mat("M_Paint_Green", lin("#1E5E44"), 0.45)       # satin paint
M_YELLOW = make_mat("M_Paint_Yellow", lin("#E0A82E"), 0.45)
M_BRASS = make_mat("M_Brass", (0.70, 0.48, 0.17), 0.30, 1.0)
M_ORN = make_mat("M_Ornament", (1, 1, 1), 0.45)
add_tex(M_ORN, "T_Ornament_Atlas.png", "T_Ornament_Atlas_Normal.png", 0.8)
M_MED = make_mat("M_Medallion", (1, 1, 1), 0.45)
add_tex(M_MED, "T_Medallion_Placeholder.png")
M_SCREEN = make_mat("M_Screen", (0.035, 0.035, 0.035), 0.4)

EXPLICIT_UV = {"M_Ornament", "M_Medallion"}

# ================================================================ atlas UV helpers
ATLAS = 2048.0
REG = {"ugalz": (0, 0, 1024, 1024), "ulzii": (1024, 0, 1024, 1024), "tile": (0, 1024, 512, 512),
       "drawer": (512, 1024, 1024, 512), "column": (1792, 1024, 256, 1024),
       "alkhan": (0, 1536, 1792, 256), "dentil": (0, 1792, 1792, 256)}
INSET = 3.0

def px_uv(x, y):
    return (x / ATLAS, 1.0 - y / ATLAS)

def region_uv_rect(name, crop_w=None, inset=INSET):
    """Returns (u0, v0, u1, v1): left/bottom to right/top, inset to avoid bleeding."""
    x, y, w, h = REG[name]
    if crop_w is not None:
        x += (w - crop_w) / 2; w = crop_w
    u0, v1 = px_uv(x + inset, y + inset)
    u1, v0 = px_uv(x + w - inset, y + h - inset)
    return u0, v0, u1, v1

# ================================================================ bmesh helpers
class MB:
    """Mesh builder: one bmesh + material slot list + uv layer."""
    def __init__(self, name, mats):
        self.name = name
        self.bm = bmesh.new()
        self.uv = self.bm.loops.layers.uv.verify()
        self.mats = mats
    def mi(self, m):
        return self.mats.index(m)

def _cube(mb, m4, mat, bevel=0.0, seg=2, bevel_mat=None):
    bm = mb.bm
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=m4)
    verts = res['verts']
    for f in set(f for v in verts for f in v.link_faces):
        f.material_index = mb.mi(mat)
    if bevel > 0:
        edges = list(set(e for v in verts for e in v.link_edges))
        r = bmesh.ops.bevel(bm, geom=edges, offset=bevel, offset_type='OFFSET', segments=seg,
                            profile=0.5, affect='EDGES', clamp_overlap=True)
        for f in r['faces']:
            f.material_index = mb.mi(bevel_mat or mat)

def box(mb, mn, mx, mat, bevel=0.0, seg=2, bevel_mat=None):
    mn, mx = Vector(mn), Vector(mx)
    s = mx - mn
    _cube(mb, Matrix.Translation((mn + mx) / 2) @ Matrix.Diagonal((s.x, s.y, s.z, 1.0)), mat, bevel, seg, bevel_mat)

def frame_of(axis_n):
    """Orthonormal (right, up) for a face whose outward normal is axis_n."""
    n = Vector(axis_n).normalized()
    up = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((0, 1, 0))
    right = up.cross(n).normalized()
    up = n.cross(right).normalized()
    return right, up

def quad(mb, corners, uvs, mat):
    """corners BL, BR, TR, TL (as seen from the front); uvs matching."""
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
    """Tileable strip (square cells, cell size = height) split in chunks that
    each map at most one copy of the atlas region."""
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

def sphere(mb, c, r, mat, seg=6, rings=4, scale=(1, 1, 1)):
    m4 = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((*scale, 1.0))
    res = bmesh.ops.create_uvsphere(mb.bm, u_segments=seg, v_segments=rings, radius=r, matrix=m4)
    for f in set(f for v in res['verts'] for f in v.link_faces):
        f.material_index = mb.mi(mat)

def revolve(mb, p0, d, prof, mat, segs=10):
    """Lathe profile [(t, r)] along direction d from p0. r == 0 -> pole (fan)."""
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

def torus(mb, c, n, R, r, mat, segR=20, segr=6):
    bm = mb.bm
    N = Vector(n).normalized()
    e1 = N.orthogonal().normalized(); e2 = N.cross(e1)
    grid = []
    for i in range(segR):
        a = 2 * math.pi * i / segR
        rad = math.cos(a) * e1 + math.sin(a) * e2
        P = Vector(c) + rad * R
        grid.append([bm.verts.new(P + r * (math.cos(b) * rad + math.sin(b) * N))
                     for b in (2 * math.pi * j / segr for j in range(segr))])
    mi = mb.mi(mat)
    for i in range(segR):
        A, B = grid[i], grid[(i + 1) % segR]
        for j in range(segr):
            k = (j + 1) % segr
            bm.faces.new((A[j], B[j], B[k], A[k])).material_index = mi

def disc(mb, c, n, r, thick, front_mat, side_mat, uv_center=None, uv_radius=None, segs=24):
    """Coin with a fan-triangulated front face (UV-mapped circle) and plain back."""
    bm = mb.bm
    N = Vector(n).normalized()
    right, up = frame_of(N)
    C = Vector(c)
    fc = bm.verts.new(C)
    bc = bm.verts.new(C - N * thick)
    fr, br = [], []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        off = r * (math.cos(a) * right + math.sin(a) * up)
        fr.append(bm.verts.new(C + off)); br.append(bm.verts.new(C + off - N * thick))
    fmi, smi = mb.mi(front_mat), mb.mi(side_mat)
    for i in range(segs):
        j = (i + 1) % segs
        f = bm.faces.new((fc, fr[i], fr[j])); f.material_index = fmi
        if uv_center is not None:
            for loop in f.loops:
                if loop.vert is fc:
                    loop[mb.uv].uv = uv_center
                else:
                    k = fr.index(loop.vert)
                    a = 2 * math.pi * k / segs
                    loop[mb.uv].uv = (uv_center[0] + uv_radius[0] * math.cos(a), uv_center[1] + uv_radius[1] * math.sin(a))
        bm.faces.new((fr[j], fr[i], br[i], br[j])).material_index = smi
        bm.faces.new((bc, br[j], br[i])).material_index = smi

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

def prism(mb, prof, plane, a0, a1, mat, bevel=0.0, bevel_mat=None, side_mat=None):
    """Extrude a closed 2D profile. plane 'YZ': prof=(y,z), extruded along X from a0..a1.
    plane 'XZ': prof=(x,z), extruded along Y from a0..a1."""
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
    for f in faces[2:]:
        f.material_index = mb.mi(side_mat or mat)
    bmesh.ops.recalc_face_normals(bm, faces=faces)
    if bevel > 0:
        edges = [e for f in caps for e in f.edges]
        r = bmesh.ops.bevel(bm, geom=edges, offset=bevel, offset_type='OFFSET', segments=1,
                            profile=0.5, affect='EDGES', clamp_overlap=True)
        for f in r['faces']:
            f.material_index = mb.mi(bevel_mat or mat)

def sweep(mb, pts, radii, mat, segs=6, side=Vector((0, 1, 0))):
    """Round tube along a polyline lying in the plane perpendicular to `side`."""
    bm = mb.bm
    pts = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        nrm = side.normalized(); b = t.cross(nrm).normalized()
        rings.append([bm.verts.new(p + radii[i] * (math.cos(a) * nrm + math.sin(a) * b))
                      for a in (2 * math.pi * k / segs for k in range(segs))])
    mi = mb.mi(mat)
    for A, B in zip(rings, rings[1:]):
        for k in range(segs):
            l = (k + 1) % segs
            bm.faces.new((A[k], A[l], B[l], B[k])).material_index = mi
    for ring, p in ((rings[0], pts[0]), (rings[-1], pts[-1])):
        c = bm.verts.new(p)
        for k in range(segs):
            bm.faces.new((c, ring[k], ring[(k + 1) % segs])).material_index = mi

def finish(mb, parent, smooth_angle=50):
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

# ================================================================ layout (metres)
FY = -0.03              # front face of the body; front faces -Y
BY = 0.07               # back face of the body
W2 = 0.36               # body half width (0.72)
SX, SZ0, SZ1 = 0.30, 1.18, 1.52          # screen (unchanged from v1)
SCREEN_Y = -0.04
Z_PLINTH = 0.14
Z_BEAD0, Z_BEAD1 = 1.015, 1.05
Z_DRAW0, Z_DRAW1 = 1.05, 1.15
Z_LEDGE = 1.165
Z_CORN0, Z_CORN1 = 1.575, 1.605
NICHE_X = 0.338
COL_X, COL_Y, COL_R = 0.345, -0.10, 0.016

root = empty("StationBoard", (0, 0, 0), None, size=0.25, kind='PLAIN_AXES')
empties = {}

# ================================================================ Board_Frame
mb = MB("Board_Frame", [M_HONEY, M_GREEN, M_YELLOW, M_BRASS, M_ORN, M_MED])
# body
box(mb, (-W2, FY, Z_PLINTH), (W2, BY, Z_CORN0), M_HONEY, 0.004, 2)
# niche: golden back, honey side walls
box(mb, (-NICHE_X, FY - 0.004, Z_LEDGE), (NICHE_X, FY + 0.001, Z_CORN0), M_YELLOW)
for s in (-1, 1):
    x0, x1 = sorted((s * NICHE_X, s * W2))
    box(mb, (x0, -0.09, Z_LEDGE), (x1, FY + 0.001, Z_CORN0), M_HONEY, 0.003, 2)
# niche floor ledge
box(mb, (-0.37, -0.125, Z_DRAW1), (0.37, FY + 0.001, Z_LEDGE), M_HONEY, 0.004, 2)
# screen frame: green with yellow bevelled edges, screen sits 1 cm behind its face
FR = 0.02; YF0, YF1 = FY - 0.004, SCREEN_Y - 0.01
for mn, mx in (((-SX - FR, YF1, SZ1), (SX + FR, YF0, SZ1 + FR)),
               ((-SX - FR, YF1, Z_LEDGE), (SX + FR, YF0, SZ0)),
               ((-SX - FR, YF1, Z_LEDGE), (-SX, YF0, SZ1 + FR)),
               ((SX, YF1, Z_LEDGE), (SX + FR, YF0, SZ1 + FR))):
    box(mb, mn, mx, M_GREEN, 0.003, 1, M_YELLOW)

# --- bead row (dentil backing + brass beads)
box(mb, (-W2, FY - 0.01, Z_BEAD0), (W2, FY + 0.001, Z_BEAD1), M_GREEN, 0.002, 1, M_YELLOW)
bead_h = Z_BEAD1 - Z_BEAD0
cell = bead_h * (179.2 / 256.0)                 # dentil texture: 10 cells over 1792 px
strip(mb, (-W2, FY - 0.0105, Z_BEAD0), (1, 0, 0), (0, 0, 1), 2 * W2, bead_h, "dentil", 1792 / 256.0)
# cells_in_region for strip() is measured in "height units": 1792/256 = 7 heights per region
n_beads = int(round(2 * W2 / cell))
bead_z = Z_BEAD1 - bead_h * (45 / 256.0)
for i in range(n_beads):
    x = -W2 + cell * (i + 0.5)
    if abs(x) < W2 - 0.006:
        sphere(mb, (x, FY - 0.0105, bead_z), 0.0068, M_BRASS, seg=6, rings=4, scale=(1, 0.8, 1))

# --- framed panels on the lower body
def framed_panel(x_half, z0, z1, fw, tiles=True, bottom_tiles=True):
    yfr0, yfr1 = FY - 0.007, FY + 0.001
    box(mb, (-x_half, yfr0, z1 - fw), (x_half, yfr1, z1), M_YELLOW, 0.002, 1)
    box(mb, (-x_half, yfr0, z0), (x_half, yfr1, z0 + fw), M_YELLOW, 0.002, 1)
    box(mb, (-x_half, yfr0, z0), (-x_half + fw, yfr1, z1), M_YELLOW, 0.002, 1)
    box(mb, (x_half - fw, yfr0, z0), (x_half, yfr1, z1), M_YELLOW, 0.002, 1)
    box(mb, (-x_half + fw, FY - 0.003, z0 + fw), (x_half - fw, FY + 0.001, z1 - fw), M_GREEN)
    if tiles:
        ts = fw + 0.012
        for x in (-x_half + fw / 2, x_half - fw / 2):
            for z in ((z0 + fw / 2, z1 - fw / 2) if bottom_tiles else (z1 - fw / 2,)):
                box(mb, (x - ts / 2, FY - 0.010, z - ts / 2), (x + ts / 2, FY - 0.005, z + ts / 2), M_YELLOW, 0.0015, 1)
                orn_quad(mb, (x, FY - 0.0103, z), (0, -1, 0), ts - 0.004, ts - 0.004, "tile")
    return (-x_half + fw, z0 + fw, x_half - fw, z1 - fw)

# lower decorative panel: ugalz corners + medallion
LP = framed_panel(0.31, 0.17, 0.445, 0.03)
fx0, fz0, fx1, fz1 = LP
cs = (fz1 - fz0) / 2 - 0.002                   # corner scroll square size
yq = FY - 0.0035
for sx_, flipu in ((-1, False), (1, True)):
    for top, flipv in ((True, False), (False, True)):
        cx = (fx0 + cs / 2) if sx_ < 0 else (fx1 - cs / 2)
        cz = (fz1 - cs / 2) if top else (fz0 + cs / 2)
        orn_quad(mb, (cx, yq, cz), (0, -1, 0), cs, cs, "ugalz", flipu=flipu, flipv=flipv)
med_c = Vector((0, FY - 0.004, (fz0 + fz1) / 2))
med_r = 0.078
disc(mb, med_c, (0, -1, 0), med_r, 0.003, M_MED, M_GREEN, uv_center=(0.5, 0.5), uv_radius=(0.5, 0.5), segs=28)
torus(mb, med_c + Vector((0, -0.001, 0)), (0, -1, 0), med_r + 0.004, 0.0065, M_BRASS, 28, 6)

# upper tool-zone backboard: plain green field, yellow frame, tiles on the top corners only
framed_panel(0.31, 0.475, 0.995, 0.025, bottom_tiles=False)

# brass studs at body corners and joints
for x in (-W2 + 0.013, W2 - 0.013):
    for z in (Z_PLINTH + 0.02, 0.46, 1.003, Z_LEDGE + 0.02, Z_CORN0 - 0.02):
        if z > Z_LEDGE:
            continue
        sphere(mb, (x, FY, z), 0.0075, M_BRASS, seg=8, rings=4, scale=(1, 0.55, 1))

# side medallion with ring handle (+X side)
SM_C = Vector((W2, 0.02, 0.80))
disc(mb, SM_C + Vector((0.008, 0, 0)), (1, 0, 0), 0.044, 0.008, M_ORN, M_BRASS,
     uv_center=px_uv(1024 + 512, 512), uv_radius=(470 / ATLAS, 470 / ATLAS), segs=24)
torus(mb, SM_C + Vector((0.008, 0, 0)), (1, 0, 0), 0.046, 0.0055, M_BRASS, 24, 6)
revolve(mb, SM_C + Vector((0.007, 0, 0)), (1, 0, 0),
        [(0, 0.011), (0.006, 0.011), (0.010, 0.007), (0.016, 0.006), (0.019, 0.0)], M_BRASS, 10)
pivot = SM_C + Vector((0.026, 0, 0))
th = math.radians(25)
Zr = Vector((-math.sin(th), 0, math.cos(th)))            # ring "up"; bottom swings out (+X)
ringN = Zr.cross(Vector((0, 1, 0))).normalized()
RR, rr = 0.026, 0.0045
ring_c = pivot - Zr * (RR - 0.004)
torus(mb, ring_c, ringN, RR, rr, M_BRASS, 18, 6)
empties["Mount_Ring"] = tuple(ring_c - Zr * RR)

ob_frame = finish(mb, root)

# ================================================================ Board_Columns
mb = MB("Board_Columns", [M_ORN, M_BRASS])
cz0, cz1 = Z_LEDGE + 0.012, Z_CORN0 - 0.012
u0, v0, u1, v1 = region_uv_rect("column")
SEG = 12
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
        # u wraps once around the column
        ua = u0 + (u1 - u0) * (i / SEG); ub = u0 + (u1 - u0) * ((i + 1) / SEG)
        for loop, uv in zip(f.loops, ((ua, v0), (ub, v0), (ub, v1), (ua, v1))):
            loop[mb.uv].uv = uv
    base = [(0, 0.024), (0.006, 0.024), (0.009, 0.020), (0.014, 0.0185), (0.016, 0.0)]
    revolve(mb, (cx, COL_Y, Z_LEDGE), (0, 0, 1), base, M_BRASS, 12)
    revolve(mb, (cx, COL_Y, Z_CORN0), (0, 0, -1), base, M_BRASS, 12)
ob_cols = finish(mb, root, smooth_angle=60)

# ================================================================ Board_Cornice
mb = MB("Board_Cornice", [M_GREEN, M_YELLOW, M_BRASS, M_ORN])
CX = 0.37
box(mb, (-CX, -0.13, Z_CORN0), (CX, BY + 0.005, Z_CORN1), M_GREEN, 0.003, 1, M_YELLOW)
fas_h = Z_CORN1 - Z_CORN0 - 0.006
strip(mb, (-CX + 0.004, -0.1305, Z_CORN0 + 0.003), (1, 0, 0), (0, 0, 1), 2 * (CX - 0.004), fas_h, "alkhan", 7)
# sloped roof
prism(mb, [(-0.13, Z_CORN1), (BY + 0.005, Z_CORN1), (BY + 0.005, 1.645), (-0.13, 1.618)], 'YZ',
      -0.355, 0.355, M_GREEN, 0.003, M_YELLOW)
# yellow eave with upturned curled ends
EZ, EY = 1.612, -0.134
def curl(sign):
    pts = []
    c = (0.35, EZ + 0.03)
    n = 22
    for i in range(n + 1):
        t = i / n
        a = math.radians(-90 + 270 * t)
        r = 0.03 + (0.011 - 0.03) * t
        pts.append((sign * (c[0] + r * math.cos(a)), EY, c[1] + r * math.sin(a)))
    return pts
right = curl(1)
left = [p for p in reversed(curl(-1))]
path = left + [(0.0, EY, EZ)] + right
n = len(path)
radii = []
for i in range(n):
    d = min(i, n - 1 - i) / 22.0
    radii.append(0.0055 + 0.0045 * min(d, 1.0))
sweep(mb, path, radii, M_YELLOW, segs=6)
# crest: ulzii medallion with brass rim on a small brass base
CR_C = Vector((0, -0.112, 1.657))
CR_R = 0.033
revolve(mb, (0, -0.112, 1.618), (0, 0, 1), [(0, 0.0), (0, 0.016), (0.006, 0.013), (0.010, 0.0)], M_BRASS, 10)
disc(mb, CR_C, (0, -1, 0), CR_R, 0.01, M_ORN, M_BRASS,
     uv_center=px_uv(1024 + 512, 512), uv_radius=(470 / ATLAS, 470 / ATLAS), segs=24)
torus(mb, CR_C + Vector((0, -0.001, 0)), (0, -1, 0), CR_R + 0.002, 0.005, M_BRASS, 24, 6)
sphere(mb, (0, -0.107, CR_C.z + CR_R + 0.006), 0.005, M_BRASS, seg=8, rings=4)
ob_corn = finish(mb, root)

# ================================================================ Board_Stand (green plinth)
mb = MB("Board_Stand", [M_GREEN, M_YELLOW, M_ORN])
PX, PY0, PY1 = 0.38, -0.19, 0.16
box(mb, (-PX, PY0, 0.11), (PX, PY1, Z_PLINTH), M_GREEN, 0.004, 1, M_YELLOW)   # top moulding

def foot_profile(L, H=0.11, foot=0.075, step=0.018, arch=0.05):
    h = L / 2
    pts = [(-h, 0.0), (-h + foot, 0.0), (-h + foot, step), (-h + foot + 0.012, step)]
    # scalloped quarter curve rising to the arch line
    for i in range(1, 7):
        a = math.radians(90 * i / 6)
        pts.append((-h + foot + 0.012 + 0.035 * math.sin(a), step + (arch - step) * (1 - math.cos(a))))
    # small central dip (scallop) in the arch line
    pts.append((-0.04, arch))
    for i in range(1, 8):
        a = math.pi * i / 8
        pts.append((-0.04 * math.cos(a), arch - 0.012 * math.sin(a)))
    pts.append((0.04, arch))
    right_side = [(-x, z) for x, z in reversed(pts)]
    return pts + right_side + [(h, H), (-h, H)]

prism(mb, foot_profile(2 * PX - 0.01), 'XZ', PY0 + 0.005, PY0 + 0.028, M_GREEN, 0.003, M_YELLOW)
prism(mb, foot_profile(2 * PX - 0.01), 'XZ', PY1 - 0.028, PY1 - 0.005, M_GREEN, 0.003, M_YELLOW)
side_prof = foot_profile(PY1 - PY0 - 0.01)
side_prof = [(y + (PY0 + PY1) / 2, z) for y, z in side_prof]
prism(mb, side_prof, 'YZ', -PX + 0.005, -PX + 0.028, M_GREEN, 0.003, M_YELLOW)
prism(mb, side_prof, 'YZ', PX - 0.028, PX - 0.005, M_GREEN, 0.003, M_YELLOW)
# alkhan khee band on the front and both sides
bh, bz = 0.036, 0.064
strip(mb, (-PX + 0.03, PY0 + 0.0045, bz), (1, 0, 0), (0, 0, 1), 2 * PX - 0.06, bh, "alkhan", 7)
strip(mb, (PX - 0.0045, PY0 + 0.03, bz), (0, 1, 0), (0, 0, 1), PY1 - PY0 - 0.06, bh, "alkhan", 7)
strip(mb, (-PX + 0.0045, PY1 - 0.03, bz), (0, -1, 0), (0, 0, 1), PY1 - PY0 - 0.06, bh, "alkhan", 7)
ob_stand = finish(mb, root)

# ================================================================ Screen (unchanged from v1)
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

# ================================================================ TitlePlate (drawer band)
mb = MB("TitlePlate", [M_HONEY, M_YELLOW, M_GREEN, M_BRASS, M_ORN])
DY = -0.06
box(mb, (-W2, DY, Z_DRAW0), (W2, FY + 0.001, Z_DRAW1), M_HONEY, 0.003, 2)
# centre field for the title text (yellow, green bevelled edge)
box(mb, (-0.235, DY - 0.004, Z_DRAW0 + 0.014), (0.235, DY + 0.001, Z_DRAW1 - 0.014), M_YELLOW, 0.002, 1, M_GREEN)
# red ornament end panels with brass knobs
ep_w, ep_h = 0.095, 0.074
for s in (-1, 1):
    cx = s * 0.2975
    box(mb, (cx - ep_w / 2 - 0.004, DY - 0.003, (Z_DRAW0 + Z_DRAW1) / 2 - ep_h / 2 - 0.004),
        (cx + ep_w / 2 + 0.004, DY + 0.001, (Z_DRAW0 + Z_DRAW1) / 2 + ep_h / 2 + 0.004), M_GREEN, 0.0015, 1, M_YELLOW)
    orn_quad(mb, (cx, DY - 0.0033, (Z_DRAW0 + Z_DRAW1) / 2), (0, -1, 0), ep_w, ep_h, "drawer",
             flipu=(s > 0), crop_w=512 * ep_w / ep_h)
    revolve(mb, (cx, DY - 0.003, (Z_DRAW0 + Z_DRAW1) / 2), (0, -1, 0),
            [(0, 0.0125), (0.003, 0.0125), (0.005, 0.006), (0.009, 0.0055), (0.013, 0.0095),
             (0.018, 0.0095), (0.021, 0.006), (0.022, 0.0)], M_BRASS, 10)
ob_title = finish(mb, root)

# ================================================================ ToolShelf
mb = MB("ToolShelf", [M_HONEY, M_GREEN, M_YELLOW, M_BRASS])
SH_Z = 0.60
box(mb, (-0.275, -0.18, SH_Z - 0.025), (0.275, FY + 0.001, SH_Z), M_HONEY, 0.004, 2)          # ledge
box(mb, (-0.275, -0.18, SH_Z - 0.002), (0.275, -0.167, SH_Z + 0.035), M_GREEN, 0.003, 1, M_YELLOW)  # lip
# beaded front edge
nb = 22
for i in range(nb):
    x = -0.275 + 0.55 * (i + 0.5) / nb
    sphere(mb, (x, -0.181, SH_Z - 0.0125), 0.0075, M_BRASS, seg=6, rings=4, scale=(1, 0.75, 1))
# shaped brackets (cabinet-foot profile), green with yellow edges
def bracket_profile():
    pts = [(FY + 0.001, SH_Z - 0.025), (-0.15, SH_Z - 0.025), (-0.15, SH_Z - 0.04), (-0.138, SH_Z - 0.04)]
    for i in range(1, 13):
        t = i / 12
        y = -0.138 + (FY + 0.001 + 0.138) * t
        z = (SH_Z - 0.04) - 0.088 * math.sin(t * math.pi / 2) ** 1.4 + 0.006 * math.sin(t * math.pi * 3)
        pts.append((y, z))
    return pts
for x in (-0.2, 0.2):
    prism(mb, bracket_profile(), 'YZ', x - 0.011, x + 0.011, M_GREEN, 0.0025, M_YELLOW)
# turned pegs with brass caps
tilt = math.radians(12)
pdir = Vector((0, -math.cos(tilt), math.sin(tilt)))
peg_prof = [(0, 0.017), (0.012, 0.017), (0.015, 0.011), (0.035, 0.0095), (0.05, 0.0125),
            (0.064, 0.0095), (0.092, 0.009)]
cap_prof = [(0.088, 0.0), (0.088, 0.0125), (0.096, 0.0145), (0.104, 0.011), (0.110, 0.0)]
for x, tag in ((-0.13, "L"), (0.13, "R")):
    p0 = Vector((x, FY + 0.004, 0.78))
    revolve(mb, p0, pdir, peg_prof, M_HONEY, 10)
    revolve(mb, p0, pdir, cap_prof, M_BRASS, 10)
    empties["Mount_Peg_" + tag] = tuple(p0 + pdir * 0.075)
# carved hooks (cradle for the long stick), green with yellow edges
STICK = Vector((0, -0.0765, 0.935))      # hook arc centre
STICK_R = 0.015                          # assumed stick radius (same as v1)
def hook_outline():
    yc, zc = STICK.y, STICK.z
    yw = FY - 0.012                                   # centreline next to the wall
    r = yc - yw
    r = abs(r)
    path = [(yw, zc + 0.055), (yw, zc + 0.02), (yw, zc)]
    for i in range(1, 19):
        a = math.radians(-180 * i / 18)               # from wall side, down, to the front
        path.append((yc + r * math.cos(a), zc + r * math.sin(a)))
    path.append((yc - r - 0.004, zc + 0.012))
    path.append((yc - r - 0.012, zc + 0.026))         # flared tip
    widths = [0.018] * (len(path) - 2) + [0.014, 0.011]
    return ribbon2d(path, widths)
for cx in (-0.27, 0.27):
    prism(mb, hook_outline(), 'YZ', cx - 0.014, cx + 0.014, M_GREEN, 0.0025, M_YELLOW)
ob_shelf = finish(mb, root)

# ================================================================ empties
empties["Mount_Shelf_Center"] = (0, (FY - 0.167) / 2, SH_Z)
HOOK_INNER = abs(STICK.y - (FY - 0.012)) - 0.009
empties["Mount_Cradle"] = (0.0, STICK.y, STICK.z - HOOK_INNER + STICK_R)   # stick resting in the hooks
for name in ("Mount_Shelf_Center", "Mount_Peg_L", "Mount_Peg_R", "Mount_Cradle", "Mount_Ring"):
    empty(name, empties[name], root)
info["empties"] = {k: [round(c, 4) for c in v] for k, v in empties.items()}

# ================================================================ UVs (smart project, except explicit ornament UVs)
vl = bpy.context.view_layer
vl.update()
mesh_obs = [ob_frame, ob_cols, ob_corn, ob_stand, ob_title, ob_shelf]
for ob in mesh_obs:
    for o in scene.objects:
        o.select_set(False)
    vl.objects.active = ob
    ob.select_set(True)
    explicit = {i for i, m in enumerate(ob.data.materials) if m.name in EXPLICIT_UV}
    for p in ob.data.polygons:
        p.select = p.material_index not in explicit
    try:
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
        bpy.ops.object.mode_set(mode='OBJECT')
    except Exception as e:
        try:
            bpy.ops.object.mode_set(mode='OBJECT')
        except Exception:
            pass
        info["warn"].append("uv %s: %s" % (ob.name, e))

# ================================================================ stats
tris, ngons = {}, {}
bbmin = Vector((9, 9, 9)); bbmax = Vector((-9, -9, -9))
for ob in mesh_obs + [ob_screen]:
    m = ob.data
    m.calc_loop_triangles()
    tris[ob.name] = len(m.loop_triangles)
    ngons[ob.name] = sum(1 for p in m.polygons if len(p.vertices) > 4)
    for v in m.vertices:
        w = ob.matrix_world @ v.co
        bbmin = Vector(map(min, bbmin, w)); bbmax = Vector(map(max, bbmax, w))
info["tris"] = tris
info["tris_total"] = sum(tris.values())
info["ngons"] = ngons
info["bbox_min"] = [round(x, 4) for x in bbmin]
info["bbox_max"] = [round(x, 4) for x in bbmax]
info["dims_m"] = [round(x, 4) for x in (bbmax - bbmin)]
info["screen_normal_world"] = [round(x, 3) for x in ob_screen.matrix_world.to_3x3() @ ob_screen.data.polygons[0].normal]
info["screen_loc"] = [round(x, 4) for x in ob_screen.location]

# ================================================================ preview scene (not exported)
pv = bpy.data.collections.new("Preview")
scene.collection.children.link(pv)
def add_cam(name, loc, target, lens):
    d = bpy.data.cameras.new(name); d.lens = lens
    o = bpy.data.objects.new(name, d); pv.objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o
cam_front = add_cam("Cam_Front", (0, -3.3, 0.88), (0, 0, 0.88), 50)
cam_34 = add_cam("Cam_34", (1.25, -2.3, 1.35), (0, -0.05, 0.86), 45)        # same as v1 preview
cam_tool = add_cam("Cam_ToolZone", (0.42, -0.95, 0.98), (0, -0.07, 0.76), 38)
sun_d = bpy.data.lights.new("PreviewSun", 'SUN'); sun_d.energy = 2.6; sun_d.angle = math.radians(10)
sun = bpy.data.objects.new("PreviewSun", sun_d); pv.objects.link(sun)
sun.rotation_euler = (math.radians(52), 0, math.radians(-32))
fill_d = bpy.data.lights.new("PreviewFill", 'AREA'); fill_d.energy = 90; fill_d.size = 1.5
fill = bpy.data.objects.new("PreviewFill", fill_d); pv.objects.link(fill)
fill.location = (-1.6, -1.8, 1.5)
fill.rotation_euler = (Vector((0, 0, 0.9)) - fill.location).to_track_quat('-Z', 'Y').to_euler()
fme = bpy.data.meshes.new("PreviewFloor")
fme.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)])
fme.materials.append(make_mat("M_PreviewFloor", lin("#9C8B78"), 0.8))
fl = bpy.data.objects.new("PreviewFloor", fme); pv.objects.link(fl)
world = bpy.data.worlds.new("PreviewWorld"); scene.world = world
try:
    world.use_nodes = True
except Exception:
    pass
bg = world.node_tree.nodes.get("Background")
if bg:
    bg.inputs[0].default_value = (*lin("#C9C4BC"), 1); bg.inputs[1].default_value = 0.55
r = scene.render
for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT', 'CYCLES'):
    try:
        r.engine = e; info["engine"] = e; break
    except Exception:
        pass
if r.engine == 'CYCLES':
    scene.cycles.samples = 64
try:
    scene.view_settings.view_transform = 'Standard'
except Exception:
    pass
r.image_settings.file_format = 'PNG'
r.resolution_percentage = 100
scene.camera = cam_34
r.resolution_x, r.resolution_y = 1200, 1500

# ================================================================ save v2
bpy.ops.wm.save_as_mainfile(filepath=OUT + "StationBoard_v2.blend", relative_remap=True)
try:
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_mainfile()
except Exception as e:
    info["warn"].append("relpaths: " + str(e))
info["image_paths"] = [im.filepath for im in bpy.data.images]

# ================================================================ export FBX
for o in scene.objects:
    o.select_set(False)
exp = [root] + list(root.children_recursive)
for o in exp:
    o.select_set(True)
vl.objects.active = root
bpy.ops.export_scene.fbx(
    filepath=OUT + "StationBoard_v2.fbx", use_selection=True,
    object_types={'EMPTY', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    bake_anim=False, embed_textures=False, path_mode='RELATIVE',
    add_leaf_bones=False, mesh_smooth_type='FACE', use_mesh_modifiers=True)
info["exported"] = sorted(o.name for o in exp)

# ================================================================ renders
shots = [("front", cam_front, 1200, 1500), ("34", cam_34, 1200, 1500), ("toolzone", cam_tool, 1500, 1200)]
info["render"] = {}
for tag, cam, rx, ry in shots:
    scene.camera = cam
    r.resolution_x, r.resolution_y = rx, ry
    r.filepath = OUT + "Previews/StationBoard_v2_preview_%s.png" % tag
    try:
        bpy.ops.render.render(write_still=True)
        info["render"][tag] = "ok"
    except Exception as e:
        info["render"][tag] = "FAILED " + str(e)
scene.camera = cam_34
bpy.ops.wm.save_mainfile()

result = info
