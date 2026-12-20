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
    /// The tufts are curly felted wool: each blade leans out and curls over into a little ringlet,
    /// and everything uses the LivingGer/Felt shader (wool fibres + fuzzy rim) like the rest of the camp.
    ///
    /// Quest cost is kept low:
    ///  - 4 small low-poly meshes (curly tufts 48-60 tris, two flower clusters ~80-110 tris),
    ///    built in code, all sharing ONE felt material that colours them from a 64x64 palette texture.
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
        const float DetailDistance = 30f;   // dense small curls: draw them closer (the haze and mint ground hide the edge)
        const int Bands = 10;

        // Palette rows (dark -> light along U)
        /// <summary>The felt ground's meadow colour as it renders (colour map median x the Ground_Felt tint
        /// 0.82): grass tips end in it, so the blades melt into the ground at their heads.</summary>
        static readonly Color GroundTip = new Color(0.45f, 0.66f, 0.56f);

        static readonly Color[,] Palette =
        {
            { new Color(0.38f, 0.62f, 0.36f), GroundTip },                       // 0 lush grass: yellow-green base, tip fades into the ground colour
            { new Color(0.60f, 0.64f, 0.38f), GroundTip },                       // 1 dry grass: olive base, tip fades into the ground colour
            { new Color(0.20f, 0.46f, 0.24f), new Color(0.34f, 0.60f, 0.30f) }, // 2 stem
            { new Color(0.95f, 0.62f, 0.72f), new Color(1.00f, 0.80f, 0.86f) }, // 3 pink
            { new Color(0.98f, 0.80f, 0.30f), new Color(1.00f, 0.93f, 0.55f) }, // 4 yellow
            { new Color(0.92f, 0.90f, 0.86f), new Color(1.00f, 1.00f, 0.98f) }, // 5 white
            { new Color(0.45f, 0.60f, 0.95f), new Color(0.66f, 0.78f, 1.00f) }, // 6 blue
            { new Color(0.95f, 0.62f, 0.22f), new Color(1.00f, 0.80f, 0.36f) }, // 7 flower centre
            { new Color(0.20f, 0.36f, 0.30f), new Color(0.40f, 0.60f, 0.50f) }, // 8 felt "shadow" patch under a tuft (dark centre -> ground mint edge)
            { new Color(0.40f, 0.43f, 0.46f), new Color(0.68f, 0.70f, 0.72f) }, // 9 river pebbles (dark underside -> pale top)
        };
        const int Lush = 0, Dry = 1, Stem = 2, Pink = 3, Yellow = 4, White = 5, Blue = 6, Centre = 7, Shade = 8, Stone = 9;

        [MenuItem("Tools/Manzmaa/Scatter Felt Meadow")]
        public static string Scatter()
        {
            EnsureFolder(Dir);
            var mat = MakeMaterial();
            var rnd = new System.Random(7);
            var protos = new[]
            {
                Proto(MakePrefab("Meadow_Tuft", Tuft(rnd, 5, Lush, 0.2f, 0.32f), mat), 0.5f, 0.85f),
                Proto(MakePrefab("Meadow_TuftDry", Tuft(rnd, 4, Dry, 0.2f, 0.32f), mat), 0.5f, 0.8f),
                Proto(MakePrefab("Meadow_FlowersPinkWhite", FlowersA(rnd), mat), 0.85f, 1.25f),
                Proto(MakePrefab("Meadow_FlowersYellowBlue", FlowersB(rnd), mat), 0.85f, 1.25f),
                Proto(MakePrefab("Meadow_Pebbles", Pebbles(rnd), mat), 0.8f, 1.4f),
            };

            var clear = ClearZones();
            var river = FeltRiver.EdgeDistance();   // null when the scene has no river
            var worn = FeltGroundPaint.Context();    // dirt, straw, paths, shore: no grass there
            int tiles = 0; long tufts = 0, flowers = 0, pebbles = 0;
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
            {
                var td = t.terrainData;
                Undo.RegisterCompleteObjectUndo(td, "Felt Meadow");
                td.SetDetailResolution(Res, PerPatch);
                td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
                td.detailPrototypes = protos;

                var alpha = td.alphamapLayers >= 2 ? td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight) : null;
                var maps = new int[5][,];
                for (int i = 0; i < 5; i++) maps[i] = new int[Res, Res];
                Vector3 o = t.transform.position, s = td.size;
                float cellArea = (s.x / Res) * (s.z / Res);
                var r = new System.Random(1000 + Mathf.RoundToInt(o.x * 7 + o.z * 13));

                for (int y = 0; y < Res; y++)
                for (int x = 0; x < Res; x++)
                {
                    float u = (x + 0.5f) / Res, v = (y + 0.5f) / Res;
                    float wx = o.x + u * s.x, wz = o.z + v * s.z;
                    if (IsClear(clear, wx, wz)) continue;
                    var mark = FeltGroundPaint.Sample(worn, wx, wz);
                    if (mark.pebbles > 0.3f && r.NextDouble() < 2.2f * mark.pebbles * cellArea) { maps[4][y, x]++; pebbles++; }
                    if (mark.bare > 0.45f) continue;                               // worn ground: no grass, no flowers
                    float toWater = river != null ? river(wx, wz) : 999f;
                    if (toWater < 0.15f) continue;                                  // nothing growing in the stream
                    if (toWater >= 0.6f && td.GetSteepness(u, v) > 35f) continue;  // (river banks may be steep)

                    float yellow = alpha != null
                        ? alpha[Mathf.Min((int)(v * td.alphamapHeight), td.alphamapHeight - 1), Mathf.Min((int)(u * td.alphamapWidth), td.alphamapWidth - 1), 1]
                        : 0f;

                    // Tufts: loose clumps (~4-5 m blobs) over a thin scatter everywhere.
                    float clump = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.72f, Mathf.PerlinNoise(wx * 0.22f + 3.3f, wz * 0.22f + 8.1f)));
                    float tuftDensity = (2.0f + 3.5f * clump) * (1f - 1.6f * mark.bare);   // per m² (avg ~3.7), thinning into worn ground
                    if (toWater < 3f) tuftDensity *= 1.7f;                           // lush along the banks
                    if (r.NextDouble() < tuftDensity * cellArea)
                    {
                        if (r.NextDouble() < 0.16f + 0.75f * yellow) maps[1][y, x]++; else maps[0][y, x]++;   // more golden tufts mixed in for contrast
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
                for (int i = 0; i < 5; i++) td.SetDetailLayer(0, 0, i, maps[i]);

                t.drawTreesAndFoliage = true;
                t.detailObjectDistance = DetailDistance;
                t.detailObjectDensity = 1f;
                EditorUtility.SetDirty(td);
                EditorUtility.SetDirty(t);
                tiles++;
            }
            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            string log = $"[FeltMeadow] {tufts} tufts + {flowers} flower clusters + {pebbles} pebble clusters on {tiles} tiles (drawn within {DetailDistance} m)";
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
                int band = Mathf.Min(y * Bands / 64, Bands - 1);   // matches the UV v = (band + 0.5) / Bands
                float t = x / 63f;
                if (band <= 1) t = Mathf.Clamp01(t / 0.7f);   // grass blade tips sit at u≈0.7: reach the full tip colour there
                px[y * 64 + x] = Color.Lerp(Palette[band, 0], Palette[band, 1], t);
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

            // Same needle-felt shader as the gers and props (LivingGer/Felt): wool fibres, soft wrapped
            // light and a fuzzy rim. Fibres are projected from the mesh's object space, so they need a
            // much finer tiling on 20-30 cm blades than on a 5 m ger.
            string matPath = $"{Dir}/Meadow_Felt.mat";
            var felt = Shader.Find("LivingGer/FeltGrass");   // LivingGer/Felt + wind sway, no shadow casting
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(felt);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            if (felt != null && mat.shader != felt) mat.shader = felt;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_FeltDetail", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LivingGer/Textures/T_Felt_Detail.png"));
            // far grass melts into the ground before the draw distance, so tufts don't visibly pop in
            mat.SetColor("_FarColor", GroundTip);
            mat.SetFloat("_FarFadeStart", DetailDistance * 0.45f);
            mat.SetFloat("_FarFadeEnd", DetailDistance - 4f);
            mat.SetFloat("_DetailTiles", 22f);       // fine wool fibres on a small blade
            mat.SetFloat("_MottleTiles", 3f);
            mat.SetFloat("_FibreContrast", 0.28f);
            mat.SetFloat("_MottleContrast", 0.1f);
            mat.SetFloat("_FibreNormal", 0.9f);
            mat.SetFloat("_Wrap", 0.65f);            // soft light all round, like wool
            mat.SetFloat("_Smoothness", 0f);
            mat.SetFloat("_FuzzStrength", 0.55f);    // fuzzy halo on the curls
            mat.SetFloat("_FuzzPower", 2.5f);
            mat.SetFloat("_FuzzWhiten", 0.12f);     // keep the fuzzy rim green, not white
            mat.SetFloat("_Cull", 0f);               // blades and petals are two-sided
            mat.SetFloat("_DetailFadeStart", 1.2f);  // calm far away (VR comfort)
            mat.SetFloat("_DetailFadeEnd", 5f);
            mat.SetFloat("_WindStrength", 0.12f);    // gentle steppe breeze; 0 = still
            mat.SetFloat("_WindSpeed", 1.3f);
            mat.SetFloat("_WindWaveScale", 0.18f);   // gust waves ~35 m long rolling across the field
            mat.SetVector("_WindDirection", new Vector4(1f, 0f, 0.35f, 0f));
            mat.SetFloat("_WindHeight", 0.32f);      // tallest tuft tip in mesh space
            mat.enableInstancing = true;             // required for instanced terrain details
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static GameObject MakePrefab(string name, Mesh mesh, Material mat)
        {
            string meshPath = $"{Dir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            // Rewrite the existing asset through the Mesh API (not CopySerialized, which left the old
            // shape drawing from the cached GPU mesh), so prefab and terrain references stay valid.
            if (existing != null)
            {
                existing.Clear();
                existing.SetVertices(mesh.vertices);
                existing.SetNormals(mesh.normals);
                existing.SetUVs(0, mesh.uv);
                existing.SetTriangles(mesh.triangles, 0);
                existing.RecalculateBounds();
                existing.UploadMeshData(false);
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(mesh);
                mesh = existing;
            }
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

        /// <summary>
        /// A felted wool blade that rises, leans out and curls over at the tip (a little ringlet).
        /// A twisted ribbon of <paramref name="segs"/> segments (2 tris each), wide and soft like a
        /// rolled strand of wool, tapering to a rounded tip. Normals are tipped up so it reads light.
        /// </summary>
        static void CurlyBlade(MB mb, Vector3 root, float yaw, float h, float w, float curl, float twist, int band, int segs)
        {
            // A felted wool strand: a short straight stem leaning out a little, then the rest winds
            // evenly into a ringlet (a "fiddlehead" curl) sitting on top. Two segments for the stem,
            // the rest spent on the loop so it stays round.
            var dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            var side0 = Vector3.Cross(Vector3.up, dir).normalized;
            const int StemSegs = 1;
            float stemLen = h * 0.58f;
            float loopRadius = h * 0.16f;
            float loopLen = loopRadius * curl;
            float lean = 0.22f;
            int loopSegs = Mathf.Max(2, segs - StemSegs);
            var p = root;
            int prevL = -1, prevR = -1;
            for (int i = 0; i <= StemSegs + loopSegs; i++)
            {
                float t, ang, len;
                if (i <= StemSegs) { t = 0.5f * i / StemSegs; ang = lean; len = stemLen / StemSegs; }
                else { float k = (float)(i - StemSegs) / loopSegs; t = 0.5f + 0.5f * k; ang = lean + curl * k; len = loopLen / loopSegs; }
                var fwd = (Vector3.up * Mathf.Cos(ang) + dir * Mathf.Sin(ang)).normalized;
                var side = Quaternion.AngleAxis(twist * t * Mathf.Rad2Deg, fwd) * side0;
                bool tip = i == StemSegs + loopSegs;
                float half = w * 0.5f * Mathf.Lerp(1f, 0.7f, t) * (tip ? 0.6f : 1f);   // rolled wool strand: even width, round tip
                var face = Vector3.Cross(side, fwd).normalized;
                if (face.y < 0f) face = -face;
                var n = Vector3.Lerp(face, Vector3.up, 0.45f);
                float u = Mathf.Lerp(0.05f, 0.97f, t);
                int l = mb.Add(p - side * half, n, band, u);
                int r = mb.Add(p + side * half, n, band, u);
                if (prevL >= 0) { mb.Tri(prevL, prevR, r); mb.Tri(prevL, r, l); }
                prevL = l; prevR = r;
                // the step taken leaving this vertex uses the next vertex's direction (midpoint-ish)
                if (i < StemSegs) p += fwd * len;
                else
                {
                    float kNext = (float)(i + 1 - StemSegs) / loopSegs;
                    float angMid = lean + curl * (kNext - 0.5f / loopSegs);
                    var fwdMid = (Vector3.up * Mathf.Cos(angMid) + dir * Mathf.Sin(angMid)).normalized;
                    p += fwdMid * (loopLen / loopSegs);
                }
            }
        }

        static void TuftInto(MB mb, System.Random r, Vector3 at, int blades, int band, float hMin, float hMax)
        {
            for (int i = 0; i < blades; i++)
            {
                float yaw = i * Mathf.PI * 2f / blades + R(r, -0.35f, 0.35f);
                float rad = R(r, 0f, 0.04f);
                var root = at + new Vector3(Mathf.Cos(yaw) * rad, 0f, Mathf.Sin(yaw) * rad);
                bool centre = i % 3 == 0;
                // outer strands wind into full ringlets, the centre ones into hooks
                float curl = centre ? R(r, 2.4f, 3.6f) : R(r, 4.6f, 6.6f);   // radians wound at the top: a hook in the middle, ringlets round it
                float h = R(r, hMin, hMax) * (centre ? 1.1f : 1f);
                CurlyBlade(mb, root, yaw, h, R(r, 0.045f, 0.06f), curl, R(r, -0.5f, 0.5f), band, 6);   // 1 stem + 5 loop segments = 12 tris per strand
            }
        }

        /// <summary>
        /// A cheap contact shadow: a flat octagon (8 tris) just above the ground, dark in the middle and
        /// ground-mint at the rim, so a tuft sits on the felt without real shadow casting (far too
        /// costly for ~100k tufts on Quest).
        /// </summary>
        static void ShadowPatch(MB mb, float radius)
        {
            var up = Vector3.up;
            int c = mb.Add(new Vector3(0f, 0.014f, 0f), up, Shade, 0.02f);
            var ring = new int[8];
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                float rr = radius * (k % 2 == 0 ? 1f : 0.85f);   // a slightly soft, uneven edge
                ring[k] = mb.Add(new Vector3(Mathf.Cos(a) * rr, 0.01f, Mathf.Sin(a) * rr), up, Shade, 0.98f);
            }
            for (int k = 0; k < 8; k++) mb.Tri(c, ring[(k + 1) % 8], ring[k]);
        }

        /// <summary>A little cluster of 4 felted river pebbles (12 tris each), pale on top.</summary>
        static Mesh Pebbles(System.Random r)
        {
            var mb = new MB();
            for (int k = 0; k < 4; k++)
            {
                var at = k == 0 ? Vector3.zero : new Vector3(R(r, -0.11f, 0.11f), 0f, R(r, -0.11f, 0.11f));
                float rad = R(r, 0.025f, 0.05f), tall = rad * R(r, 0.45f, 0.7f), yaw = R(r, 0f, 6.28f);
                float sx = R(r, 0.8f, 1.25f);
                int top = mb.Add(at + new Vector3(0f, tall, 0f), Vector3.up, Stone, 0.95f);
                int bot = mb.Add(at + new Vector3(0f, -0.01f, 0f), Vector3.down, Stone, 0.05f);
                var ring = new int[6];
                for (int i = 0; i < 6; i++)
                {
                    float a = yaw + i * Mathf.PI / 3f;
                    var o = new Vector3(Mathf.Cos(a) * rad * sx, tall * 0.35f, Mathf.Sin(a) * rad);
                    ring[i] = mb.Add(at + o, (o.normalized + Vector3.up * 0.3f).normalized, Stone, 0.55f);
                }
                for (int i = 0; i < 6; i++)
                {
                    mb.Tri(top, ring[(i + 1) % 6], ring[i]);
                    mb.Tri(bot, ring[i], ring[(i + 1) % 6]);
                }
            }
            return mb.Build("Meadow_Pebbles");
        }

        static Mesh Tuft(System.Random r, int blades, int band, float hMin, float hMax)
        {
            var mb = new MB();
            ShadowPatch(mb, 0.11f);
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
