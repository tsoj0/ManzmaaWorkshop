"""Needle-felt textures for StationBoard v3 (made with numpy, inside Blender's Python).

Writes into <out_dir> (normally StationBoard/Textures):
  T_Felt_Fibers.png         1024 tileable wool-fibre tile, grey around 0.9 (Blender previews). Multiply it by the
                            material colour. (In Unity the board uses the shared LivingGer/Felt shader instead.)
  T_Felt_Fibers_Normal.png  matching normal map (OpenGL, +Y up), tileable.
  T_Felt_Fuzz.png           1024 tileable mask of loose fibres (white on black): the alpha of
                            the thin fuzz shell that gives the board its soft, glowing outline.
  T_Felt_Ornament_Atlas.png / _Height.png / _Normal.png
                            2048 felt-appliqué version of T_Ornament_Atlas. Same motifs and
                            same layout, so the v2 atlas UVs still fit. No hard outlines, fuzzy
                            edges, raised pieces with soft shadows, fibres baked in.

usage: blender -b --factory-startup --python felt_textures.py -- <out_dir>
"""
import bpy, numpy as np, os, sys, math

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import ornament_svg as O          # motif geometry (pure Python)

OUT = sys.argv[sys.argv.index('--') + 1]
os.makedirs(OUT, exist_ok=True)
stats = {}

# ------------------------------------------------------------------ felt palette
# The v2 painted colours, re-picked as dyed wool: a little lighter and softer.
FELT = {
    O.GREEN: "#2E7A5A", O.YELLOW: "#E9B44C", O.CRIMSON: "#C23B40", O.TURQ: "#56B3A8",
    O.WHITE: "#F5EDDD", O.BLUE: "#3F70B0", O.DARK: "#1F5640", O.ORANGE: "#E7843A",
    O.CREAM: "#F2E8D6",
}

def rgb(h):
    h = h.lstrip('#')
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255.0

# ------------------------------------------------------------------ noise / sampling
def fnoise(w, scale, seed, h=None):
    """Tileable gaussian-filtered noise, zero mean, unit std. scale = feature size in px."""
    h = h or w
    r = np.random.default_rng(seed)
    F = np.fft.rfft2(r.standard_normal((h, w)))
    ky = np.fft.fftfreq(h)[:, None]; kx = np.fft.rfftfreq(w)[None, :]
    F *= np.exp(-2.0 * (math.pi * scale) ** 2 * (kx ** 2 + ky ** 2))
    out = np.fft.irfft2(F, s=(h, w))
    out -= out.mean(); out /= out.std() + 1e-9
    return out.astype(np.float32)

def norm(a):
    a = a - a.mean()
    return a / (a.std() + 1e-9)

def sample(img, x, y, mode):
    h, w = img.shape[:2]
    x0f = np.floor(x); y0f = np.floor(y)
    fx = (x - x0f).astype(np.float32); fy = (y - y0f).astype(np.float32)
    if img.ndim == 3:
        fx = fx[..., None]; fy = fy[..., None]
    x0 = x0f.astype(np.int32); y0 = y0f.astype(np.int32)
    x1 = x0 + 1; y1 = y0 + 1
    if mode == 'wrap':
        x0 %= w; x1 %= w; y0 %= h; y1 %= h
    else:
        x0 = np.clip(x0, 0, w - 1); x1 = np.clip(x1, 0, w - 1)
        y0 = np.clip(y0, 0, h - 1); y1 = np.clip(y1, 0, h - 1)
    return ((img[y0, x0] * (1 - fx) + img[y0, x1] * fx) * (1 - fy) +
            (img[y1, x0] * (1 - fx) + img[y1, x1] * fx) * fy)

