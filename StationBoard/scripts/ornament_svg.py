"""Original Mongolian-style ornament motifs drawn as flat vector shapes -> SVG.

Every shape is a filled polygon or circle; the dark "hand-painted" outline is a
slightly larger dark shape drawn underneath each fill.  A second SVG per motif
is written in grayscale (background black, outlines dark gray, fills white) and
is used as the height map source.

Shapes: ('poly', pts, color[, bg]) or ('circle', cx, cy, r, color)
A motif is a list of groups; group = (outline_shapes, fill_shapes).

usage: python3 ornament_svg.py <out_dir>        (normally StationBoard/Textures/SVG)
"""
import math, os, sys

GREEN = "#1E5E44"; YELLOW = "#E0A82E"; CRIMSON = "#A8212B"; TURQ = "#3AA69B"
WHITE = "#F3EBD8"; BLUE = "#2E4F8F"; DARK = "#2A1810"; ORANGE = "#D9771E"
CREAM = "#EFE4C8"

# ------------------------------------------------------------------ geometry
def ribbon(pts, widths):
    """Outline polygon of a polyline with per-point width (mitred joins)."""
    n = len(pts)
    L, R = [], []
    for i in range(n):
        x, y = pts[i]
        if i == 0:
            dx, dy = pts[1][0] - x, pts[1][1] - y
            m = 1.0
        elif i == n - 1:
            dx, dy = x - pts[i - 1][0], y - pts[i - 1][1]
            m = 1.0
        else:
            d0 = (x - pts[i - 1][0], y - pts[i - 1][1])
            d1 = (pts[i + 1][0] - x, pts[i + 1][1] - y)
            l0 = math.hypot(*d0) or 1; l1 = math.hypot(*d1) or 1
            dx, dy = d0[0] / l0 + d1[0] / l1, d0[1] / l0 + d1[1] / l1
            if abs(dx) + abs(dy) < 1e-6:
                dx, dy = d1
            l = math.hypot(dx, dy) or 1
            cosh = d0[0] / l0 * dx / l + d0[1] / l0 * dy / l
            m = min(1.0 / max(cosh, 0.35), 2.8)
        l = math.hypot(dx, dy) or 1
        nx, ny = -dy / l, dx / l
        w = widths[i] / 2 * m
        L.append((x + nx * w, y + ny * w)); R.append((x - nx * w, y - ny * w))
    return L + R[::-1]

def spiral(c, r0, r1, a0, turns, ccw=1, step=5):
    n = max(int(abs(turns) * 360 / step), 8)
    out = []
    for i in range(n + 1):
        t = i / n
        a = a0 + ccw * turns * 2 * math.pi * t
        r = r0 + (r1 - r0) * t
        out.append((c[0] + r * math.cos(a), c[1] + r * math.sin(a)))
    return out

def horn(c, r0, r1, a0, turns, ccw, stem, w0, w1):
    """Tangent stem flowing into an inward spiral (ram's horn / cloud curl)."""
    sp = spiral(c, r0, r1, a0, turns, ccw)
    tx, ty = -math.sin(a0) * ccw, math.cos(a0) * ccw
    p0 = (sp[0][0] - tx * stem, sp[0][1] - ty * stem)
    pts = [p0] + sp
    n = len(pts)
    ws = [w0 + (w1 - w0) * (i / (n - 1)) for i in range(n)]
    return pts, ws

def curve_shape(pts, ws, color, ow, caps=True):
    outl = [('poly', ribbon(pts, [w + 2 * ow for w in ws]), DARK)] if ow > 0 else []
    fill = [('poly', ribbon(pts, ws), color)]
    if caps:
        for p, w in ((pts[0], ws[0]), (pts[-1], ws[-1])):
            if ow > 0:
                outl.append(('circle', p[0], p[1], w / 2 + ow, DARK))
            fill.append(('circle', p[0], p[1], w / 2, color))
    return outl, fill

def dot(x, y, r, color, ow):
    return [('circle', x, y, r + ow, DARK)], [('circle', x, y, r, color)]

