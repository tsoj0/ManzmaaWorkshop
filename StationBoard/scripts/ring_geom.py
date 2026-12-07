import math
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
