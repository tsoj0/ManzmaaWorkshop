using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Worn ground painted into the felt ground's colour map, and kept free of grass by FeltMeadow:
    ///   * brown trampled dirt inside the corral and lamb pen, and in a ring around the ger
    ///   * small dirt paths from the ger door (to the beating area, the pens and the trough)
    ///   * yellow straw under and around the animal shelter
    ///   * gray pebbly shore along the river (FeltMeadow scatters felt pebbles there)
    ///   * a footpath from the ger door round the side of the outhouses to their doors, and bare
    ///     ground (no grass) under the outhouses, where the floor and the pit are
    /// Everything is found from the scene by name, so moving a prop and re-running keeps it right.
    /// Tools/Manzmaa/Paint Felt Ground rebuilds the ground colour map and re-scatters the meadow.
    /// </summary>
    public static class FeltGroundPaint
    {
        public static readonly Color Dirt = new Color(0.66f, 0.52f, 0.38f);
        public static readonly Color Straw = new Color(0.91f, 0.80f, 0.50f);
        public static readonly Color Shore = new Color(0.58f, 0.62f, 0.66f);   // cool gray: reads as stone under the warm sun

        const float ShoreWidth = 1.1f;   // gray pebbles from the water edge out this far (m)
        const float PathHalfWidth = 0.45f;

        internal struct Box { public Vector2 c, ax, az; public float hx, hz; }

        public class Ctx
        {
            internal readonly List<Box> pens = new List<Box>();
            internal readonly List<Box> straw = new List<Box>();
            internal readonly List<Box> bareOnly = new List<Box>();   // no grass, no paint (under the outhouses)
            internal readonly List<(Vector2 c, float r)> gers = new List<(Vector2, float)>();
            internal readonly List<Vector2[]> paths = new List<Vector2[]>();
            internal System.Func<float, float, float> river;
        }

        public struct Mark { public Color colour; public float paint, bare, pebbles; }

        // ------------------------------------------------------------------ scene

        public static Ctx Context()
        {
            var c = new Ctx();
            var env = GameObject.Find("Environment");
            var outhouses = new List<Transform>();
            if (env != null)
                foreach (Transform t in env.transform)
                {
                    if (!t.gameObject.activeInHierarchy) continue;
                    if (t.name.StartsWith("SM_Corral") || t.name.StartsWith("SM_LambPen")) { if (TryBox(t, out var b)) c.pens.Add(b); }
                    else if (t.name.StartsWith("SM_Shelter")) { if (TryBox(t, out var b)) c.straw.Add(b); }
                    else if (t.name.StartsWith("SM_Outhouse")) { outhouses.Add(t); if (TryBox(t, out var b)) c.bareOnly.Add(b); }
                }

            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (!go.activeInHierarchy || !go.name.StartsWith("Ger_")) continue;
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
                c.gers.Add((new Vector2(bb.center.x, bb.center.z), Mathf.Max(bb.extents.x, bb.extents.z)));

                // paths start just outside the door
                Transform door = null;
                foreach (var tr in go.GetComponentsInChildren<Transform>()) if ((tr.name == "GER_Door_Frame" || tr.name == "GER_Door_Threshold")) { door = tr; break; }
                if (door == null) continue;
                var d0 = new Vector2(door.position.x, door.position.z);
                var f = new Vector2(door.forward.x, door.forward.z).normalized;
                var apron = d0 + f * 1.4f;
                c.paths.Add(new[] { d0, apron });
                AddPathTo(c, apron, f, "BeatingGroup");
                AddPathTo(c, apron, f, "Environment/SM_LambPen");
                AddPathTo(c, apron, f, "Environment/SM_Trough");
                AddOuthousePath(c, apron, f, outhouses);
            }
            c.river = FeltRiver.EdgeDistance();
            return c;
        }

        /// <summary>A gently curving path from the ger apron toward a target, stopping short of it.</summary>
        static void AddPathTo(Ctx c, Vector2 from, Vector2 leaveDir, string target)
        {
            var go = GameObject.Find(target);
            if (go == null) return;
            var rs = go.GetComponentsInChildren<Renderer>();
            Vector3 tp = go.transform.position; float rad = 1f;
            if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); tp = b.center; rad = Mathf.Min(b.extents.x, b.extents.z); }
            var to = new Vector2(tp.x, tp.z);
            to -= (to - from).normalized * (rad + 0.6f);

            // go around any ger in the way: bend the middle out sideways
            var mid = (from + to) * 0.5f + leaveDir * 1.5f;
            foreach (var g in c.gers)
            {
                var off = mid - g.c;
                if (off.magnitude < g.r + 2f) mid = g.c + off.normalized * (g.r + 2.2f);
            }
            var pts = new List<Vector2>();
            for (int i = 0; i <= 16; i++)
            {
                float t = i / 16f;
                var p = (1 - t) * (1 - t) * from + 2 * (1 - t) * t * mid + t * t * to;   // quadratic bezier
                pts.Add(p);
            }
            c.paths.Add(pts.ToArray());
        }

        /// <summary>From the ger apron, round the side of the outhouses (their doors face away from camp)
        /// and along the front past every door.</summary>
        static void AddOuthousePath(Ctx c, Vector2 from, Vector2 leaveDir, List<Transform> outhouses)
        {
            if (outhouses.Count == 0) return;
            Vector3 centre = Vector3.zero;
            foreach (var o in outhouses) centre += o.position;
            centre /= outhouses.Count;
            var t0 = outhouses[0];
            Vector2 fwd = new Vector2(t0.forward.x, t0.forward.z).normalized;   // door side
            Vector2 side = new Vector2(t0.right.x, t0.right.z).normalized;
            Vector2 P = new Vector2(centre.x, centre.z);

            float half = 0f;   // how far the row of outhouses reaches sideways from its centre
            foreach (var o in outhouses) half = Mathf.Max(half, Mathf.Abs(Vector2.Dot(new Vector2(o.position.x, o.position.z) - P, side)));
            half += 0.7f;
            const float FrontOut = 1.5f;   // the path runs this far in front of the doors

            float s = Mathf.Sign(Vector2.Dot(from - P, side));   // go round the end nearer to camp
            if (s == 0f) s = 1f;
            Vector2 sidePt = P + side * s * (half + 1.0f);
            Vector2 corner = sidePt + fwd * FrontOut;
            Vector2 farEnd = P + fwd * FrontOut - side * s * (half - 0.4f);

            // ger apron -> beside the outhouses, going round the corral and pens (their fences are solid)
            var pts = Route(from + leaveDir * 1.5f, sidePt, c.pens, 1.3f);
            pts.Insert(0, from);
            pts = Smooth(Densify(pts, 1.2f), 3);   // short steps first, so rounding only softens the corners
            // round the corner, then along the doors
            for (int i = 1; i <= 6; i++)
            {
                float t = i / 6f;
                pts.Add((1 - t) * (1 - t) * sidePt + 2 * (1 - t) * t * (sidePt + fwd * FrontOut) + t * t * (corner - side * s * 0.6f));
            }
            pts.Add(farEnd);
            c.paths.Add(pts.ToArray());
        }

        /// <summary>A polyline from a to b that steps round every box in the way (padded), by its corners
        /// on whichever side is shorter.</summary>
        static List<Vector2> Route(Vector2 a, Vector2 b, List<Box> boxesIn, float pad)
        {
            // Pens that touch (the corral and the lamb pen) leave no way between them: walk round them
            // as one. Each padded pen becomes a world-aligned rectangle; overlapping ones are merged.
            var rects = new List<Rect>();
            foreach (var bx in boxesIn)
            {
                float ex = Mathf.Abs(bx.ax.x) * bx.hx + Mathf.Abs(bx.az.x) * bx.hz + pad;
                float ez = Mathf.Abs(bx.ax.y) * bx.hx + Mathf.Abs(bx.az.y) * bx.hz + pad;
                rects.Add(Rect.MinMaxRect(bx.c.x - ex, bx.c.y - ez, bx.c.x + ex, bx.c.y + ez));
            }
            for (bool merged = true; merged;)
            {
                merged = false;
                for (int i = 0; i < rects.Count && !merged; i++)
                    for (int j = i + 1; j < rects.Count && !merged; j++)
                        if (rects[i].Overlaps(rects[j]))
                        {
                            var u = Rect.MinMaxRect(Mathf.Min(rects[i].xMin, rects[j].xMin), Mathf.Min(rects[i].yMin, rects[j].yMin),
                                                    Mathf.Max(rects[i].xMax, rects[j].xMax), Mathf.Max(rects[i].yMax, rects[j].yMax));
                            rects.RemoveAt(j); rects[i] = u; merged = true;
                        }
            }
            var boxes = new List<Box>();
            foreach (var r in rects)
                boxes.Add(new Box { c = r.center, ax = Vector2.right, az = Vector2.up, hx = r.width * 0.5f, hz = r.height * 0.5f });
            pad = 0f;

            var pts = new List<Vector2> { a, b };
            for (int pass = 0; pass < 6; pass++)
            {
                bool changed = false;
                for (int i = 0; i < pts.Count - 1 && !changed; i++)
                    foreach (var box in boxes)
                    {
                        if (!SegHitsBox(pts[i], pts[i + 1], box, pad)) continue;
                        float hx = box.hx + pad, hz = box.hz + pad;
                        var k = new[] { box.c + box.ax * hx + box.az * hz, box.c - box.ax * hx + box.az * hz,
                                        box.c - box.ax * hx - box.az * hz, box.c + box.ax * hx - box.az * hz };
                        // the two ways round: corners on each side of the line through the box
                        Vector2 dir = (pts[i + 1] - pts[i]).normalized, n = new Vector2(-dir.y, dir.x);
                        var left = new List<Vector2>(); var right = new List<Vector2>();
                        foreach (var q in k) (Vector2.Dot(q - box.c, n) >= 0f ? left : right).Add(q);
                        List<Vector2> Order(List<Vector2> side) { side.Sort((u, v) => Vector2.Dot(u - pts[i], dir).CompareTo(Vector2.Dot(v - pts[i], dir))); return side; }
                        float Len(List<Vector2> side) { float l = 0f; var prev = pts[i]; foreach (var q in side) { l += (q - prev).magnitude; prev = q; } return l + (pts[i + 1] - prev).magnitude; }
                        var way = Len(Order(left)) <= Len(Order(right)) ? left : right;
                        pts.InsertRange(i + 1, way);
                        changed = true;
                        break;
                    }
                if (!changed) break;
            }
            return pts;
        }

        static bool SegHitsBox(Vector2 a, Vector2 b, Box box, float pad)
        {
            // slab test in the box's own axes, shrunk a little so a path along a corner doesn't re-trigger
            Vector2 la = new Vector2(Vector2.Dot(a - box.c, box.ax), Vector2.Dot(a - box.c, box.az));
            Vector2 lb = new Vector2(Vector2.Dot(b - box.c, box.ax), Vector2.Dot(b - box.c, box.az));
            float hx = box.hx + pad - 0.05f, hz = box.hz + pad - 0.05f;
            float t0 = 0f, t1 = 1f; Vector2 d = lb - la;
            for (int ax = 0; ax < 2; ax++)
            {
                float p = ax == 0 ? la.x : la.y, dd = ax == 0 ? d.x : d.y, h = ax == 0 ? hx : hz;
                if (Mathf.Abs(dd) < 1e-6f) { if (p < -h || p > h) return false; continue; }
                float u0 = (-h - p) / dd, u1 = (h - p) / dd;
                if (u0 > u1) { var tmp = u0; u0 = u1; u1 = tmp; }
                t0 = Mathf.Max(t0, u0); t1 = Mathf.Min(t1, u1);
                if (t0 > t1) return false;
            }
            return true;
        }

        static List<Vector2> Densify(List<Vector2> pts, float step)
        {
            var o = new List<Vector2> { pts[0] };
            for (int i = 0; i < pts.Count - 1; i++)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((pts[i + 1] - pts[i]).magnitude / step));
                for (int k = 1; k <= n; k++) o.Add(Vector2.Lerp(pts[i], pts[i + 1], k / (float)n));
            }
            return o;
        }

        /// <summary>Chaikin corner cutting: rounds the corners, keeps both ends.</summary>
        static List<Vector2> Smooth(List<Vector2> pts, int passes)
        {
            for (int p = 0; p < passes; p++)
            {
                var o = new List<Vector2> { pts[0] };
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    o.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.25f));
                    o.Add(Vector2.Lerp(pts[i], pts[i + 1], 0.75f));
                }
                o.Add(pts[pts.Count - 1]);
                pts = o;
            }
            return pts;
        }

        static bool TryBox(Transform t, out Box b)
        {
            b = default;
            var mf = t.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return false;
            var lb = mf.sharedMesh.bounds; var tr = mf.transform;
            var c3 = tr.TransformPoint(lb.center);
            var ax3 = tr.TransformVector(new Vector3(lb.extents.x, 0, 0));
            var az3 = tr.TransformVector(new Vector3(0, 0, lb.extents.z));
            b.c = new Vector2(c3.x, c3.z);
            b.hx = new Vector2(ax3.x, ax3.z).magnitude; b.hz = new Vector2(az3.x, az3.z).magnitude;
            b.ax = new Vector2(ax3.x, ax3.z) / Mathf.Max(b.hx, 1e-4f); b.az = new Vector2(az3.x, az3.z) / Mathf.Max(b.hz, 1e-4f);
            return true;
        }

        // ------------------------------------------------------------------ sampling

        static float BoxSd(Box b, Vector2 p, float pad)
        {
            var d = p - b.c;
            var q = new Vector2(Mathf.Abs(Vector2.Dot(d, b.ax)) - (b.hx + pad), Mathf.Abs(Vector2.Dot(d, b.az)) - (b.hz + pad));
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f);
        }

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (a + ab * t - p).magnitude;
        }

        /// <summary>1 inside, 0 outside, a soft wobbly felt edge in between.</summary>
        static float Inside(float sd, float soft, float x, float z, float seed)
        {
            float wob = (Mathf.PerlinNoise(x * 0.9f + seed, z * 0.9f - seed) - 0.5f) * 0.6f;
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-soft, soft, sd + wob));
        }

        public static Mark Sample(Ctx c, float x, float z)
        {
            var m = new Mark { colour = Color.clear };
            var p = new Vector2(x, z);
            void Lay(Color col, float w, bool bare = true)
            {
                if (w <= 0f) return;
                m.colour = m.paint <= 0f ? col : Color.Lerp(m.colour, col, w);
                m.paint = Mathf.Max(m.paint, w);
                if (bare) m.bare = Mathf.Max(m.bare, w);
            }

            // trampled ring round each ger (half dirt), bare right next to the wall
            foreach (var g in c.gers)
            {
                float d = (p - g.c).magnitude - g.r;
                if (d > 3f) continue;
                float w = Inside(d - 1.1f, 0.7f, x, z, 3.1f) * 0.65f;
                Lay(Dirt, w, false);
                m.bare = Mathf.Max(m.bare, Inside(d - 0.5f, 0.3f, x, z, 3.1f));
            }

            // dirt paths
            foreach (var path in c.paths)
            {
                float best = float.MaxValue;
                for (int i = 0; i < path.Length - 1; i++) best = Mathf.Min(best, SegDist(p, path[i], path[i + 1]));
                if (best > 2f) continue;
                Lay(Dirt, Inside(best - PathHalfWidth, 0.25f, x, z, 7.7f));
            }

            foreach (var b in c.pens) Lay(Dirt, Inside(BoxSd(b, p, -0.15f), 0.5f, x, z, 11.3f));
            foreach (var b in c.straw) Lay(Straw, Inside(BoxSd(b, p, 1.8f), 1.0f, x, z, 17.9f));
            foreach (var b in c.bareOnly) m.bare = Mathf.Max(m.bare, Inside(BoxSd(b, p, 0.15f), 0.2f, x, z, 29.3f));

            if (c.river != null)
            {
                float e = c.river(x, z);
                if (e < ShoreWidth + 2f)
                {
                    float w = Inside(e - ShoreWidth, 0.35f, x, z, 23.5f);
                    // pebbly speckle in the paint itself
                    float speck = Mathf.PerlinNoise(x * 3.1f + 5f, z * 3.1f + 9f);
                    Lay(Shore * Mathf.Lerp(0.86f, 1.12f, speck), w);
                    if (e > -0.05f) m.pebbles = w;
                }
            }
            return m;
        }

        // ------------------------------------------------------------------ colour map

        /// <summary>Called by FeltEverything while it bakes the ground colour map.</summary>
        public static void Paint(Color32[] px, int n, float minX, float minZ, float maxX, float maxZ)
        {
            var c = Context();
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float wx = minX + (x + 0.5f) / n * (maxX - minX), wz = minZ + (y + 0.5f) / n * (maxZ - minZ);
                if (!Near(c, wx, wz)) continue;
                var m = Sample(c, wx, wz);
                if (m.paint <= 0f) continue;
                Color baseCol = px[y * n + x];
                px[y * n + x] = Color.Lerp(baseCol, m.colour, m.paint);
            }
        }

        /// <summary>Cheap reject for the 1M colour-map pixels: only test near something painted.</summary>
        static bool Near(Ctx c, float x, float z)
        {
            var p = new Vector2(x, z);
            foreach (var g in c.gers) if ((p - g.c).sqrMagnitude < (g.r + 18f) * (g.r + 18f)) return true;
            foreach (var b in c.pens) if ((p - b.c).sqrMagnitude < 15f * 15f) return true;
            foreach (var b in c.straw) if ((p - b.c).sqrMagnitude < 12f * 12f) return true;
            foreach (var b in c.bareOnly) if ((p - b.c).sqrMagnitude < 4f * 4f) return true;
            foreach (var path in c.paths)
                for (int i = 0; i < path.Length - 1; i++)
                    if (SegDist(p, path[i], path[i + 1]) < 2f) return true;
            return c.river != null && c.river(x, z) < ShoreWidth + 2f;
        }

        [MenuItem("Tools/Manzmaa/Paint Felt Ground")]
        public static void PaintMenu()
        {
            var log = new System.Text.StringBuilder();
            var build = typeof(FeltEverything).GetMethod("BuildGround", BindingFlags.NonPublic | BindingFlags.Static);
            if (build != null) build.Invoke(null, new object[] { log }); else log.AppendLine("BuildGround not found");
            log.AppendLine(FeltMeadow.Scatter());
            log.AppendLine(OuthousePits.Build());
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("[FeltGroundPaint] " + log);
        }
    }
}