def poly(pts, color, ow=0):
    if ow <= 0:
        return [], [('poly', pts, color)]
    cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts)
    big = []
    for x, y in pts:
        dx, dy = x - cx, y - cy; l = math.hypot(dx, dy) or 1
        big.append((x + dx / l * ow * 1.4, y + dy / l * ow * 1.4))
    return [('poly', big, DARK)], [('poly', pts, color)]

def rect(x, y, w, h, color, bg=False):
    return [], [('poly', [(x, y), (x + w, y), (x + w, y + h), (x, y + h)], color, bg)]

def mirror(groups, W=None, H=None):
    """Mirror groups horizontally inside width W and/or vertically inside H."""
    def tp(p):
        x, y = p
        if W is not None: x = W - x
        if H is not None: y = H - y
        return (x, y)
    return _map(groups, tp)

def T(groups, ox, oy, s=1.0):
    return _map(groups, lambda p: (ox + p[0] * s, oy + p[1] * s), s)

def _map(groups, tp, s=1.0):
    out = []
    for outl, fill in groups:
        def ts(shapes):
            r = []
            for sh in shapes:
                if sh[0] == 'poly':
                    r.append(('poly', [tp(p) for p in sh[1]]) + tuple(sh[2:]))
                else:
                    x, y = tp((sh[1], sh[2])); r.append(('circle', x, y, sh[3] * s, sh[4]))
            return r
        out.append((ts(outl), ts(fill)))
    return out

# ------------------------------------------------------------------ motifs
def m_ugalz_corner(S=1024):
    """Ram's-horn cloud scroll for the top-left corner of a green field."""
    g = [rect(0, 0, S, S, GREEN, bg=True)]
    ow = 7
    g.append(curve_shape([(40, 70), (S - 60, 70)], [10, 10], YELLOW, 5, caps=False))
    g.append(curve_shape([(70, 40), (70, S - 60)], [10, 10], YELLOW, 5, caps=False))
    parts = []
    pts, ws = horn((620, 300), 150, 18, math.radians(-100), 2.1, 1, 360, 40, 12)
    parts.append((pts, ws, YELLOW))
    pts, ws = horn((600, 330), 85, 12, math.radians(80), 1.6, -1, 140, 24, 8)
    parts.append((pts, ws, CRIMSON))
    pts, ws = horn((300, 150), 55, 8, math.radians(200), 1.3, 1, 90, 20, 7)
    parts.append((pts, ws, ORANGE))
    for pts, ws, col in parts:
        g.append(curve_shape(pts, ws, col, ow))
        g.append(curve_shape([(y, x) for x, y in pts], ws, col, ow))   # mirrored on the diagonal
    pts, ws = horn((250, 250), 95, 12, math.radians(135), 1.9, -1, 160, 30, 9)
    g.append(curve_shape(pts, ws, YELLOW, ow))
    for (x, y, r, c) in ((612, 300, 22, TURQ), (300, 612, 22, TURQ), (252, 252, 16, TURQ),
                         (470, 160, 11, WHITE), (160, 470, 11, WHITE), (720, 470, 11, WHITE),
                         (470, 720, 11, WHITE), (390, 390, 13, WHITE)):
        g.append(dot(x, y, r, c, 5))
    return g

