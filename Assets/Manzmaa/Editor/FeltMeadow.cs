using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Scatter Felt Meadow: needle-felt style grass tufts and little wool flowers on every
    /// terrain tile, like the Manzmaa reference art.
    ///
    /// Quest cost is kept low:
    ///  - 4 small low-poly meshes (lush tuft ~27 tris, dry tuft ~21, two flower clusters ~80-110 tris),
    ///    built in code, all sharing ONE material that colours them from a 64x64 palette texture.
    ///  - Drawn as GPU-instanced terrain details (one draw per prototype per 25 m patch), no shadows,
    ///    no lightmap, visible up to 45 m (the haze hides the edge).
    /// Kept clear: the gers (and their floors), the beating wool pile and the felting area.
    /// Dry, yellow-tipped tufts grow where the ground is butter-yellow; flowers gather in meadow patches.
    /// Safe to run again (same seed, same result).
    /// </summary>
    public static class FeltMeadow
    {
        const string Dir = "Assets/Manzmaa/Art/Meadow";
        const int Res = 128;          // detail cells per 50 m tile (0.39 m)
        const int PerPatch = 64;      // 25 m patches -> few draw calls
        const float DetailDistance = 45f;
        const int Bands = 8;

        // Palette rows (dark -> light along U)
        static readonly Color[,] Palette =
        {
            { new Color(0.30f, 0.56f, 0.42f), new Color(0.74f, 0.92f, 0.68f) }, // 0 lush grass
            { new Color(0.48f, 0.64f, 0.38f), new Color(0.95f, 0.92f, 0.62f) }, // 1 dry grass
            { new Color(0.36f, 0.58f, 0.36f), new Color(0.50f, 0.70f, 0.42f) }, // 2 stem
            { new Color(0.95f, 0.62f, 0.72f), new Color(1.00f, 0.80f, 0.86f) }, // 3 pink
            { new Color(0.98f, 0.80f, 0.30f), new Color(1.00f, 0.93f, 0.55f) }, // 4 yellow
            { new Color(0.92f, 0.90f, 0.86f), new Color(1.00f, 1.00f, 0.98f) }, // 5 white
            { new Color(0.45f, 0.60f, 0.95f), new Color(0.66f, 0.78f, 1.00f) }, // 6 blue
            { new Color(0.95f, 0.62f, 0.22f), new Color(1.00f, 0.80f, 0.36f) }, // 7 flower centre
        };
        const int Lush = 0, Dry = 1, Stem = 2, Pink = 3, Yellow = 4, White = 5, Blue = 6, Centre = 7;

        [MenuItem("Tools/Manzmaa/Scatter Felt Meadow")]
        public static string Scatter()
        {
            EnsureFolder(Dir);
            var mat = MakeMaterial();
            var rnd = new System.Random(7);
            var protos = new[]
            {
                Proto(MakePrefab("Meadow_Tuft", Tuft(rnd, 12, Lush, 0.16f, 0.30f), mat), 0.8f, 1.4f),
                Proto(MakePrefab("Meadow_TuftDry", Tuft(rnd, 10, Dry, 0.18f, 0.34f), mat), 0.8f, 1.3f),
                Proto(MakePrefab("Meadow_FlowersPinkWhite", FlowersA(rnd), mat), 0.85f, 1.25f),
                Proto(MakePrefab("Meadow_FlowersYellowBlue", FlowersB(rnd), mat), 0.85f, 1.25f),
            };

            var clear = ClearZones();
            int tiles = 0; long tufts = 0, flowers = 0;
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
            {
                var td = t.terrainData;
                Undo.RegisterCompleteObjectUndo(td, "Felt Meadow");
                td.SetDetailResolution(Res, PerPatch);
                td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
                td.detailPrototypes = protos;

                var alpha = td.alphamapLayers >= 2 ? td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight) : null;
                var maps = new int[4][,];
                for (int i = 0; i < 4; i++) maps[i] = new int[Res, Res];
                Vector3 o = t.transform.position, s = td.size;
                float cellArea = (s.x / Res) * (s.z / Res);
                var r = new System.Random(1000 + Mathf.RoundToInt(o.x * 7 + o.z * 13));

                for (int y = 0; y < Res; y++)
                for (int x = 0; x < Res; x++)
                {
                    float u = (x + 0.5f) / Res, v = (y + 0.5f) / Res;
                    float wx = o.x + u * s.x, wz = o.z + v * s.z;
                    if (IsClear(clear, wx, wz)) continue;
                    if (td.GetSteepness(u, v) > 35f) continue;

                    float yellow = alpha != null
                        ? alpha[Mathf.Min((int)(v * td.alphamapHeight), td.alphamapHeight - 1), Mathf.Min((int)(u * td.alphamapWidth), td.alphamapWidth - 1), 1]
                        : 0f;

                    // Tufts: loose clumps (~4-5 m blobs) over a thin scatter everywhere.
                    float clump = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.72f, Mathf.PerlinNoise(wx * 0.22f + 3.3f, wz * 0.22f + 8.1f)));
                    float tuftDensity = 0.15f + 1.0f * clump;                        // per m² (avg ~0.6)
                    if (r.NextDouble() < tuftDensity * cellArea)
                    {
                        if (r.NextDouble() < 0.12f + 0.8f * yellow) maps[1][y, x]++; else maps[0][y, x]++;
                        tufts++;
                    }

                    // Flowers: gather in meadow patches (~12 m), fewer on the yellow hills.
                    float meadow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.75f, Mathf.PerlinNoise(wx * 0.07f + 41.7f, wz * 0.07f + 19.2f)));
                    float flowerDensity = (0.012f + 0.22f * meadow) * (1f - 0.7f * yellow);
                    if (r.NextDouble() < flowerDensity * cellArea)
                    {
                        bool a = Mathf.PerlinNoise(wx * 0.15f + 90f, wz * 0.15f + 12f) > 0.5f;
                        maps[a ? 2 : 3][y, x]++;
                        flowers++;
                    }
                }
                for (int i = 0; i < 4; i++) td.SetDetailLayer(0, 0, i, maps[i]);

                t.drawTreesAndFoliage = true;
                t.detailObjectDistance = DetailDistance;
                t.detailObjectDensity = 1f;
                EditorUtility.SetDirty(td);
                EditorUtility.SetDirty(t);
                tiles++;
            }
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            string log = $"[FeltMeadow] {tufts} tufts + {flowers} flower clusters on {tiles} tiles (drawn within {DetailDistance} m)";
            Debug.Log(log);
            return log;
        }

        // ------------------------------------------------------------------ placement

        struct Zone { public bool circle; public Vector2 c; public float r; public Rect rect; }

        static List<Zone> ClearZones()
        {
            var zones = new List<Zone>();
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (!go.scene.IsValid() || go.transform.parent != null) continue;
                bool ger = go.name.StartsWith("Ger_");
                bool area = go.name == "BeatingGroup" || go.name == "FeltingGroup";
                if (!ger && !area) continue;
                var rs = go.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                var b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
                if (ger) zones.Add(new Zone { circle = true, c = new Vector2(b.center.x, b.center.z), r = Mathf.Max(b.extents.x, b.extents.z) + 0.4f });
                else zones.Add(new Zone { rect = Rect.MinMaxRect(b.min.x - 0.6f, b.min.z - 0.6f, b.max.x + 0.6f, b.max.z + 0.6f) });
            }
            return zones;
        }

        static bool IsClear(List<Zone> zones, float x, float z)
        {
            foreach (var zn in zones)
                if (zn.circle ? (new Vector2(x, z) - zn.c).sqrMagnitude < zn.r * zn.r : zn.rect.Contains(new Vector2(x, z)))
                    return true;
            return false;
        }

        static DetailPrototype Proto(GameObject prefab, float min, float max) => new DetailPrototype
        {
            prototype = prefab,
            usePrototypeMesh = true,
            renderMode = DetailRenderMode.VertexLit,
            useInstancing = true,
            minWidth = min, maxWidth = max,
            minHeight = min, maxHeight = max,
            noiseSpread = 0.4f,
            alignToGround = 0.6f,      // sit with the slope a little
            positionJitter = 1f,       // anywhere inside its cell
            useDensityScaling = true,
        };

        // ------------------------------------------------------------------ assets

        static Material MakeMaterial()
        {
            string texPath = $"{Dir}/Meadow_Palette.png";
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            var px = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                int band = Mathf.Min(y / (64 / Bands), Bands - 1);
                px[y * 64 + x] = Color.Lerp(Palette[band, 0], Palette[band, 1], x / 63f);
            }
            tex.SetPixels32(px); tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texPath);
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 64;
            ti.SaveAndReimport();

            string matPath = $"{Dir}/Meadow_Felt.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Cull", 0f);                                   // blades and petals are two-sided
            mat.SetFloat("_SpecularHighlights", 0f); mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            mat.SetFloat("_EnvironmentReflections", 0f); mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mat.enableInstancing = true;                                 // required for instanced terrain details
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject MakePrefab(string name, Mesh mesh, Material mat)
        {
            string meshPath = $"{Dir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { EditorUtility.CopySerialized(mesh, existing); mesh = existing; }
            else AssetDatabase.CreateAsset(mesh, meshPath);

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Dir}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ------------------------------------------------------------------ meshes

        class MB
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();
            public int Add(Vector3 p, Vector3 n, int band, float u)
            {
                V.Add(p); N.Add(n.normalized); UV.Add(new Vector2(Mathf.Clamp01(u), (band + 0.5f) / Bands));
                return V.Count - 1;
            }
            public void Tri(int a, int b, int c) { T.Add(a); T.Add(b); T.Add(c); }
            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(V); m.SetNormals(N); m.SetUVs(0, UV); m.SetTriangles(T, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        /// <summary>A soft, curving felt blade: 5 verts, 3 tris, normals tipped up so both sides read light.</summary>
        static void Blade(MB mb, Vector3 root, float yaw, float lean, float h, float w, int band)
        {
            var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var side = Vector3.Cross(Vector3.up, dir).normalized;
            var mid = root + dir * (lean * h * 0.35f) + Vector3.up * (h * 0.55f);
            var tip = root + dir * (lean * h) + Vector3.up * h;
            var face = Vector3.Cross(side, tip - root).normalized;
            if (face.y < 0) face = -face;
            var n = Vector3.Lerp(face, Vector3.up, 0.6f);
            int b0 = mb.Add(root - side * w * 0.5f, n, band, 0.05f);
            int b1 = mb.Add(root + side * w * 0.5f, n, band, 0.05f);
            int m0 = mb.Add(mid - side * w * 0.38f, n, band, 0.55f);
            int m1 = mb.Add(mid + side * w * 0.38f, n, band, 0.55f);
            int t = mb.Add(tip, n, band, 0.97f);
            mb.Tri(b0, b1, m1); mb.Tri(b0, m1, m0); mb.Tri(m0, m1, t);
        }

        static void TuftInto(MB mb, System.Random r, Vector3 at, int blades, int band, float hMin, float hMax)
        {
            for (int i = 0; i < blades; i++)
            {
                float yaw = i * Mathf.PI * 2f / blades + R(r, -0.3f, 0.3f);
                float rad = R(r, 0f, 0.045f);
                var root = at + new Vector3(Mathf.Cos(yaw) * rad, 0f, Mathf.Sin(yaw) * rad);
                bool centre = i % 3 == 0;   // a few upright middle blades
                Blade(mb, root, yaw, centre ? R(r, 0.05f, 0.2f) : R(r, 0.3f, 0.65f), R(r, hMin, hMax) * (centre ? 1.1f : 1f), R(r, 0.034f, 0.05f), band);   // wide, soft felt blades
            }
        }

        static Mesh Tuft(System.Random r, int blades, int band, float hMin, float hMax)
        {
            var mb = new MB();
            TuftInto(mb, r, Vector3.zero, blades, band, hMin, hMax);
            return mb.Build(band == Lush ? "Meadow_Tuft" : "Meadow_TuftDry");
        }

        static Vector3 StemInto(MB mb, System.Random r, Vector3 root, float h)
        {
            var lean = new Vector3(R(r, -1f, 1f), 0f, R(r, -1f, 1f)).normalized * R(r, 0.01f, 0.04f);
            var top = root + lean + Vector3.up * h;
            var side = Vector3.Cross(Vector3.up, (top - root).normalized + new Vector3(0.3f, 0, 0.2f)).normalized;
            var n = Vector3.up;
            int a = mb.Add(root - side * 0.0075f, n, Stem, 0.1f), b = mb.Add(root + side * 0.0075f, n, Stem, 0.1f);
            int c = mb.Add(top + side * 0.006f, n, Stem, 0.9f), d = mb.Add(top - side * 0.006f, n, Stem, 0.9f);
            mb.Tri(a, b, c); mb.Tri(a, c, d);
            return top;
        }

        /// <summary>Felt daisy: 5 soft petals (star fan, 10 tris) and a raised centre (5 tris).</summary>
        static void Daisy(MB mb, System.Random r, Vector3 root, float h, int petals, float headR)
        {
            var top = StemInto(mb, r, root, h);
            var hn = (Vector3.up + new Vector3(R(r, -0.45f, 0.45f), 0f, R(r, -0.45f, 0.45f))).normalized;
            var a = Vector3.Cross(hn, Vector3.forward).normalized; if (a.sqrMagnitude < 0.01f) a = Vector3.right;
            var b = Vector3.Cross(hn, a);
            var c = top + hn * 0.004f;
            float rot = R(r, 0f, Mathf.PI);
            int cv = mb.Add(c, hn, petals, 0.35f);
            var ring = new int[10];
            for (int k = 0; k < 10; k++)
            {
                float ang = rot + k * Mathf.PI / 5f;
                bool tip = k % 2 == 0;
                var p = c + (a * Mathf.Cos(ang) + b * Mathf.Sin(ang)) * (tip ? headR : headR * 0.42f) - hn * (tip ? 0.005f : 0f);
                ring[k] = mb.Add(p, hn, petals, tip ? 1f : 0.55f);
            }
            for (int k = 0; k < 10; k++) mb.Tri(cv, ring[k], ring[(k + 1) % 10]);

            var apex = mb.Add(c + hn * 0.012f, hn, Centre, 0.95f);
            var dome = new int[5];
            for (int k = 0; k < 5; k++)
            {
                float ang = rot + k * Mathf.PI * 2f / 5f;
                dome[k] = mb.Add(c + hn * 0.005f + (a * Mathf.Cos(ang) + b * Mathf.Sin(ang)) * headR * 0.32f, hn, Centre, 0.3f);
            }
            for (int k = 0; k < 5; k++) mb.Tri(apex, dome[k], dome[(k + 1) % 5]);
        }

        /// <summary>Felt ball flower: stem + smooth icosphere (20 tris), lighter on top.</summary>
        static void Pom(MB mb, System.Random r, Vector3 root, float h, int band, float rad)
        {
            var top = StemInto(mb, r, root, h);
            var c = top + Vector3.up * rad * 0.8f;
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            };
            int bas = mb.V.Count;
            foreach (var q in p) { var d = q.normalized; mb.Add(c + d * rad, d, band, Mathf.Lerp(0.35f, 1f, d.y * 0.5f + 0.5f)); }
            int[] f =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            for (int i = 0; i < f.Length; i += 3) mb.Tri(bas + f[i], bas + f[i + 1], bas + f[i + 2]);
        }

        static void Leaves(MB mb, System.Random r, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float yaw = R(r, 0f, Mathf.PI * 2f);
                Blade(mb, new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw)) * R(r, 0f, 0.05f), yaw, R(r, 0.5f, 0.8f), R(r, 0.08f, 0.14f), R(r, 0.04f, 0.055f), Lush);
            }
        }

        static Vector3 Spot(System.Random r, float rad)
        {
            float ang = R(r, 0f, Mathf.PI * 2f), d = Mathf.Sqrt((float)r.NextDouble()) * rad;
            return new Vector3(Mathf.Cos(ang) * d, 0f, Mathf.Sin(ang) * d);
        }

        static Mesh FlowersA(System.Random r)
        {
            var mb = new MB();
            Leaves(mb, r, 4);
            Daisy(mb, r, Spot(r, 0.14f), R(r, 0.16f, 0.26f), Pink, 0.050f);
            Daisy(mb, r, Spot(r, 0.14f), R(r, 0.14f, 0.24f), Pink, 0.043f);
            Daisy(mb, r, Spot(r, 0.16f), R(r, 0.18f, 0.28f), White, 0.053f);
            Daisy(mb, r, Spot(r, 0.16f), R(r, 0.12f, 0.20f), White, 0.040f);
            return mb.Build("Meadow_FlowersPinkWhite");
        }

        static Mesh FlowersB(System.Random r)
        {
            var mb = new MB();
            Leaves(mb, r, 4);
            Daisy(mb, r, Spot(r, 0.14f), R(r, 0.16f, 0.26f), Yellow, 0.050f);
            Daisy(mb, r, Spot(r, 0.14f), R(r, 0.14f, 0.22f), Yellow, 0.043f);
            Pom(mb, r, Spot(r, 0.16f), R(r, 0.18f, 0.28f), Blue, 0.037f);
            Pom(mb, r, Spot(r, 0.16f), R(r, 0.14f, 0.22f), Blue, 0.031f);
            Pom(mb, r, Spot(r, 0.16f), R(r, 0.15f, 0.24f), Pink, 0.034f);
            return mb.Build("Meadow_FlowersYellowBlue");
        }
    }
}