def lic(src, ang, L, mode, step=1.0):
    """Line-integral convolution: smears src along the flow angle field -> fibre strands."""
    h, w = src.shape[:2]
    Y, X = np.mgrid[0:h, 0:w].astype(np.float32)
    cA, sA = np.cos(ang).astype(np.float32), np.sin(ang).astype(np.float32)
    acc = src.astype(np.float32).copy(); wsum = 1.0
    for sgn in (1.0, -1.0):
        x, y = X.copy(), Y.copy()
        for i in range(1, L + 1):
            c = sample(cA, x, y, mode); s = sample(sA, x, y, mode)
            l = np.sqrt(c * c + s * s) + 1e-6
            x += sgn * step * c / l; y += sgn * step * s / l
            wt = 1.0 - i / (L + 1.0)
            acc += wt * sample(src, x, y, mode); wsum += wt
    return acc / wsum

def box_blur(a, r, axis, mode):
    if r <= 0:
        return a
    pad = [(0, 0)] * a.ndim
    pad[axis] = (r + 1, r)
    p = np.pad(a, pad, mode='wrap' if mode == 'wrap' else 'edge')
    c = np.cumsum(p, axis=axis, dtype=np.float64)
    n = a.shape[axis]
    hi = np.take(c, np.arange(2 * r + 1, 2 * r + 1 + n), axis=axis)
    lo = np.take(c, np.arange(0, n), axis=axis)
    return ((hi - lo) / (2 * r + 1)).astype(np.float32)

def blur(a, r, mode='edge', passes=3):
    for _ in range(passes):
        a = box_blur(box_blur(a, r, 0, mode), r, 1, mode)
    return a

def normal_from_height(h, strength):
    """h in pixel units, top-down rows. Returns OpenGL (+Y up) normal map 0..1, top-down."""
    hb = h[::-1]
    dx = (np.roll(hb, -1, 1) - np.roll(hb, 1, 1)) * 0.5
    dy = (np.roll(hb, -1, 0) - np.roll(hb, 1, 0)) * 0.5
    n = np.stack([-dx * strength, -dy * strength, np.ones_like(hb)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    tilt = float(np.degrees(np.arccos(np.clip(n[..., 2], -1, 1))).mean())
    return (n * 0.5 + 0.5)[::-1], tilt

def save_png(arr, path):
    """arr: (h, w, 3) or (h, w) float 0..1, top-down rows."""
    if arr.ndim == 2:
        arr = np.repeat(arr[..., None], 3, -1)
    h, w = arr.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=False)
    rgba = np.ones((h, w, 4), np.float32)
    rgba[..., :3] = np.clip(arr[::-1], 0, 1)
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)

# ------------------------------------------------------------------ 1. fibre tile
N = 1024
rng = np.random.default_rng(11)
# three layers of short fibres whose directions change quickly -> matted, not combed
fl = []
for seed, scale, L in ((1, 11, 9), (2, 6, 7), (3, 18, 6)):
    ang = fnoise(N, scale, seed) * math.pi * 2.0
    fl.append(norm(lic(rng.standard_normal((N, N)).astype(np.float32), ang, L, 'wrap')))
fib = norm(fl[0] + 0.85 * fl[1] + 0.6 * fl[2])
mid = fnoise(N, 16, 13); low = fnoise(N, 85, 14)
alb = (0.90 + 0.045 * fib + 0.015 * mid + 0.010 * low
       + 0.07 * np.clip((fib - 1.7) / 1.2, 0, 1)        # light stray fibres
       - 0.05 * np.clip((-fib - 1.9) / 1.2, 0, 1))      # dark gaps between fibres
alb = np.clip(alb, 0.70, 1.0)
fib_h = 0.75 * fib + 1.0 * mid + 3.0 * low             # height in px: fibres + soft lumps
nrm, tilt = normal_from_height(fib_h, 0.85)
save_png(alb, os.path.join(OUT, "T_Felt_Fibers.png"))
save_png(nrm, os.path.join(OUT, "T_Felt_Fibers_Normal.png"))
stats["fibers"] = {"albedo_mean": round(float(alb.mean()), 3), "albedo_min": round(float(alb.min()), 3),
                   "normal_mean_tilt_deg": round(tilt, 1)}