def m_ulzii(S=1024):
    """Endless knot (ulzii) on a yellow disc over crimson."""
    g = [rect(0, 0, S, S, CRIMSON, bg=True)]
    c = S / 2
    g.append(([('circle', c, c, 470, DARK)], [('circle', c, c, 460, YELLOW)]))
    g.append(([('circle', c, c, 425, DARK)], [('circle', c, c, 416, YELLOW)]))
    s = 118.0; bw = 44; ow = 7
    ang = math.radians(45)
    def R(u, v):
        return (c + u * math.cos(ang) - v * math.sin(ang), c + u * math.sin(ang) + v * math.cos(ang))
    offs = [-1.5 * s, -0.5 * s, 0.5 * s, 1.5 * s]
    E = 2.0 * s
    for k in offs:
        g.append(curve_shape([R(-E, k), R(E, k)], [bw, bw], BLUE, ow, caps=False))
        g.append(curve_shape([R(k, -E), R(k, E)], [bw, bw], BLUE, ow, caps=False))
    for side in (-1, 1):
        for pair in ((-1.5, -0.5), (0.5, 1.5)):
            mid = (pair[0] + pair[1]) / 2 * s; r = 0.5 * s
            for fam in ('u', 'v'):
                arc = []
                for i in range(19):
                    a = -math.pi / 2 + math.pi * i / 18
                    if fam == 'u':
                        arc.append(R(side * E + side * r * math.cos(a), mid + r * math.sin(a)))
                    else:
                        arc.append(R(mid + r * math.sin(a), side * E + side * r * math.cos(a)))
                g.append(curve_shape(arc, [bw] * len(arc), BLUE, ow, caps=False))
    half = bw / 2 + ow + 10
    for i, a in enumerate(offs):            # over/under weave
        for j, b in enumerate(offs):
            if (i + j) % 2 == 0:
                p0, p1 = R(a - half, b), R(a + half, b)
            else:
                p0, p1 = R(a, b - half), R(a, b + half)
            dx, dy = p1[0] - p0[0], p1[1] - p0[1]; l = math.hypot(dx, dy)
            nx, ny = -dy / l * (bw / 2 + ow / 2), dx / l * (bw / 2 + ow / 2)
            sides = []
            for sgn in (1, -1):
                q0 = (p0[0] + nx * sgn, p0[1] + ny * sgn); q1 = (p1[0] + nx * sgn, p1[1] + ny * sgn)
                sides.append(('poly', ribbon([q0, q1], [ow, ow]), DARK))
            g.append((sides, [('poly', ribbon([p0, p1], [bw, bw]), BLUE)]))
    for side in (-1, 1):
        for pair in ((-1.5, -0.5), (0.5, 1.5)):
            mid = (pair[0] + pair[1]) / 2 * s
            for fam in ('u', 'v'):
                p = R(side * (E + 0.5 * s), mid) if fam == 'u' else R(mid, side * (E + 0.5 * s))
                g.append(dot(p[0], p[1], 9, WHITE, 4))
    return g

def m_tile(S=512):
    g = [rect(0, 0, S, S, BLUE, bg=True)]
    c = S / 2
    g.append(curve_shape([(26, 26), (S - 26, 26), (S - 26, S - 26), (26, S - 26), (26, 26)],
                         [10] * 5, WHITE, 5, caps=False))
    g.append(poly([(c, 60), (S - 60, c), (c, S - 60), (60, c)], WHITE, 8))
    g.append(poly([(c, 150), (S - 150, c), (c, S - 150), (150, c)], TURQ, 7))
    g.append(poly([(c - 48, c - 48), (c + 48, c - 48), (c + 48, c + 48), (c - 48, c + 48)], CRIMSON, 7))
    g.append(dot(c, c, 22, YELLOW, 5))
    for (x, y) in ((c, 100), (S - 100, c), (c, S - 100), (100, c)):
        g.append(dot(x, y, 14, CRIMSON, 5))
    for (x, y) in ((70, 70), (S - 70, 70), (S - 70, S - 70), (70, S - 70)):
        g.append(dot(x, y, 16, WHITE, 5))
    return g

