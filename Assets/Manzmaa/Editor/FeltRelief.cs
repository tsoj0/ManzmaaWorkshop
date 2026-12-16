using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Roll Meadow Ground: gives the flat play area soft, rolling felt mounds.
    /// Bumps only go up (the terrain cannot go below its base), are computed in world space so tiles
    /// match at their edges, and fade to zero near everything that must stay level: the gers, the
    /// beating and felting areas, the shearing field and the footprint of every Environment prop.
    /// Then it rebuilds the FeltGround meshes (Felt Everything's ground step) and re-scatters the
    /// meadow grass. Run it on the original heights only once: it adds to what is there.
    /// Re-bake lighting and the NavMesh afterwards.
    /// </summary>
    public static class FeltRelief
    {
        const float Amplitude = 0.55f;   // m, tallest mound
        const float Fade = 6f;           // m, from a kept-flat zone to full height

        struct Zone { public Vector2 c; public float r; public Rect rect; public bool circle; }

        [MenuItem("Tools/Manzmaa/Roll Meadow Ground")]
        public static string Roll()
        {
            var log = new StringBuilder("[FeltRelief]\n");
            var zones = FlatZones(log);
            int tiles = 0;
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
            {
                var td = t.terrainData;
                Undo.RegisterCompleteObjectUndo(td, "Roll Meadow Ground");
                int res = td.heightmapResolution;
                var h = td.GetHeights(0, 0, res, res);
                Vector3 o = t.transform.position, s = td.size;
                for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float wx = o.x + s.x * x / (res - 1), wz = o.z + s.z * y / (res - 1);
                    float add = Bump(wx, wz) * Amplitude * Weight(zones, wx, wz);
                    if (add <= 0f) continue;
                    h[y, x] = Mathf.Clamp01(h[y, x] + add / s.y);
                }
                td.SetHeights(0, 0, h);
                EditorUtility.SetDirty(td);
                tiles++;
            }
            log.AppendLine($"  rolled {tiles} terrain tiles (max {Amplitude} m)");

            // Rebuild the visible felt ground from the new heights (FeltEverything.BuildGround is private).
            var build = typeof(FeltEverything).GetMethod("BuildGround", BindingFlags.NonPublic | BindingFlags.Static);
            if (build != null) build.Invoke(null, new object[] { log });
            else log.AppendLine("  FeltEverything.BuildGround not found: ground mesh NOT rebuilt");

            log.AppendLine("  " + MatchTerrainToGround());
            log.AppendLine("  " + FeltMeadow.Scatter());   // BuildGround hides terrain details; this turns them back on
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Debug.Log(log);
            return log.ToString();
        }

        /// <summary>
        /// Tools/Manzmaa/Match Terrain To Felt Ground: the visible ground is a ~1 m FeltGround mesh
        /// built from the terrain, so on mounds the two drift apart (grass floating or buried, props and
        /// sheep off the surface you see). This rewrites every terrain height to the exact surface of
        /// its FeltGround tile (same triangle split as the mesh), so everything stands on what you see.
        /// Re-bake the NavMesh and re-scatter the meadow afterwards.
        /// </summary>
        [MenuItem("Tools/Manzmaa/Match Terrain To Felt Ground")]
        public static string MatchTerrainToGround()
        {
            var root = GameObject.Find("FeltGround");
            if (root == null) return "no FeltGround";
            var tiles = root.GetComponentsInChildren<MeshFilter>();
            int matched = 0; float maxFix = 0f;
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
            {
                var td = t.terrainData; Vector3 o = t.transform.position, s = td.size;
                Mesh mesh = null;
                foreach (var mf in tiles)
                {
                    var b = mf.sharedMesh.bounds;   // tiles are in world space (root at origin)
                    if (Mathf.Abs(b.min.x - o.x) < 0.01f && Mathf.Abs(b.min.z - o.z) < 0.01f) { mesh = mf.sharedMesh; break; }
                }
                if (mesh == null) continue;
                var v = mesh.vertices;
                int n = Mathf.RoundToInt(Mathf.Sqrt(v.Length));
                Undo.RegisterCompleteObjectUndo(td, "Match Terrain To Felt Ground");
                int res = td.heightmapResolution;
                var h = td.GetHeights(0, 0, res, res);
                for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    float fx = (float)x / (res - 1) * (n - 1), fz = (float)y / (res - 1) * (n - 1);
                    int ix = Mathf.Min((int)fx, n - 2), iz = Mathf.Min((int)fz, n - 2);
                    float u = fx - ix, w = fz - iz;
                    float a = v[iz * n + ix].y, bb = v[iz * n + ix + 1].y, c = v[(iz + 1) * n + ix].y, d = v[(iz + 1) * n + ix + 1].y;
                    // same split as FeltEverything.BuildGround: triangles (a,c,b) and (b,c,d)
                    float wy = u + w <= 1f ? a + (bb - a) * u + (c - a) * w
                                           : d + (c - d) * (1f - u) + (bb - d) * (1f - w);
                    float nh = Mathf.Clamp01((wy - o.y) / s.y);
                    maxFix = Mathf.Max(maxFix, Mathf.Abs(nh - h[y, x]) * s.y);
                    h[y, x] = nh;
                }
                td.SetHeights(0, 0, h);
                EditorUtility.SetDirty(td);
                matched++;
            }
            AssetDatabase.SaveAssets();
            return $"matched {matched} terrain tiles to FeltGround (largest correction {maxFix:F2} m)";
        }

        /// <summary>0..1 soft mounds: broad swells (~25 m) plus smaller hummocks (~8 m).</summary>
        static float Bump(float x, float z)
        {
            float broad = Mathf.PerlinNoise(x * 0.04f + 17.3f, z * 0.04f + 61.1f);
            float small = Mathf.PerlinNoise(x * 0.12f + 3.7f, z * 0.12f + 28.9f);
            float n = broad * 0.7f + small * 0.3f;
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.8f, n));
        }

        /// <summary>0 inside a flat zone, rising to 1 over <see cref="Fade"/> metres outside it.</summary>
        static float Weight(List<Zone> zones, float x, float z)
        {
            float d = float.MaxValue;
            var p = new Vector2(x, z);
            foreach (var zn in zones)
            {
                float dz;
                if (zn.circle) dz = (p - zn.c).magnitude - zn.r;
                else
                {
                    float dx = Mathf.Max(zn.rect.xMin - x, 0f, x - zn.rect.xMax);
                    float dy = Mathf.Max(zn.rect.yMin - z, 0f, z - zn.rect.yMax);
                    dz = Mathf.Sqrt(dx * dx + dy * dy);
                }
                d = Mathf.Min(d, dz);
                if (d <= 0f) return 0f;
            }
            return Mathf.SmoothStep(0f, 1f, d / Fade);
        }

        static List<Zone> FlatZones(StringBuilder log)
        {
            var zones = new List<Zone>();
            void AddBounds(GameObject go, float pad, bool circle)
            {
                var rs = go.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) { zones.Add(new Zone { circle = true, c = new Vector2(go.transform.position.x, go.transform.position.z), r = pad }); return; }
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                if (circle) zones.Add(new Zone { circle = true, c = new Vector2(b.center.x, b.center.z), r = Mathf.Max(b.extents.x, b.extents.z) + pad });
                else zones.Add(new Zone { rect = Rect.MinMaxRect(b.min.x - pad, b.min.z - pad, b.max.x + pad, b.max.z + pad) });
            }
            foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (go.name.StartsWith("Ger_")) AddBounds(go, 3f, true);
                else if (go.name == "BeatingGroup" || go.name == "FeltingGroup") AddBounds(go, 3f, false);
                else if (go.name == "Shear") AddBounds(go, 2f, false);
                else if (go.name.StartsWith("PlayerStart")) AddBounds(go, 2f, true);
                else if (go.name == "Environment")
                    foreach (Transform prop in go.transform) AddBounds(prop.gameObject, 1f, false);
            }
            log.AppendLine($"  {zones.Count} kept-flat zones");
            return zones;
        }
    }
}
