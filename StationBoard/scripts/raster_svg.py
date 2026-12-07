"""Rasterise the simple SVGs written by ornament_svg.py (polygon / circle / rect,
flat fills) to PNG with numpy, inside Blender's Python.  2x supersampled for
anti-aliasing.  Also turns *_Height.svg into a height PNG and an OpenGL-style
(+Y up, Unity/Blender) normal map.

usage: blender -b --factory-startup --python raster_svg.py -- <svg_dir> <png_dir>
"""
import bpy, numpy as np, re, os, sys, math

args = sys.argv[sys.argv.index('--') + 1:]
SVG_DIR, PNG_DIR = args[0], args[1]
SS = 2
os.makedirs(PNG_DIR, exist_ok=True)

def hex2rgb(h):
    h = h.lstrip('#')
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.uint8)

def parse(path):
    txt = open(path).read()
    W = float(re.search(r'<svg[^>]*width="([\d.]+)"', txt).group(1))
    H = float(re.search(r'<svg[^>]*height="([\d.]+)"', txt).group(1))
    shapes = []
    for m in re.finditer(r'<(polygon|circle|rect)\s([^>]*?)/>', txt):
        tag = m.group(1)
        a = dict(re.findall(r'([\w-]+)="([^"]*)"', m.group(2)))
        col = hex2rgb(a['fill'])
        if tag == 'polygon':
            pts = np.array([[float(v) for v in p.split(',')] for p in a['points'].split()])
            shapes.append(('poly', pts, col))
        elif tag == 'circle':
            shapes.append(('circle', (float(a['cx']), float(a['cy']), float(a['r'])), col))
        else:
            x, y, w, h = (float(a[k]) for k in ('x', 'y', 'width', 'height'))
            shapes.append(('poly', np.array([[x, y], [x + w, y], [x + w, y + h], [x, y + h]]), col))
    return W, H, shapes

def fill_poly(canvas, pts, col):
    """Non-zero winding scanline fill; pixel centres at +0.5."""
    Hc, Wc = canvas.shape[:2]
    x0 = max(int(math.floor(pts[:, 0].min())), 0); x1 = min(int(math.ceil(pts[:, 0].max())) + 1, Wc)
    y0 = max(int(math.floor(pts[:, 1].min())), 0); y1 = min(int(math.ceil(pts[:, 1].max())) + 1, Hc)
    if x1 <= x0 or y1 <= y0:
        return
    P = pts; Q = np.roll(pts, -1, axis=0)
    ya, yb, xa, xb = P[:, 1], Q[:, 1], P[:, 0], Q[:, 0]
    Y = (np.arange(y0, y1) + 0.5)[:, None]
    up = (ya <= Y) & (yb > Y)
    dn = (yb <= Y) & (ya > Y)
    mask = up | dn
    r_idx, e_idx = np.nonzero(mask)
    if r_idx.size == 0:
        return
    dy = (yb - ya)[e_idx]
    xs = xa[e_idx] + (Y[r_idx, 0] - ya[e_idx]) * (xb - xa)[e_idx] / dy
    d = np.where(up[r_idx, e_idx], 1, -1).astype(np.int32)
    w = x1 - x0
    col_i = np.clip(np.ceil(xs - 0.5).astype(np.int64) - x0, 0, w)
    diff = np.zeros((y1 - y0, w + 1), np.int32)
    np.add.at(diff, (r_idx, col_i), d)
    inside = np.cumsum(diff, axis=1)[:, :w] != 0
    canvas[y0:y1, x0:x1][inside] = col

def render(path, rw, rh):
    W, H, shapes = parse(path)
    sx, sy = rw * SS / W, rh * SS / H
    canvas = np.zeros((rh * SS, rw * SS, 3), np.uint8)
    for kind, data, col in shapes:
        if kind == 'poly':
            pts = data * np.array([sx, sy])
        else:
            cx, cy, r = data
            rp = r * sx
            n = int(np.clip(2 * math.pi * rp / 3, 16, 256))
            a = np.linspace(0, 2 * math.pi, n, endpoint=False)
            pts = np.stack([cx * sx + rp * np.cos(a), cy * sy + rp * np.sin(a)], 1)
        fill_poly(canvas, pts, col)
    img = canvas.reshape(rh, SS, rw, SS, 3).astype(np.float32).mean(axis=(1, 3)) / 255.0
    return img          # top-down rows, 0..1

def save_png(arr, path):
    """arr: (h, w, 3) float 0..1, top-down rows."""
    h, w = arr.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=False)
    rgba = np.ones((h, w, 4), np.float32)
    rgba[..., :3] = arr[::-1]
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)

def box_blur(a, r, axis):
    if r <= 0:
        return a
    pad = [(0, 0)] * a.ndim
    pad[axis] = (r + 1, r)
    p = np.pad(a, pad, mode='wrap')
    c = np.cumsum(p, axis=axis)
    n = a.shape[axis]
    hi = np.take(c, np.arange(2 * r + 1, 2 * r + 1 + n), axis=axis)
    lo = np.take(c, np.arange(0, n), axis=axis)
    return (hi - lo) / (2 * r + 1)

def blur(a, r, passes=3):
    for _ in range(passes):
        a = box_blur(box_blur(a, r, 0), r, 1)
    return a

def normal_from_height(h, strength):
    hb = h[::-1]                                     # bottom-up so +rows = +Y (OpenGL)
    dx = (np.roll(hb, -1, 1) - np.roll(hb, 1, 1)) * 0.5
    dy = (np.roll(hb, -1, 0) - np.roll(hb, 1, 0)) * 0.5
    n = np.stack([-dx * strength, -dy * strength, np.ones_like(hb)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return (n * 0.5 + 0.5)[::-1]                     # back to top-down

done = []
for line in open(os.path.join(SVG_DIR, "manifest.txt")):
    if not line.strip():
        continue
    name, rw, rh, hgt = line.split()
    rw, rh, hgt = int(rw), int(rh), int(hgt)
    col = render(os.path.join(SVG_DIR, name + ".svg"), rw, rh)
    save_png(col, os.path.join(PNG_DIR, name + ".png"))
    done.append(name)
    if hgt:
        h = render(os.path.join(SVG_DIR, name + "_Height.svg"), rw, rh)[..., 0]
        rad = max(1, int(round(1.5 * rw / 2048)))
        h = blur(h, rad)
        save_png(np.repeat(h[..., None], 3, -1), os.path.join(PNG_DIR, name + "_Height.png"))
        save_png(normal_from_height(h, 3.0), os.path.join(PNG_DIR, name + "_Normal.png"))
        done += [name + "_Height", name + "_Normal"]
print("RASTER_DONE " + " ".join(done))