def m_drawer_panel(W=1024, H=512):
    g = [rect(0, 0, W, H, CRIMSON, bg=True)]
    ow = 6
    g.append(curve_shape([(30, 30), (W - 30, 30), (W - 30, H - 30), (30, H - 30), (30, 30)],
                         [8] * 5, YELLOW, 4, caps=False))
    left = []
    pts, ws = horn((300, 256), 120, 14, math.radians(-110), 1.9, 1, 230, 34, 10); left.append(curve_shape(pts, ws, YELLOW, ow))
    pts, ws = horn((330, 300), 60, 9, math.radians(60), 1.4, -1, 90, 20, 7); left.append(curve_shape(pts, ws, TURQ, ow))
    pts, ws = horn((150, 140), 50, 8, math.radians(170), 1.3, 1, 110, 18, 6); left.append(curve_shape(pts, ws, ORANGE, ow))
    pts, ws = horn((150, 372), 50, 8, math.radians(190), 1.3, -1, 110, 18, 6); left.append(curve_shape(pts, ws, ORANGE, ow))
    left.append(dot(300, 256, 17, WHITE, 5))
    g += left + mirror(left, W=W)
    cx, cy = W / 2, H / 2
    g.append(poly([(cx, 110), (cx + 95, cy), (cx, H - 110), (cx - 95, cy)], YELLOW, 7))
    g.append(poly([(cx, 160), (cx + 55, cy), (cx, H - 160), (cx - 55, cy)], TURQ, 6))
    g.append(dot(cx, cy, 16, WHITE, 5))
    return g

def m_alkhan_cell(S=256):
    """One tileable cell of the alkhan khee (hammer / key) border."""
    ow = 5; bw = 18
    return [
        curve_shape([(-10, 46), (S + 10, 46)], [bw, bw], YELLOW, ow, caps=False),
        curve_shape([(-10, 210), (S + 10, 210)], [bw, bw], YELLOW, ow, caps=False),
        curve_shape([(64, 210), (64, 80), (176, 80), (176, 150), (120, 150)], [bw] * 5, YELLOW, ow, caps=False),
        curve_shape([(208, 46), (208, 180), (96, 180), (96, 120), (150, 120)], [bw] * 5, YELLOW, ow, caps=False),
    ]

def m_alkhan_strip(reps=7, S=256):
    g = [rect(0, 0, reps * S, S, GREEN, bg=True)]
    for i in range(reps):
        g += T(m_alkhan_cell(S), i * S, 0)
    return g

def m_column_scroll(W=256, H=1024):
    """Vertical vine scroll, tiles top-to-bottom."""
    g = [rect(0, 0, W, H, GREEN, bg=True)]
    ow = 6; amp = 58
    pts = []
    n = 96
    for i in range(n + 1):
        y = H * i / n
        pts.append((W / 2 + amp * math.sin(2 * math.pi * 2 * y / H), y))
    g.append(curve_shape(pts, [18] * len(pts), YELLOW, ow, caps=False))
    for k in range(4):
        y = H * (k + 0.5) / 4
        crest = math.sin(math.pi * (k + 0.5))          # +1 right crest, -1 left crest
        x = W / 2 + amp * crest
        side = -1 if crest > 0 else 1                     # curl toward the centre
        p, w = horn((x + side * 46, y), 30, 6, math.radians(90 if side > 0 else -90), 1.2, side, 30, 14, 5)
        g.append(curve_shape(p, w, CRIMSON, ow))
        g.append(dot(x - side * 40, y, 9, WHITE, 4))
    return g

def m_dentil_strip(W=1792, H=256, n=10):
    """Backing for the bead row: green band (beads sit on it) + crimson drops."""
    g = [rect(0, 0, W, H, YELLOW, bg=True)]
    g.append(rect(0, 0, W, 90, GREEN, bg=True))
    g.append(rect(0, 88, W, 8, DARK, bg=True))
    cw = W / n
    for i in range(n):
        x = cw * (i + 0.5)
        g.append(poly([(x - 40, 100), (x + 40, 100), (x + 36, 170), (x, 236), (x - 36, 170)], CRIMSON, 6))
        g.append(dot(x, 140, 12, WHITE, 4))
        g.append(dot(x + cw / 2, 130, 10, TURQ, 4))
    return g

def m_medallion_placeholder(S=1024):
    g = [rect(0, 0, S, S, CREAM, bg=True)]
    c = S / 2
    g.append(curve_shape(spiral((c, c), 470, 470, 0, 1.0, 1, 3), [14] * 121, DARK, 0, caps=False))
    g.append(curve_shape(spiral((c, c), 300, 300, 0, 1.0, 1, 3), [6] * 121, DARK, 0, caps=False))
    g.append(curve_shape([(c - 120, c), (c + 120, c)], [6, 6], DARK, 0, caps=False))
    g.append(curve_shape([(c, c - 120), (c, c + 120)], [6, 6], DARK, 0, caps=False))
    return g

