"""StationBoard v1: plain painted X-banner board (superseded by v2, kept for reference).
Writes v1/StationBoard.blend, v1/StationBoard.fbx and v1/StationBoard_preview.png.

usage: blender -b --factory-startup --python run.py -- build_station_board_v1.py
       (set STATIONBOARD_OUT=/some/dir/ to write somewhere else)
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.environ.get("STATIONBOARD_OUT", os.path.join(os.path.dirname(HERE), "v1"))
OUT = OUT.rstrip("/") + "/"
os.makedirs(OUT, exist_ok=True)
info = {}

# ---------------------------------------------------------------- clean file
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

# ---------------------------------------------------------------- materials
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

M_PAINT = make_mat("M_Wood_Painted", (0.62, 0.11, 0.035), 0.55)
M_PLAIN = make_mat("M_Wood_Plain", (0.40, 0.25, 0.13), 0.7)
M_ORN = make_mat("M_Ornament", (0.85, 0.56, 0.14), 0.35, 0.8)
M_SCREEN = make_mat("M_Screen", (0.035, 0.035, 0.035), 0.4)

# ---------------------------------------------------------------- bmesh helpers
def _cube(bm, m4, mat, bevel, seg):
    res = bmesh.ops.create_cube(bm, size=1.0, matrix=m4)
    verts = res['verts']
    for f in set(f for v in verts for f in v.link_faces):
        f.material_index = mat
    if bevel > 0:
        edges = list(set(e for v in verts for e in v.link_edges))
        r = bmesh.ops.bevel(bm, geom=edges, offset=bevel, offset_type='OFFSET',
                            segments=seg, profile=0.5, affect='EDGES', clamp_overlap=True)
        for f in r['faces']:
            f.material_index = mat

def box(bm, mn, mx, mat=0, bevel=0.0, seg=2):
    mn, mx = Vector(mn), Vector(mx)
    s = mx - mn
    m4 = Matrix.Translation((mn + mx) / 2) @ Matrix.Diagonal((s.x, s.y, s.z, 1.0))
    _cube(bm, m4, mat, bevel, seg)

def beam(bm, p0, p1, w, d, mat=0, bevel=0.0, seg=2):
    p0, p1 = Vector(p0), Vector(p1)
    dv = p1 - p0
    rot = dv.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    m4 = Matrix.Translation((p0 + p1) / 2) @ rot @ Matrix.Diagonal((w, d, dv.length, 1.0))
    _cube(bm, m4, mat, bevel, seg)

def cyl(bm, p0, p1, r, mat=0, seg=12):
    p0, p1 = Vector(p0), Vector(p1)
    dv = p1 - p0
    rot = dv.normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    m4 = Matrix.Translation((p0 + p1) / 2) @ rot
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=True, segments=seg,
                                radius1=r, radius2=r, depth=dv.length, matrix=m4)
    for f in set(f for v in res['verts'] for f in v.link_faces):
        f.material_index = mat

def finish(name, bm, mats, parent, smooth=True, post=None):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if post:
        post(bm)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    if smooth:
        try:
            me.shade_smooth()
            me.set_sharp_from_angle(angle=math.radians(50))
        except Exception as e:
            info.setdefault("warn", []).append("smooth:" + str(e))
    ob = bpy.data.objects.new(name, me)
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

# ---------------------------------------------------------------- layout constants
FY = -0.03            # panel front plane (front faces -Y)
YB = -0.029           # back of applied pieces (sunk 1 mm into panel)
W2 = 0.36             # half panel width  -> 0.72 m
Z0, Z1 = 0.035, 1.70  # panel bottom / top
SX, SZ0, SZ1 = 0.30, 1.18, 1.52   # screen half width, bottom, top (0.60 x 0.34, centre 1.35)
FR = 0.025            # screen frame width

root = empty("StationBoard", (0, 0, 0), None, size=0.25, kind='PLAIN_AXES')

# ---------------------------------------------------------------- Board_Frame
PAINT, PLAIN, ORN = 0, 1, 2
bm = bmesh.new()
# panel
box(bm, (-W2, FY, Z0), (W2, 0.0, Z1), PAINT, 0.006, 2)
# raised outer border (gold)
YO = FY - 0.012
box(bm, (-W2, YO, Z1 - 0.03), (W2, YB, Z1), ORN, 0.003, 1)
box(bm, (-W2, YO, Z0), (W2, YB, Z0 + 0.03), ORN, 0.003, 1)
box(bm, (-W2, YO, Z0), (-W2 + 0.03, YB, Z1), ORN, 0.003, 1)
box(bm, (W2 - 0.03, YO, Z0), (W2, YB, Z1), ORN, 0.003, 1)
# carved screen frame (2 cm proud, screen sits 1 cm behind its face)
YF = FY - 0.02
box(bm, (-SX - FR, YF, SZ1), (SX + FR, YB, SZ1 + FR), PAINT, 0.004, 2)
box(bm, (-SX - FR, YF, SZ0 - FR), (SX + FR, YB, SZ0), PAINT, 0.004, 2)
box(bm, (-SX - FR, YF, SZ0 - FR), (-SX, YB, SZ1 + FR), PAINT, 0.004, 2)
box(bm, (SX, YF, SZ0 - FR), (SX + FR, YB, SZ1 + FR), PAINT, 0.004, 2)
# gold bead line on the frame face
c = FR / 2
bt = 0.003
YBd0, YBd1 = YF - 0.0025, YF + 0.001
box(bm, (-SX - c - bt, YBd0, SZ1 + c - bt), (SX + c + bt, YBd1, SZ1 + c + bt), ORN)
box(bm, (-SX - c - bt, YBd0, SZ0 - c - bt), (SX + c + bt, YBd1, SZ0 - c + bt), ORN)
box(bm, (-SX - c - bt, YBd0, SZ0 - c - bt), (-SX - c + bt, YBd1, SZ1 + c + bt), ORN)
box(bm, (SX + c - bt, YBd0, SZ0 - c - bt), (SX + c + bt, YBd1, SZ1 + c + bt), ORN)

def meander(z0, z1, x0, x1, n=8, t=0.01, depth=0.008, gap=0.012):
    yf = FY - depth
    box(bm, (x0, yf, z0), (x1, YB, z0 + t), ORN)
    box(bm, (x0, yf, z1 - t), (x1, YB, z1), ORN)
    box(bm, (x0, yf, z0), (x0 + t, YB, z1), ORN)
    box(bm, (x1 - t, yf, z0), (x1, YB, z1), ORN)
    step = (x1 - x0 - 2 * t) / n
    cross = 0.6 * step
    for i in range(n):
        cx = x0 + t + step * (i + 0.5)
        if i % 2 == 0:   # hammer standing up from the bottom rail
            top = z1 - t - gap
            box(bm, (cx - t / 2, yf, z0 + t), (cx + t / 2, YB, top), ORN)
            box(bm, (cx - cross / 2, yf, top - t), (cx + cross / 2, YB, top), ORN)
        else:            # hammer hanging from the top rail
            bot = z0 + t + gap
            box(bm, (cx - t / 2, yf, bot), (cx + t / 2, YB, z1 - t), ORN)
            box(bm, (cx - cross / 2, yf, bot), (cx + cross / 2, YB, bot + t), ORN)

meander(1.565, 1.655, -0.29, 0.29)
meander(0.10, 0.19, -0.29, 0.29)

def diamond(cz, h, w=0.012, depth=0.008):
    yc = FY - depth / 2 + 0.0005
    pts = [(0, cz + h), (h, cz), (0, cz - h), (-h, cz)]
    for i in range(4):
        a, b = pts[i], pts[(i + 1) % 4]
        av, bv = Vector((a[0], 0, a[1])), Vector((b[0], 0, b[1]))
        dv = (bv - av).normalized() * (w / 2)
        p0, p1 = av - dv, bv + dv
        beam(bm, (p0.x, yc, p0.z), (p1.x, yc, p1.z), w, depth + 0.001, ORN)

diamond(0.34, 0.11)
diamond(0.34, 0.055)
box(bm, (-0.012, FY - 0.008, 0.328), (0.012, YB, 0.352), ORN)

def frame_post(bm):
    # plain wood on the back face of the panel
    for f in bm.faces:
        if f.normal.y > 0.9 and f.calc_center_median().y > -0.005:
            f.material_index = PLAIN

ob_frame = finish("Board_Frame", bm, [M_PAINT, M_PLAIN, M_ORN], root, post=frame_post)

# ---------------------------------------------------------------- Board_Stand (plain wood, X-banner legs)
bm = bmesh.new()
for cx in (-0.30, 0.30):
    box(bm, (cx - 0.0175, -0.16, 0.0), (cx + 0.0175, 0.17, Z0), 0, 0.005, 2)   # floor runner
legs = {}
for s in (-1, 1):
    top = Vector((0.25 * s, 0.015, 1.36))
    bot = Vector((0.30 * s, 0.155, 0.03))
    legs[s] = (top, bot)
    beam(bm, top, bot, 0.03, 0.03, 0, 0.004, 2)
    box(bm, (0.25 * s - 0.03, -0.001, 1.32), (0.25 * s + 0.03, 0.03, 1.40), 0, 0.004, 2)  # mount block
def on_leg(s, t):
    a, b = legs[s]
    return a.lerp(b, t)
for s, dy in ((-1, 0.012), (1, -0.012)):
    p0 = on_leg(s, 0.30) + Vector((0, dy, 0))
    p1 = on_leg(-s, 0.82) + Vector((0, dy, 0))
    beam(bm, p0, p1, 0.02, 0.015, 0, 0.003, 1)
box(bm, (-0.29, 0.12, 0.004), (0.29, 0.15, 0.03), 0, 0.004, 2)   # rear floor bar
ob_stand = finish("Board_Stand", bm, [M_PLAIN], root)

# ---------------------------------------------------------------- Screen (single quad, own object)
me = bpy.data.meshes.new("Screen")
hw, hh = SX, (SZ1 - SZ0) / 2
me.from_pydata([(-hw, 0, -hh), (hw, 0, -hh), (hw, 0, hh), (-hw, 0, hh)], [], [(0, 1, 2, 3)])
uv = me.uv_layers.new(name="UVMap")
for li, (u, v) in enumerate([(0, 0), (1, 0), (1, 1), (0, 1)]):
    uv.data[li].uv = (u, v)
me.materials.append(M_SCREEN)
ob_screen = bpy.data.objects.new("Screen", me)
ob_screen.location = (0, FY - 0.01, (SZ0 + SZ1) / 2)   # 1 cm behind frame face
coll.objects.link(ob_screen)
ob_screen.parent = root

# ---------------------------------------------------------------- TitlePlate
bm = bmesh.new()
box(bm, (-0.28, FY - 0.01, 1.035), (0.28, YB, 1.115), 0, 0.003, 2)
ob_title = finish("TitlePlate", bm, [M_PLAIN], root)

# ---------------------------------------------------------------- ToolShelf
bm = bmesh.new()
SH_Z = 0.60
box(bm, (-0.275, -0.18, SH_Z - 0.025), (0.275, YB, SH_Z), 0, 0.004, 2)          # shelf 0.55 x 0.15
box(bm, (-0.275, -0.18, SH_Z - 0.002), (0.275, -0.165, SH_Z + 0.035), 0, 0.003, 2)  # front lip
for x in (-0.2, 0.2):
    beam(bm, (x, FY - 0.002, 0.47), (x, -0.15, SH_Z - 0.022), 0.02, 0.025, 0, 0.003, 2)
peg_mounts = {}
tilt = math.radians(12)
pdir = Vector((0, -math.cos(tilt), math.sin(tilt)))
for x, tag in ((-0.13, "L"), (0.13, "R")):
    p0 = Vector((x, YB + 0.005, 0.78))
    p1 = p0 + pdir * 0.10
    cyl(bm, p0, p1, 0.011, 0, 12)
    cyl(bm, p1 - pdir * 0.002, p1 + pdir * 0.015, 0.019, 1, 12)
    peg_mounts[tag] = p0 + pdir * 0.075
for cx in (-0.27, 0.27):
    box(bm, (cx - 0.015, -0.125, 0.90), (cx + 0.015, YB, 0.92), 0, 0.003, 2)          # base
    box(bm, (cx - 0.015, -0.125, 0.919), (cx + 0.015, -0.108, 0.965), 0, 0.003, 2)    # front arm
    box(bm, (cx - 0.015, -0.045, 0.919), (cx + 0.015, YB, 0.965), 0, 0.003, 2)        # back arm
    beam(bm, (cx, FY - 0.002, 0.84), (cx, -0.11, 0.902), 0.018, 0.02, 0, 0.003, 1)   # support
ob_shelf = finish("ToolShelf", bm, [M_PAINT, M_ORN], root)

# ---------------------------------------------------------------- mount empties
empty("Mount_Shelf_Center", (0, (FY - 0.165) / 2, SH_Z), root)
empty("Mount_Peg_L", tuple(peg_mounts["L"]), root)
empty("Mount_Peg_R", tuple(peg_mounts["R"]), root)
empty("Mount_Cradle", (0, (-0.108 - 0.045) / 2, 0.935), root)

# ---------------------------------------------------------------- UVs
meshes = [ob_frame, ob_stand, ob_title, ob_shelf]
vl = bpy.context.view_layer
vl.update()
for ob in meshes:
    for o in scene.objects:
        o.select_set(False)
    vl.objects.active = ob
    ob.select_set(True)
    try:
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
        bpy.ops.object.mode_set(mode='OBJECT')
        info.setdefault("uv", []).append(ob.name + ":smart")
    except Exception as e:
        try:
            bpy.ops.object.mode_set(mode='OBJECT')
        except Exception:
            pass
        info.setdefault("uv", []).append(ob.name + ":FAILED " + str(e))

# ---------------------------------------------------------------- stats
dg = bpy.context.evaluated_depsgraph_get()
tris = {}
ngons = {}
bbmin = Vector((9, 9, 9)); bbmax = Vector((-9, -9, -9))
for ob in [ob_frame, ob_stand, ob_screen, ob_title, ob_shelf]:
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
n = ob_screen.matrix_world.to_3x3() @ ob_screen.data.polygons[0].normal
info["screen_normal_world"] = [round(x, 3) for x in n]

# ---------------------------------------------------------------- preview scene (not exported)
pv = bpy.data.collections.new("Preview")
scene.collection.children.link(pv)
cam_d = bpy.data.cameras.new("PreviewCam"); cam_d.lens = 45
cam = bpy.data.objects.new("PreviewCam", cam_d); pv.objects.link(cam)
cam.location = (1.25, -2.3, 1.35)
cam.rotation_euler = (Vector((0, -0.05, 0.86)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam
sun_d = bpy.data.lights.new("PreviewSun", 'SUN'); sun_d.energy = 3.5; sun_d.angle = math.radians(8)
sun = bpy.data.objects.new("PreviewSun", sun_d); pv.objects.link(sun)
sun.rotation_euler = (math.radians(55), 0, math.radians(-35))
fill_d = bpy.data.lights.new("PreviewFill", 'AREA'); fill_d.energy = 120; fill_d.size = 1.5
fill = bpy.data.objects.new("PreviewFill", fill_d); pv.objects.link(fill)
fill.location = (-1.6, -1.6, 1.6)
fill.rotation_euler = (Vector((0, 0, 0.9)) - fill.location).to_track_quat('-Z', 'Y').to_euler()
fme = bpy.data.meshes.new("PreviewFloor")
fme.from_pydata([(-3, -3, 0), (3, -3, 0), (3, 3, 0), (-3, 3, 0)], [], [(0, 1, 2, 3)])
fme.materials.append(make_mat("M_PreviewFloor", (0.5, 0.47, 0.43), 0.8))
fl = bpy.data.objects.new("PreviewFloor", fme); pv.objects.link(fl)
world = bpy.data.worlds.new("PreviewWorld"); scene.world = world
try:
    world.use_nodes = True
except Exception:
    pass
bg = world.node_tree.nodes.get("Background")
if bg:
    bg.inputs[0].default_value = (0.6, 0.62, 0.66, 1); bg.inputs[1].default_value = 0.7
world.color = (0.6, 0.62, 0.66)

r = scene.render
r.resolution_x, r.resolution_y, r.resolution_percentage = 1200, 1500, 100
engine = None
for e in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT', 'CYCLES'):
    try:
        r.engine = e; engine = e; break
    except Exception:
        pass
if engine == 'CYCLES':
    scene.cycles.samples = 48
info["engine"] = engine
r.image_settings.file_format = 'PNG'
r.filepath = OUT + "StationBoard_preview.png"

# ---------------------------------------------------------------- save
bpy.ops.wm.save_as_mainfile(filepath=OUT + "StationBoard.blend")

# ---------------------------------------------------------------- export FBX
for o in scene.objects:
    o.select_set(False)
exp = [root] + list(root.children_recursive)
for o in exp:
    o.select_set(True)
vl.objects.active = root
bpy.ops.export_scene.fbx(
    filepath=OUT + "StationBoard.fbx", use_selection=True,
    object_types={'EMPTY', 'MESH'}, apply_scale_options='FBX_SCALE_ALL',
    axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    bake_anim=False, embed_textures=False, path_mode='AUTO',
    add_leaf_bones=False, mesh_smooth_type='FACE', use_mesh_modifiers=True)
info["exported"] = sorted(o.name for o in exp)

# ---------------------------------------------------------------- render
try:
    bpy.ops.render.render(write_still=True)
    info["render"] = "ok"
except Exception as e:
    info["render"] = "FAILED " + str(e)

result = info