# ------------------------------------------------------------------ 1b. fuzz mask (loose fibres for the fuzz shell)
# White strands on black, tileable. Used as the alpha of the thin "fuzz" shell around the board.
fz = np.zeros((N, N), np.float32)
for seed, density, scale, L in ((21, 0.0032, 16, 34), (22, 0.0024, 9, 24)):
    r = np.random.default_rng(seed)
    seeds = (r.random((N, N)) < density).astype(np.float32) * r.uniform(0.6, 1.0, (N, N)).astype(np.float32)
    ang = fnoise(N, scale, seed + 10) * math.pi * 2.0
    streak = lic(seeds, ang, L, 'wrap') * (L + 1) * 0.9
    fz = np.maximum(fz, streak)
fz = np.clip(blur(fz, 1, 'wrap', passes=1) * 2.2, 0, 1)
save_png(fz, os.path.join(OUT, "T_Felt_Fuzz.png"))
stats["fuzz"] = {"coverage_gt_0.5": round(float((fz > 0.5).mean()), 3), "mean": round(float(fz.mean()), 3)}

# ------------------------------------------------------------------ 2. appliqué atlas
A, SS = 2048, 2
S = A * SS

def shade(c, k):
    return np.clip(c * k, 0, 1)

def poly_mask(pts, Hc, Wc):
    """Non-zero winding scanline fill (same rule as raster_svg.py). Returns (y0, x0, inside) or None."""
    x0 = max(int(math.floor(pts[:, 0].min())), 0); x1 = min(int(math.ceil(pts[:, 0].max())) + 1, Wc)
    y0 = max(int(math.floor(pts[:, 1].min())), 0); y1 = min(int(math.ceil(pts[:, 1].max())) + 1, Hc)
    if x1 <= x0 or y1 <= y0:
        return None
    P = pts; Q = np.roll(pts, -1, axis=0)
    ya, yb, xa, xb = P[:, 1], Q[:, 1], P[:, 0], Q[:, 0]
    Yc = (np.arange(y0, y1) + 0.5)[:, None]
    up = (ya <= Yc) & (yb > Yc)
    dn = (yb <= Yc) & (ya > Yc)
    r_idx, e_idx = np.nonzero(up | dn)
    if r_idx.size == 0:
        return None
    dy = (yb - ya)[e_idx]
    xs = xa[e_idx] + (Yc[r_idx, 0] - ya[e_idx]) * (xb - xa)[e_idx] / dy
    d = np.where(up[r_idx, e_idx], 1, -1).astype(np.int32)
    w = x1 - x0
    col_i = np.clip(np.ceil(xs - 0.5).astype(np.int64) - x0, 0, w)
    diff = np.zeros((y1 - y0, w + 1), np.int32)
    np.add.at(diff, (r_idx, col_i), d)
    return y0, x0, np.cumsum(diff, axis=1)[:, :w] != 0

def shape_pts(sh, sc):
    if sh[0] == 'poly':
        return np.array(sh[1], np.float64) * sc
    cx, cy, r = sh[1] * sc, sh[2] * sc, sh[3] * sc
    n = int(np.clip(2 * math.pi * r / 3, 16, 256))
    a = np.linspace(0, 2 * math.pi, n, endpoint=False)
    return np.stack([cx + r * np.cos(a), cy + r * np.sin(a)], 1)

def shape_col(sh):
    return sh[2] if sh[0] == 'poly' else sh[4]

