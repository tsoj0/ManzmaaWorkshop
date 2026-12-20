using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Build Felt River: a small stream from a spring in the west hills, through the
    /// valley ~35 m south of the camp, then south-east off the map edge.
    ///   1. carves a shallow channel into the terrain (only where the river runs; safe to re-run:
    ///      the water level comes from the ground 6 m either side, outside the carve)
    ///   2. rebuilds the visible FeltGround and matches the terrain back to it
    ///   3. lays a felt water ribbon (Manzmaa/FeltWater) along the channel
    ///   4. blocks the water for the sheep NavMesh (NavMeshModifierVolumes under Terrain_Tiles),
    ///      re-scatters the meadow (no grass in the water, lusher on the banks) and re-bakes the NavMesh.
    /// </summary>
    public static class FeltRiver
    {
        const string ObjName = "FeltRiver";
        const string Dir = "Assets/Manzmaa/Art/River";
        const float Step = 0.5f;          // path sample spacing (m)
        const float BankSample = 6f;      // where the natural ground level is read, either side
        const float BankBlend = 3f;       // carve fades back into the meadow over this distance

        // Control points (x, z), spring first. Kept well clear of the camp and props.
        static readonly Vector2[] Ctrl =
        {
            new Vector2(-86f, -33f), new Vector2(-72f, -39f), new Vector2(-54f, -44f), new Vector2(-34f, -40f),
            new Vector2(-14f, -35f), new Vector2(4f, -35f), new Vector2(20f, -41f), new Vector2(34f, -52f),
            new Vector2(46f, -65f), new Vector2(58f, -79f), new Vector2(71f, -92f), new Vector2(84f, -108f),
        };

        /// <summary>Half width of the water at distance s (m) from the spring.</summary>
        internal static float HalfWidth(float s) => Mathf.Lerp(0.9f, 1.7f, Mathf.SmoothStep(0f, 1f, s / 45f));
        static float Depth(float s) => Mathf.Lerp(0.2f, 0.32f, Mathf.SmoothStep(0f, 1f, s / 45f));

        public struct PathPt { public Vector2 p, n; public float s; }

        /// <summary>The river centre line, every 0.5 m (Catmull-Rom through the control points).</summary>
        public static List<PathPt> Path()
        {
            var raw = new List<Vector2>();
            for (int i = 0; i < Ctrl.Length - 1; i++)
            {
                Vector2 p0 = Ctrl[Mathf.Max(i - 1, 0)], p1 = Ctrl[i], p2 = Ctrl[i + 1], p3 = Ctrl[Mathf.Min(i + 2, Ctrl.Length - 1)];
                for (int k = 0; k < 40; k++)
                {
                    float t = k / 40f, t2 = t * t, t3 = t2 * t;
                    raw.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            raw.Add(Ctrl[Ctrl.Length - 1]);

            // resample evenly
            var pts = new List<PathPt>();
            float s = 0f, next = 0f;
            for (int i = 0; i < raw.Count - 1; i++)
            {
                float len = Vector2.Distance(raw[i], raw[i + 1]);
                while (next <= s + len)
                {
                    var p = Vector2.Lerp(raw[i], raw[i + 1], (next - s) / Mathf.Max(len, 1e-5f));
                    pts.Add(new PathPt { p = p, s = next });
                    next += Step;
                }
                s += len;
            }
            for (int i = 0; i < pts.Count; i++)
            {
                var d = pts[Mathf.Min(i + 1, pts.Count - 1)].p - pts[Mathf.Max(i - 1, 0)].p;
                var pt = pts[i]; pt.n = new Vector2(-d.y, d.x).normalized; pts[i] = pt;
            }
            return pts;
        }

        /// <summary>
        /// For the meadow: returns a function giving how far (m) a point is outside the water edge
        /// (negative = in the water), or null when the scene has no river.
        /// </summary>
        public static System.Func<float, float, float> EdgeDistance()
        {
            if (GameObject.Find(ObjName) == null) return null;
            var pts = Path();
            var grid = Bucket(pts);
            return (x, z) =>
            {
                float best = float.MaxValue; float hw = 1f;
                var key = new Vector2Int(Mathf.FloorToInt(x / 4f), Mathf.FloorToInt(z / 4f));
                for (int dz = -2; dz <= 2; dz++)
                for (int dx = -2; dx <= 2; dx++)
                    if (grid.TryGetValue(new Vector2Int(key.x + dx, key.y + dz), out var list))
                        foreach (int i in list)
                        {
                            float d = (pts[i].p - new Vector2(x, z)).sqrMagnitude;
                            if (d < best) { best = d; hw = HalfWidth(pts[i].s); }
                        }
                return best == float.MaxValue ? 999f : Mathf.Sqrt(best) - hw;
            };
        }

        static Dictionary<Vector2Int, List<int>> Bucket(List<PathPt> pts)
        {
            var grid = new Dictionary<Vector2Int, List<int>>();
            for (int i = 0; i < pts.Count; i++)
            {
                var k = new Vector2Int(Mathf.FloorToInt(pts[i].p.x / 4f), Mathf.FloorToInt(pts[i].p.y / 4f));
                if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                l.Add(i);
            }
            return grid;
        }

        static float Ground(Terrain[] ts, float x, float z)
        {
            foreach (var t in ts)
            {
                var o = t.GetPosition(); var s = t.terrainData.size;
                if (x >= o.x && x <= o.x + s.x && z >= o.z && z <= o.z + s.z) return t.SampleHeight(new Vector3(x, 0f, z)) + o.y;
            }
            return float.NaN;
        }

        [MenuItem("Tools/Manzmaa/Build Felt River")]
        public static void BuildMenu() => Debug.Log("[FeltRiver] " + Build());

        public static string Build()
        {
            var log = new StringBuilder();
            var terrains = Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude);
            var pts = Path();
            log.AppendLine(EnsureHeadroom(terrains, 1f));

            // ---- water level: natural ground either side, only ever going down from the spring
            var level = new float[pts.Count];
            float run = float.MaxValue;
            for (int i = 0; i < pts.Count; i++)
            {
                float best = float.MaxValue;
                foreach (float side in new[] { -1f, 1f })
                {
                    var q = pts[i].p + pts[i].n * side * BankSample;
                    float g = Ground(terrains, q.x, q.y);
                    if (!float.IsNaN(g)) best = Mathf.Min(best, g);
                }
                if (best == float.MaxValue) best = run == float.MaxValue ? 0f : run + 0.18f;
                run = Mathf.Min(run, best - 0.18f);
                level[i] = run;
            }
            // soften the steps a little (keeps it monotonic: average then re-min)
            for (int pass = 0; pass < 3; pass++)
            for (int i = 1; i < pts.Count - 1; i++)
                level[i] = Mathf.Min(level[i - 1], (level[i - 1] + level[i] + level[i + 1]) / 3f);

            // ---- carve
            var grid = Bucket(pts);
            int carved = 0;
            foreach (var t in terrains)
            {
                var td = t.terrainData; Vector3 o = t.GetPosition(), size = td.size;
                int res = td.heightmapResolution;
                float[,] h = null;
                for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float wx = o.x + size.x * x / (res - 1), wz = o.z + size.z * y / (res - 1);
                    var key = new Vector2Int(Mathf.FloorToInt(wx / 4f), Mathf.FloorToInt(wz / 4f));
                    float best = float.MaxValue; int bi = -1;
                    for (int dz = -2; dz <= 2; dz++)
                    for (int dx = -2; dx <= 2; dx++)
                        if (grid.TryGetValue(new Vector2Int(key.x + dx, key.y + dz), out var list))
                            foreach (int i in list)
                            {
                                float d2 = (pts[i].p - new Vector2(wx, wz)).sqrMagnitude;
                                if (d2 < best) { best = d2; bi = i; }
                            }
                    if (bi < 0) continue;
                    float d = Mathf.Sqrt(best);
                    float hw = HalfWidth(pts[bi].s), e = hw * 1.25f;
                    if (d > e + BankBlend) continue;

                    if (h == null) { Undo.RegisterCompleteObjectUndo(td, "Build Felt River"); h = td.GetHeights(0, 0, res, res); }
                    float ws = level[bi], bed = ws - Depth(pts[bi].s), top = ws + 0.16f;
                    float orig = h[y, x] * size.y + o.y;
                    float target = d < e ? bed + (top - bed) * (d / e) * (d / e) : top;
                    float nh = d < e ? target : Mathf.Min(orig, Mathf.Lerp(target, orig, Mathf.SmoothStep(0f, 1f, (d - e) / BankBlend)));
                    h[y, x] = Mathf.Clamp01((nh - o.y) / size.y);
                    carved++;
                }
                if (h != null) { td.SetHeights(0, 0, h); EditorUtility.SetDirty(td); }
            }
            log.AppendLine($"carved {carved:N0} height samples");

            // ---- visible ground follows, then the terrain matches the ground exactly
            var build = typeof(FeltEverything).GetMethod("BuildGround", BindingFlags.NonPublic | BindingFlags.Static);
            if (build != null) build.Invoke(null, new object[] { log }); else log.AppendLine("  BuildGround not found");
            log.AppendLine("  " + FeltRelief.MatchTerrainToGround());

            // ---- water ribbon
            var root = GameObject.Find(ObjName);
            if (root == null) { root = new GameObject(ObjName); Undo.RegisterCreatedObjectUndo(root, "Build Felt River"); }
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var mesh = WaterMesh(pts, level);
            EnsureFolder(Dir);
            string meshPath = Dir + "/River_Water.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                existing.Clear(); existing.SetVertices(mesh.vertices); existing.SetNormals(mesh.normals);
                existing.SetUVs(0, mesh.uv); existing.SetTriangles(mesh.triangles, 0); existing.RecalculateBounds();
                existing.UploadMeshData(false); EditorUtility.SetDirty(existing); Object.DestroyImmediate(mesh); mesh = existing;
            }
            else AssetDatabase.CreateAsset(mesh, meshPath);
            var mf = root.GetComponent<MeshFilter>(); if (mf == null) mf = root.AddComponent<MeshFilter>();
            var mr = root.GetComponent<MeshRenderer>(); if (mr == null) mr = root.AddComponent<MeshRenderer>();
            mf.sharedMesh = mesh;
            mr.sharedMaterial = WaterMaterial();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveGI = ReceiveGI.LightProbes;
            log.AppendLine($"  water: {mesh.vertexCount} verts, {mesh.triangles.Length / 3} tris, {pts[pts.Count - 1].s:F0} m long");

            // ---- keep the sheep out of the water
            log.AppendLine("  " + NavBlock(pts));

            // ---- grass and navmesh
            log.AppendLine("  " + FeltMeadow.Scatter());
            log.AppendLine("  " + BakeNavMesh());

            EditorSceneManager.MarkSceneDirty(root.scene);
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        /// <summary>
        /// A heightmap can't go below 0, and the valley floor sits right on it, so nothing could be dug
        /// there. Lift every heightmap and lower every tile by the same amount: the surface stays exactly
        /// where it is, but there's room to carve below it.
        /// </summary>
        static string EnsureHeadroom(Terrain[] terrains, float need)
        {
            float min = float.MaxValue;
            foreach (var t in terrains)
            {
                var td = t.terrainData; int res = td.heightmapResolution;
                var h = td.GetHeights(0, 0, res, res);
                foreach (var v in h) min = Mathf.Min(min, v * td.size.y);
            }
            if (min >= need) return $"headroom ok ({min:F2} m)";
            float shift = need - min;
            foreach (var t in terrains)
            {
                var td = t.terrainData; int res = td.heightmapResolution;
                Undo.RegisterCompleteObjectUndo(td, "Build Felt River");
                Undo.RecordObject(t.transform, "Build Felt River");
                var h = td.GetHeights(0, 0, res, res);
                float add = shift / td.size.y;
                for (int y = 0; y < res; y++) for (int x = 0; x < res; x++) h[y, x] = Mathf.Clamp01(h[y, x] + add);
                td.SetHeights(0, 0, h);
                t.transform.position -= new Vector3(0f, shift, 0f);
                EditorUtility.SetDirty(td);
            }
            return $"headroom: lifted heightmaps and lowered tiles by {shift:F2} m (surface unchanged)";
        }

        static Mesh WaterMesh(List<PathPt> pts, float[] level)
        {
            const int Across = 5;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i < pts.Count; i++)
            {
                float hw = HalfWidth(pts[i].s) * 1.06f;     // edges tuck under the banks
                for (int a = 0; a < Across; a++)
                {
                    float f = a / (Across - 1f);
                    var q = pts[i].p + pts[i].n * Mathf.Lerp(-hw, hw, f);
                    v.Add(new Vector3(q.x, level[i], q.y));
                    n.Add(Vector3.up);
                    uv.Add(new Vector2(pts[i].s, f));
                }
                if (i == 0) continue;
                int r0 = (i - 1) * Across, r1 = i * Across;
                for (int a = 0; a < Across - 1; a++)
                {
                    tri.Add(r0 + a); tri.Add(r1 + a); tri.Add(r0 + a + 1);
                    tri.Add(r0 + a + 1); tri.Add(r1 + a); tri.Add(r1 + a + 1);
                }
            }
            var m = new Mesh { name = "River_Water", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            // fix winding so the top faces up
            var t = m.triangles;
            var vv = m.vertices;
            var c = Vector3.Cross(vv[t[1]] - vv[t[0]], vv[t[2]] - vv[t[0]]);
            if (c.y < 0f) { for (int k = 0; k < t.Length; k += 3) (t[k + 1], t[k + 2]) = (t[k + 2], t[k + 1]); m.triangles = t; }
            m.RecalculateBounds();
            return m;
        }

        static Material WaterMaterial()
        {
            string path = Dir + "/River_FeltWater.mat";
            var sh = Shader.Find("Manzmaa/FeltWater");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            if (sh != null && mat.shader != sh) mat.shader = sh;
            mat.SetTexture("_FeltDetail", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LivingGer/Textures/T_Felt_Detail.png"));
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Not-walkable boxes along the water, children of the NavMeshSurface (it collects children only).</summary>
        static string NavBlock(List<PathPt> pts)
        {
            var surfaceGo = GameObject.Find("Terrain_Tiles");
            if (surfaceGo == null) return "no Terrain_Tiles: navmesh block skipped";
            var old = surfaceGo.transform.Find("FeltRiver_NavBlock");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var parent = new GameObject("FeltRiver_NavBlock");
            Undo.RegisterCreatedObjectUndo(parent, "Build Felt River");
            parent.transform.SetParent(surfaceGo.transform, false);
            int notWalkable = 1;   // built-in area
            int count = 0;
            const int Every = 8;   // one box per 4 m
            for (int i = 0; i < pts.Count - 1; i += Every)
            {
                int j = Mathf.Min(i + Every, pts.Count - 1);
                var a = pts[i].p; var b = pts[j].p;
                var mid = (a + b) * 0.5f; var dir = b - a;
                float hw = Mathf.Max(HalfWidth(pts[i].s), HalfWidth(pts[j].s));
                var go = new GameObject("Block_" + count);
                go.transform.SetParent(parent.transform, false);
                go.transform.position = new Vector3(mid.x, 0f, mid.y);
                go.transform.rotation = Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y));
                var vol = go.AddComponent<NavMeshModifierVolume>();
                vol.size = new Vector3(hw * 2f + 0.4f, 30f, dir.magnitude + 1f);
                vol.center = Vector3.zero;
                vol.area = notWalkable;
                count++;
            }
            return $"{count} not-walkable volumes over the water";
        }

        internal static string BakeNavMesh()
        {
            var surfaceGo = GameObject.Find("Terrain_Tiles");
            var surf = surfaceGo != null ? surfaceGo.GetComponent<NavMeshSurface>() : null;
            if (surf == null) return "no NavMeshSurface";
            System.Type mgr = null;
            foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = asm.GetType("Unity.AI.Navigation.Editor.NavMeshAssetManager");
                if (t != null) { mgr = t; break; }
            }
            if (mgr == null) return "NavMeshAssetManager not found: bake the NavMesh by hand";
            const BindingFlags F = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.FlattenHierarchy;
            var inst = mgr.GetMethod("get_instance", F)?.Invoke(null, null);
            var start = mgr.GetMethod("StartBakingSurfaces", F);
            if (inst == null || start == null) return "NavMesh bake API not found: bake by hand";
            start.Invoke(inst, new object[] { new Object[] { surf } });
            return "NavMesh bake started";
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int cut = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, cut));
            AssetDatabase.CreateFolder(path.Substring(0, cut), path.Substring(cut + 1));
        }
    }
}