# ------------------------------------------------------------------ atlas
ATLAS_REGIONS = {   # x, y, w, h in px, y measured downward from the top
    "ugalz": (0, 0, 1024, 1024), "ulzii": (1024, 0, 1024, 1024), "tile": (0, 1024, 512, 512),
    "drawer": (512, 1024, 1024, 512), "column": (1792, 1024, 256, 1024),
    "alkhan": (0, 1536, 1792, 256), "dentil": (0, 1792, 1792, 256),
}

def atlas():
    g = [rect(0, 0, 2048, 2048, GREEN, bg=True)]
    g += T(m_ugalz_corner(), 0, 0)
    g += T(m_ulzii(), 1024, 0)
    g += T(m_tile(), 0, 1024)
    g += T(m_drawer_panel(), 512, 1024)
    g += T(m_column_scroll(), 1792, 1024)
    g += T(m_alkhan_strip(), 0, 1536)
    g += T(m_dentil_strip(), 0, 1792)
    return g

# name: (motif, svg w, svg h, png w, png h, make height/normal)
FILES = {
    "T_Ugalz_Corner": (m_ugalz_corner, 1024, 1024, 2048, 2048, True),
    "T_Ulzii": (m_ulzii, 1024, 1024, 2048, 2048, True),
    "T_Tile": (m_tile, 512, 512, 2048, 2048, True),
    "T_AlkhanKhee_Border": (lambda: m_alkhan_strip(8), 2048, 256, 2048, 256, True),
    "T_Column_Scroll": (m_column_scroll, 256, 1024, 512, 2048, True),
    "T_Ornament_Atlas": (atlas, 2048, 2048, 2048, 2048, True),
    "T_Medallion_Placeholder": (m_medallion_placeholder, 1024, 1024, 1024, 1024, False),
}

# ------------------------------------------------------------------ writer
def _color(sh):
    return sh[2] if sh[0] == 'poly' else sh[4]

def _is_bg(sh):
    return sh[0] == 'poly' and len(sh) > 3 and bool(sh[3])

def svg(groups, W, H, height=False):
    out = ['<svg xmlns="http://www.w3.org/2000/svg" width="%d" height="%d" viewBox="0 0 %d %d">' % (W, H, W, H)]
    if height:
        out.append('<rect x="0" y="0" width="%d" height="%d" fill="#000000"/>' % (W, H))
    for outl, fill in groups:
        for is_outline, shapes in ((True, outl), (False, fill)):
            for sh in shapes:
                col = _color(sh)
                if height:
                    col = "#000000" if _is_bg(sh) else ("#404040" if is_outline else "#FFFFFF")
                if sh[0] == 'poly':
                    d = " ".join("%.2f,%.2f" % p for p in sh[1])
                    out.append('<polygon points="%s" fill="%s"/>' % (d, col))
                else:
                    out.append('<circle cx="%.2f" cy="%.2f" r="%.2f" fill="%s"/>' % (sh[1], sh[2], sh[3], col))
    out.append('</svg>')
    return "\n".join(out)

if __name__ == "__main__":
    outdir = sys.argv[1]
    os.makedirs(outdir, exist_ok=True)
    manifest = []
    for name, (fn, W, H, rw, rh, hgt) in FILES.items():
        groups = fn()
        open(os.path.join(outdir, name + ".svg"), "w").write(svg(groups, W, H))
        if hgt:
            open(os.path.join(outdir, name + "_Height.svg"), "w").write(svg(groups, W, H, height=True))
        manifest.append("%s %d %d %d" % (name, rw, rh, 1 if hgt else 0))
    open(os.path.join(outdir, "manifest.txt"), "w").write("\n".join(manifest) + "\n")
    print("\n".join(manifest))