col = np.zeros((S, S, 3), np.float32)
dep = np.zeros((S, S), np.float32)
sc = S / 2048.0
for outl, fill in O.atlas():
    fill_hex = shape_col(fill[0]) if fill else O.DARK
    piece = FELT.get(fill_hex, fill_hex)
    is_bg = all(sh[0] == 'poly' and len(sh) > 3 and sh[3] for sh in fill) and not outl
    edge = shade(rgb(piece), 0.68)        # the old dark outline becomes the piece's own shaded rim
    masks = []
    for shapes, is_outline in ((outl, True), (fill, False)):
        for sh in shapes:
            m = poly_mask(shape_pts(sh, sc), S, S)
            if m is None:
                continue
            y0, x0, inside = m
            c = edge if is_outline else rgb(FELT.get(shape_col(sh), shape_col(sh)))
            col[y0:y0 + inside.shape[0], x0:x0 + inside.shape[1]][inside] = c
            masks.append(m)
    if is_bg or not masks:
        continue
    gy0 = min(m[0] for m in masks); gx0 = min(m[1] for m in masks)
    gy1 = max(m[0] + m[2].shape[0] for m in masks); gx1 = max(m[1] + m[2].shape[1] for m in masks)
    g = np.zeros((gy1 - gy0, gx1 - gx0), bool)
    for y0, x0, inside in masks:
        g[y0 - gy0:y0 - gy0 + inside.shape[0], x0 - gx0:x0 - gx0 + inside.shape[1]] |= inside
    dep[gy0:gy1, gx0:gx1] += g

col = col.reshape(A, SS, A, SS, 3).mean(axis=(1, 3))
dep = np.minimum(dep.reshape(A, SS, A, SS).mean(axis=(1, 3)), 3.0)

# fibre field at atlas scale (tile upsampled 2x so strands match the plain felt on the board)
def up2(a):
    return blur(np.repeat(np.repeat(a, 2, 0), 2, 1), 1, 'wrap', passes=1)
alb2, fibh2 = up2(alb), up2(0.75 * fib + 1.0 * mid)

out_c = np.zeros_like(col); out_h = np.zeros_like(dep)
for k, (name, (x, y, w, h)) in enumerate(O.ATLAS_REGIONS.items()):
    C = col[y:y + h, x:x + w]; D = dep[y:y + h, x:x + w]
    Y, X = np.mgrid[0:h, 0:w].astype(np.float32)
    # 1. wobbly, hand-cut edges
    dx = 1.6 * fnoise(w, 3, 100 + k, h) + 2.2 * fnoise(w, 14, 200 + k, h)
    dy = 1.6 * fnoise(w, 3, 300 + k, h) + 2.2 * fnoise(w, 14, 400 + k, h)
    C = sample(C, X + dx, Y + dy, 'clamp'); D = sample(D, X + dx, Y + dy, 'clamp')
    # 2. fuzzy edges: smear colour along a tangled fibre flow
    ang = fnoise(w, 22, 500 + k, h) * math.pi * 1.3
    C = lic(C, ang, 7, 'clamp')
    D = lic(D, ang, 4, 'clamp')
    # 3. raised pieces: soft shadow on the felt underneath
    Dp = blur(D, 3)
    ao = 1.0 - 0.42 * np.clip(blur(D, 9) - Dp, 0, 0.8)
    C = C * ao[..., None] * (alb2[y:y + h, x:x + w, None] / 0.9) * 0.9
    out_c[y:y + h, x:x + w] = C
    out_h[y:y + h, x:x + w] = 7.0 * Dp + fibh2[y:y + h, x:x + w]

nrm_a, tilt_a = normal_from_height(out_h, 0.9)
save_png(out_c, os.path.join(OUT, "T_Felt_Ornament_Atlas.png"))
save_png(np.clip(out_h / max(out_h.max(), 1e-6), 0, 1), os.path.join(OUT, "T_Felt_Ornament_Atlas_Height.png"))
save_png(nrm_a, os.path.join(OUT, "T_Felt_Ornament_Atlas_Normal.png"))
stats["atlas"] = {"normal_mean_tilt_deg": round(tilt_a, 1), "max_depth": float(dep.max())}
print("FELT_TEX " + repr(stats))
