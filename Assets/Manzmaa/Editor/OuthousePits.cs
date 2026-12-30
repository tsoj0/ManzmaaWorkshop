using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Build Outhouse Pits (safe to re-run). For every SM_Outhouse under Environment:
    ///   * a plank floor inside, 14 cm up, with a slot hole near the back wall (solid, you can stand on it)
    ///   * under the slot a very deep pit: dirt walls at the top fading into black, 4 m down
    ///   * the felt ground cut open exactly over the pit (the ground is a mesh, so it's clipped, not
    ///     just hidden), and the grass cleared from the floor area
    ///   * the door's collider shrunk to the door panel (it filled the whole hut, so nobody could get in)
    /// Tools/Manzmaa/Paint Felt Ground runs this at the end, and every ground rebuild re-cuts the pits.
    /// </summary>
    public static class OuthousePits
    {
        const string PitName = "OuthousePit";
        const string Dir = "Assets/Manzmaa/Art/Outhouse";

        // All in the outhouse's own space (door side = +Z, ground = 0).
        static readonly Rect Interior = Rect.MinMaxRect(-0.59f, -0.615f, 0.59f, 0.62f);   // x, z
        static readonly Rect Hole = Rect.MinMaxRect(-0.11f, -0.44f, 0.11f, 0.12f);      // long slot, reaching toward the door
        static readonly Rect Shaft = Rect.MinMaxRect(-0.15f, -0.48f, 0.15f, 0.16f);   // a bit wider than the slot
        const float FloorTop = 0.14f;
        const float FloorThick = 0.05f;
        const float PlankGap = 0.006f;
        const float ShaftTop = 0.10f;      // just under the floor boards
        const float DirtDepth = 0.8f;      // brown earth this far down, then black
        const float Depth = 4.0f;          // a very deep hole

        [MenuItem("Tools/Manzmaa/Build Outhouse Pits")]
        public static void Menu()
        {
            Debug.Log("[OuthousePits] " + Build());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static string Build()
        {
            var log = new StringBuilder();
            var outhouses = Outhouses();
            if (outhouses.Count == 0) return "no SM_Outhouse found";
            EnsureFolder(Dir);
            var shaftMesh = ShaftMesh();
            var dirt = Mat("Pit_Dirt", "LivingGer/Felt", new Color(0.30f, 0.21f, 0.14f));
            var black = Mat("Pit_Dark", "Universal Render Pipeline/Unlit", Color.black);

            foreach (var o in outhouses)
            {
                FixDoor(o, log);

                var old = o.Find(PitName);
                if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
                var root = new GameObject(PitName);
                Undo.RegisterCreatedObjectUndo(root, "Outhouse pit");
                root.transform.SetParent(o, false);
                root.layer = o.gameObject.layer;

                var wood = o.GetComponent<Renderer>() != null ? o.GetComponent<Renderer>().sharedMaterials[0] : null;
                if (wood != null && wood.name == "LG_Tools")     // an atlas: no good on plain boards
                    foreach (string guid in AssetDatabase.FindAssets("Felt_Env_Wood t:Material"))
                        if (AssetDatabase.GUIDToAssetPath(guid).EndsWith("/Felt_Env_Wood.mat")) wood = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                int planks = BuildFloor(root.transform, wood);

                // Invisible board over the slot, so a foot (or a dropped tool) can't go down it.
                var guard = new GameObject("SlotGuard");
                guard.layer = root.layer;
                guard.transform.SetParent(root.transform, false);
                var gc = guard.AddComponent<BoxCollider>();
                gc.center = new Vector3(Hole.center.x, FloorTop - FloorThick * 0.5f, Hole.center.y);
                gc.size = new Vector3(Hole.width, FloorThick, Hole.height);

                var shaft = new GameObject("Pit");
                shaft.transform.SetParent(root.transform, false);
                shaft.AddComponent<MeshFilter>().sharedMesh = shaftMesh;
                var mr = shaft.AddComponent<MeshRenderer>();
                mr.sharedMaterials = new[] { dirt, black };
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                ClearGrass(o);
                log.Append($"{o.name}: floor of {planks} planks, slot and {Depth:0} m pit. ");
            }
            CutGround(log);
            return log.ToString();
        }

        static List<Transform> Outhouses()
        {
            var list = new List<Transform>();
            var env = GameObject.Find("Environment");
            if (env == null) return list;
            foreach (Transform t in env.transform)
                if (t.name.StartsWith("SM_Outhouse") && t.GetComponent<MeshFilter>() != null) list.Add(t);
            return list;
        }

        // ---- Door -------------------------------------------------------------

        /// <summary>The door mesh carries the whole hut's vertices but only uses the panel's, so its
        /// collider came out hut-sized. Fit it to the triangles actually drawn.</summary>
        static void FixDoor(Transform o, StringBuilder log)
        {
            var door = o.Find("Door");
            if (door == null) return;
            var mf = door.GetComponent<MeshFilter>();
            var box = door.GetComponent<BoxCollider>();
            if (mf == null || mf.sharedMesh == null || box == null || !mf.sharedMesh.isReadable) return;
            var m = mf.sharedMesh; var v = m.vertices;
            bool any = false; var b = new Bounds();
            for (int s = 0; s < m.subMeshCount; s++)
                foreach (int i in m.GetTriangles(s))
                {
                    if (!any) { b = new Bounds(v[i], Vector3.zero); any = true; }
                    else b.Encapsulate(v[i]);
                }
            if (!any) return;
            Undo.RecordObject(box, "Fit door collider");
            box.center = b.center;
            box.size = new Vector3(b.size.x, b.size.y, Mathf.Max(b.size.z, 0.05f));
        }

        // ---- Floor ------------------------------------------------------------

        /// <summary>Boards running side to side; the rows over the slot are split in two around it.</summary>
        static int BuildFloor(Transform root, Material wood)
        {
            var rows = new List<(float z0, float z1)>();
            void Split(float a, float b, float target)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / target));
                for (int i = 0; i < n; i++) rows.Add((Mathf.Lerp(a, b, i / (float)n), Mathf.Lerp(a, b, (i + 1) / (float)n)));
            }
            Split(Interior.yMin, Hole.yMin, 0.12f);
            Split(Hole.yMin, Hole.yMax, 0.12f);
            Split(Hole.yMax, Interior.yMax, 0.12f);

            int count = 0;
            var rng = new System.Random(7);
            foreach (var (z0, z1) in rows)
            {
                bool overHole = z0 >= Hole.yMin - 1e-4f && z1 <= Hole.yMax + 1e-4f;
                if (overHole)
                {
                    count += Plank(root, wood, Interior.xMin, Hole.xMin, z0, z1, rng);
                    count += Plank(root, wood, Hole.xMax, Interior.xMax, z0, z1, rng);
                }
                else count += Plank(root, wood, Interior.xMin, Interior.xMax, z0, z1, rng);
            }
            return count;
        }

        static int Plank(Transform root, Material wood, float x0, float x1, float z0, float z1, System.Random rng)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);   // keeps its BoxCollider: you stand on it
            go.name = "FloorPlank";
            go.layer = root.gameObject.layer;
            go.transform.SetParent(root, false);
            float lift = (float)rng.NextDouble() * 0.006f;               // boards not perfectly level
            go.transform.localPosition = new Vector3((x0 + x1) * 0.5f, FloorTop - FloorThick * 0.5f + lift, (z0 + z1) * 0.5f);
            go.transform.localScale = new Vector3(x1 - x0, FloorThick, (z1 - z0) - PlankGap);
            if (wood != null) go.GetComponent<Renderer>().sharedMaterial = wood;
            return 1;
        }

        // ---- Pit --------------------------------------------------------------

        /// <summary>An open-topped box seen from inside: four walls and a bottom, faces pointing in.
        /// Submesh 0 = dirt near the top, submesh 1 = black further down and the bottom.</summary>
        static Mesh ShaftMesh()
        {
            string path = Dir + "/Pit_Shaft.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = mesh == null;
            if (fresh) mesh = new Mesh { name = "Pit_Shaft" };
            mesh.Clear();

            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>();
            var dirtTris = new List<int>(); var darkTris = new List<int>();
            float x0 = Shaft.xMin, x1 = Shaft.xMax, z0 = Shaft.yMin, z1 = Shaft.yMax;
            float yTop = ShaftTop, yMid = -DirtDepth, yBot = -Depth;

            // walls: each as two bands (dirt, dark); corners listed counter-clockwise seen from above
            var corners = new[] { new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x0, 0, z1) };
            for (int w = 0; w < 4; w++)
            {
                Vector3 a = corners[w], b = corners[(w + 1) % 4];
                Vector3 inward = Vector3.Cross(b - a, Vector3.up).normalized;   // points into the shaft
                Band(a, b, yTop, yMid, inward, dirtTris);
                Band(a, b, yMid, yBot, inward, darkTris);
            }
            // bottom, facing up
            int bi = verts.Count;
            foreach (var c in corners) { verts.Add(new Vector3(c.x, yBot, c.z)); norms.Add(Vector3.up); uvs.Add(new Vector2(c.x, c.z)); }
            darkTris.AddRange(new[] { bi, bi + 2, bi + 1, bi, bi + 3, bi + 2 });

            void Band(Vector3 a, Vector3 b, float hiY, float loY, Vector3 n, List<int> tris)
            {
                int i = verts.Count;
                verts.Add(new Vector3(a.x, hiY, a.z)); verts.Add(new Vector3(b.x, hiY, b.z));
                verts.Add(new Vector3(b.x, loY, b.z)); verts.Add(new Vector3(a.x, loY, a.z));
                for (int k = 0; k < 4; k++) norms.Add(n);
                float len = (b - a).magnitude;
                uvs.Add(new Vector2(0, hiY)); uvs.Add(new Vector2(len, hiY)); uvs.Add(new Vector2(len, loY)); uvs.Add(new Vector2(0, loY));
                // seen from inside the shaft (from the side the normal points to)
                tris.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                if (Vector3.Dot(Vector3.Cross(verts[i + 1] - verts[i], verts[i + 2] - verts[i]), n) < 0f)
                {
                    tris.RemoveRange(tris.Count - 6, 6);
                    tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
            }

            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(dirtTris, 0);
            mesh.SetTriangles(darkTris, 1);
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Material Mat(string name, string shader, Color colour)
        {
            string path = Dir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (mat == null) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            if (sh != null && mat.shader != sh) mat.shader = sh;
            if (name == "Pit_Dirt")
            {
                var detail = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LivingGer/Textures/T_Felt_Detail.png");
                if (detail != null && mat.HasProperty("_FeltDetail")) mat.SetTexture("_FeltDetail", detail);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", colour);
            mat.color = colour;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---- Grass ------------------------------------------------------------

        static void ClearGrass(Transform o)
        {
            Vector3 c = o.position;
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Exclude))
            {
                var td = t.terrainData; var tp = t.GetPosition(); var size = td.size;
                if (c.x < tp.x - 2 || c.x > tp.x + size.x + 2 || c.z < tp.z - 2 || c.z > tp.z + size.z + 2) continue;
                int res = td.detailResolution;
                var layers = new int[td.detailPrototypes.Length][,];
                for (int l = 0; l < layers.Length; l++) layers[l] = td.GetDetailLayer(0, 0, res, res, l);
                bool changed = false;
                for (int y = 0; y < res; y++)
                for (int x = 0; x < res; x++)
                {
                    var w = new Vector3(tp.x + (x + 0.5f) / res * size.x, c.y, tp.z + (y + 0.5f) / res * size.z);
                    var local = o.InverseTransformPoint(w);
                    if (local.x < Interior.xMin - 0.3f || local.x > Interior.xMax + 0.3f ||
                        local.z < Interior.yMin - 0.3f || local.z > Interior.yMax + 0.3f) continue;
                    for (int l = 0; l < layers.Length; l++) if (layers[l][y, x] != 0) { layers[l][y, x] = 0; changed = true; }
                }
                if (!changed) continue;
                Undo.RegisterCompleteObjectUndo(td, "Clear outhouse grass");
                for (int l = 0; l < layers.Length; l++) td.SetDetailLayer(0, 0, l, layers[l]);
            }
        }

        // ---- Ground cut -------------------------------------------------------

        /// <summary>Clip the felt ground mesh around every pit so you look down into the shaft instead of
        /// onto grass. Triangles crossing the pit edge are split exactly along it.</summary>
        public static void CutGround(StringBuilder log)
        {
            var ground = GameObject.Find("FeltGround");
            if (ground == null) return;
            int cut = 0;
            foreach (var o in Outhouses())
            {
                if (o.Find(PitName) == null) continue;
                foreach (var mf in ground.GetComponentsInChildren<MeshFilter>())
                {
                    var r = mf.GetComponent<Renderer>();
                    if (mf.sharedMesh == null || r == null) continue;
                    var centre = o.TransformPoint(new Vector3(Shaft.center.x, 0f, Shaft.center.y));
                    var bb = r.bounds; bb.Expand(new Vector3(2f, 100f, 2f));
                    if (!bb.Contains(centre)) continue;
                    if (ClipMesh(mf, o)) cut++;
                }
            }
            log?.Append($"  ground opened over {cut} pit(s). ");
        }

        struct V { public Vector3 p, n; public Vector2 uv, uv2; public Color c; }

        static bool ClipMesh(MeshFilter mf, Transform o)
        {
            var mesh = mf.sharedMesh;
            if (!mesh.isReadable) return false;
            var tr = mf.transform;
            var P = mesh.vertices; var N = mesh.normals; var U = mesh.uv; var U2 = mesh.uv2; var C = mesh.colors;
            bool hasN = N.Length == P.Length, hasU = U.Length == P.Length, hasU2 = U2.Length == P.Length, hasC = C.Length == P.Length;
            bool hasT = mesh.tangents.Length == P.Length;

            // The pit's rectangle as four planes in the mesh's own space: a·p <= d is "outside" each side.
            Vector3 ToMesh(Vector3 local) => tr.InverseTransformPoint(o.TransformPoint(local));
            Vector3 ax = (ToMesh(Vector3.right) - ToMesh(Vector3.zero)); ax.y = 0f; ax.Normalize();
            Vector3 az = (ToMesh(Vector3.forward) - ToMesh(Vector3.zero)); az.y = 0f; az.Normalize();
            Vector3 c0 = ToMesh(Vector3.zero);
            float xmin = Vector3.Dot(ax, c0) + Shaft.xMin, xmax = Vector3.Dot(ax, c0) + Shaft.xMax;
            float zmin = Vector3.Dot(az, c0) + Shaft.yMin, zmax = Vector3.Dot(az, c0) + Shaft.yMax;
            // keep-outside half-planes, in order: (normal, d) means keep where dot(normal, p) <= d
            var planes = new (Vector3 n, float d)[] { (ax, xmin), (-ax, -xmax), (az, zmin), (-az, -zmax) };

            var outV = new List<V>();
            for (int i = 0; i < P.Length; i++)
                outV.Add(new V { p = P[i], n = hasN ? N[i] : Vector3.up, uv = hasU ? U[i] : default, uv2 = hasU2 ? U2[i] : default, c = hasC ? C[i] : Color.white });

            bool changed = false;
            var subTris = new List<int>[mesh.subMeshCount];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                var keep = new List<int>(tris.Length);
                for (int k = 0; k < tris.Length; k += 3)
                {
                    var poly = new List<V> { outV[tris[k]], outV[tris[k + 1]], outV[tris[k + 2]] };
                    if (!Overlaps(poly, ax, az, xmin, xmax, zmin, zmax))
                    {
                        keep.Add(tris[k]); keep.Add(tris[k + 1]); keep.Add(tris[k + 2]);
                        continue;
                    }
                    changed = true;
                    var rest = poly;
                    foreach (var (n, d) in planes)
                    {
                        var outside = ClipPoly(rest, n, d);         // dot(n,p) <= d
                        if (outside.Count >= 3) Emit(outside, outV, keep);
                        rest = ClipPoly(rest, -n, -d);              // dot(n,p) >= d: still possibly inside
                        if (rest.Count < 3) break;
                    }
                    // whatever is left is inside the pit: dropped
                }
                subTris[s] = keep;
            }
            if (!changed) return false;

            Undo.RegisterCompleteObjectUndo(mesh, "Cut ground over pit");
            var pv = new Vector3[outV.Count]; var nv = new Vector3[outV.Count]; var uv = new Vector2[outV.Count]; var uv2 = new Vector2[outV.Count]; var cv = new Color[outV.Count];
            for (int i = 0; i < outV.Count; i++) { pv[i] = outV[i].p; nv[i] = outV[i].n; uv[i] = outV[i].uv; uv2[i] = outV[i].uv2; cv[i] = outV[i].c; }
            var subs = mesh.subMeshCount;
            mesh.Clear();
            if (pv.Length > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = pv;
            if (hasN) mesh.normals = nv;
            if (hasU) mesh.uv = uv;
            if (hasU2) mesh.uv2 = uv2;
            if (hasC) mesh.colors = cv;
            mesh.subMeshCount = subs;
            for (int s = 0; s < subs; s++) mesh.SetTriangles(subTris[s], s);
            mesh.RecalculateBounds();
            if (hasT && hasN && hasU) mesh.RecalculateTangents();
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssets();
            return true;
        }

        static bool Overlaps(List<V> poly, Vector3 ax, Vector3 az, float xmin, float xmax, float zmin, float zmax)
        {
            float a0 = float.MaxValue, a1 = float.MinValue, b0 = float.MaxValue, b1 = float.MinValue;
            foreach (var v in poly)
            {
                float a = Vector3.Dot(ax, v.p), b = Vector3.Dot(az, v.p);
                a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a); b0 = Mathf.Min(b0, b); b1 = Mathf.Max(b1, b);
            }
            const float e = 1e-4f;   // pieces left by an earlier cut touch the edge: not overlapping
            return a1 > xmin + e && a0 < xmax - e && b1 > zmin + e && b0 < zmax - e;
        }

        /// <summary>Sutherland–Hodgman against one half-plane: keep where dot(n, p) <= d.</summary>
        static List<V> ClipPoly(List<V> poly, Vector3 n, float d)
        {
            var res = new List<V>();
            for (int i = 0; i < poly.Count; i++)
            {
                V a = poly[i], b = poly[(i + 1) % poly.Count];
                float da = Vector3.Dot(n, a.p) - d, db = Vector3.Dot(n, b.p) - d;
                if (da <= 0f) res.Add(a);
                if ((da < 0f && db > 0f) || (da > 0f && db < 0f))
                {
                    float t = da / (da - db);
                    res.Add(new V
                    {
                        p = Vector3.Lerp(a.p, b.p, t),
                        n = Vector3.Lerp(a.n, b.n, t).normalized,
                        uv = Vector2.Lerp(a.uv, b.uv, t),
                        uv2 = Vector2.Lerp(a.uv2, b.uv2, t),
                        c = Color.Lerp(a.c, b.c, t),
                    });
                }
            }
            return res;
        }

        /// <summary>Fan-triangulate a convex piece, keeping the original winding.</summary>
        static void Emit(List<V> poly, List<V> verts, List<int> tris)
        {
            int start = verts.Count;
            verts.AddRange(poly);
            for (int i = 1; i < poly.Count - 1; i++) { tris.Add(start); tris.Add(start + i); tris.Add(start + i + 1); }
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
