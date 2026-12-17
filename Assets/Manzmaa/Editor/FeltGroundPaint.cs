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
            if (env != null)
                foreach (Transform t in env.transform)
                {
                    if (!t.gameObject.activeInHierarchy) continue;
                    if (t.name.StartsWith("SM_Corral") || t.name.StartsWith("SM_LambPen")) { if (TryBox(t, out var b)) c.pens.Add(b); }
                    else if (t.name.StartsWith("SM_Shelter")) { if (TryBox(t, out var b)) c.straw.Add(b); }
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
                foreach (var tr in go.GetComponentsInChildren<Transform>()) if (tr.name == "GER_Door_Frame") { door = tr; break; }
                if (door == null) continue;
                var d0 = new Vector2(door.position.x, door.position.z);
                var f = new Vector2(door.forward.x, door.forward.z).normalized;
                var apron = d0 + f * 1.4f;
                c.paths.Add(new[] { d0, apron });
                AddPathTo(c, apron, f, "BeatingGroup");
                AddPathTo(c, apron, f, "Environment/SM_LambPen");
                AddPathTo(c, apron, f, "Environment/SM_Trough");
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
            return c.river != null && c.river(x, z) < ShoreWidth + 2f;
        }

        [MenuItem("Tools/Manzmaa/Paint Felt Ground")]
        public static void PaintMenu()
        {
            var log = new System.Text.StringBuilder();
            var build = typeof(FeltEverything).GetMethod("BuildGround", BindingFlags.NonPublic | BindingFlags.Static);
            if (build != null) build.Invoke(null, new object[] { log }); else log.AppendLine("BuildGround not found");
            log.AppendLine(FeltMeadow.Scatter());
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log("[FeltGroundPaint] " + log);
        }
    }
}
