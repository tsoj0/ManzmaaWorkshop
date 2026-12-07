using System.IO;
using UnityEditor;
using UnityEngine;

namespace Manzmaa.EditorTools
{
    /// <summary>
    /// Tools/Manzmaa/Make Felt Ground: generates tileable wool-felt textures (matted fibres + soft
    /// mottling, with a matching normal map), makes two felt terrain layers in slightly different
    /// tones, and paints every terrain tile with a large-scale patchy mix of the two so the land looks
    /// like pieces of hand-made felt instead of one flat green. Safe to run again.
    /// Lighting should be re-baked afterwards (the ground colour feeds the bounce light).
    /// </summary>
    public static class FeltGround
    {
        const string Dir = "Assets/Terrain/Felt";
        const int N = 1024;

        // Pastel storybook felt (matches the Manzmaa reference art): soft mint / seafoam for the meadow,
        // and a pale butter-yellow felt that collects on the higher ground and in loose patches.
        static readonly Color BaseA = new Color(0.55f, 0.80f, 0.68f), LightA = new Color(0.80f, 0.95f, 0.86f), DarkA = new Color(0.36f, 0.64f, 0.55f);
        static readonly Color BaseB = new Color(0.86f, 0.86f, 0.55f), LightB = new Color(0.97f, 0.95f, 0.72f), DarkB = new Color(0.68f, 0.74f, 0.42f);

        /// <summary>Base wool colours of the two ground layers (also used by Felt Everything's felt ground).</summary>
        public static Color MeadowColour => BaseA;
        public static Color HillColour => BaseB;

        [MenuItem("Tools/Manzmaa/Make Felt Ground")]
        public static string Make()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Terrain", "Felt");

            var a = MakeLayer("Felt_Mint", 11, BaseA, LightA, DarkA, 2.2f);
            var b = MakeLayer("Felt_Butter", 29, BaseB, LightB, DarkB, 2.9f);
            foreach (var old in new[] { "Felt_Sage", "Felt_Moss" })
                foreach (var ext in new[] { ".terrainlayer", "_Albedo.png", "_Normal.png" })
                    AssetDatabase.DeleteAsset($"{Dir}/{old}{ext}");

            int tiles = 0;
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include))
            {
                var td = t.terrainData;
                Undo.RegisterCompleteObjectUndo(td, "Felt Ground");
                td.terrainLayers = new[] { a, b };
                int w = td.alphamapWidth, h = td.alphamapHeight;
                var map = new float[h, w, 2];
                Vector3 o = t.transform.position, s = td.size;
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float wx = o.x + (x + 0.5f) / w * s.x, wz = o.z + (y + 0.5f) / h * s.z;
                    // Big soft patches (~20-30 m) with some smaller detail, in world space so tiles match.
                    float n = Mathf.PerlinNoise(wx * 0.035f + 31.7f, wz * 0.035f + 12.3f) * 0.7f
                            + Mathf.PerlinNoise(wx * 0.11f + 5.1f, wz * 0.11f + 77.9f) * 0.3f;
                    // Butter-yellow on the hill tops (from ~4 m up), plus a few soft patches on the meadow;
                    // the play area (0-2 m) stays mint.
                    float ground = td.GetInterpolatedHeight((x + 0.5f) / w, (y + 0.5f) / h);
                    float hill = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.5f, 8f, ground + (n - 0.5f) * 3f));
                    float patch = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.68f, 0.80f, n)) * 0.45f;
                    float m = Mathf.Max(hill, patch);
                    map[y, x, 0] = 1f - m;
                    map[y, x, 1] = m;
                }
                td.SetAlphamaps(0, 0, map);
                if (t.materialTemplate == null || t.materialTemplate.name != "Terrain_Felt")
                    t.materialTemplate = AssetDatabase.LoadAssetAtPath<Material>("Assets/Terrain/Terrain_Felt.mat");
                EditorUtility.SetDirty(td);
                tiles++;
            }
            AssetDatabase.SaveAssets();
            string log = $"[FeltGround] 2 felt layers on {tiles} terrain tiles";
            Debug.Log(log);
            return log;
        }

        static TerrainLayer MakeLayer(string name, int seed, Color baseC, Color light, Color dark, float tile)
        {
            string albedoPath = $"{Dir}/{name}_Albedo.png", normalPath = $"{Dir}/{name}_Normal.png";
            Generate(seed, baseC, light, dark, out var albedo, out var height);
            File.WriteAllBytes(albedoPath, albedo.EncodeToPNG());
            File.WriteAllBytes(normalPath, NormalFromHeight(height, 2.2f).EncodeToPNG());
            Object.DestroyImmediate(albedo);
            AssetDatabase.ImportAsset(albedoPath);
            AssetDatabase.ImportAsset(normalPath);
            SetupImporter(albedoPath, false);
            SetupImporter(normalPath, true);

            string layerPath = $"{Dir}/{name}.terrainlayer";
            var layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (layer == null) { layer = new TerrainLayer(); AssetDatabase.CreateAsset(layer, layerPath); }
            layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
            layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            layer.normalScale = 1f;
            layer.tileSize = new Vector2(tile, tile);
            layer.tileOffset = Vector2.zero;
            layer.metallic = 0f;
            layer.smoothness = 0f;            // felt is fully matte
            layer.diffuseRemapMin = Vector4.zero;
            layer.diffuseRemapMax = Vector4.one;
            EditorUtility.SetDirty(layer);
            return layer;
        }

        static void SetupImporter(string path, bool normal)
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !normal;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.maxTextureSize = N;
            ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = N,
                format = TextureImporterFormat.ASTC_6x6, compressionQuality = 50
            });
            ti.SaveAndReimport();
        }

        // ------------------------------------------------------------------ generation

        /// <summary>
        /// Grey felt-fibre detail maps (mid-grey = no change) for URP/Lit "Detail Inputs" (multiply x2),
        /// so textured models keep their own colours and patterns but read as felt up close.
        /// </summary>
        public static (Texture2D albedo, Texture2D normal) MakeFeltDetail()
        {
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Terrain", "Felt");
            string albedoPath = $"{Dir}/FeltDetail_Albedo.png", normalPath = $"{Dir}/FeltDetail_Normal.png";
            Generate(53, new Color(0.5f, 0.5f, 0.5f), new Color(0.60f, 0.60f, 0.60f), new Color(0.40f, 0.40f, 0.40f), out var albedo, out var height);
            File.WriteAllBytes(albedoPath, albedo.EncodeToPNG());
            File.WriteAllBytes(normalPath, NormalFromHeight(height, 1.6f).EncodeToPNG());
            Object.DestroyImmediate(albedo);
            AssetDatabase.ImportAsset(albedoPath);
            AssetDatabase.ImportAsset(normalPath);
            SetupImporter(albedoPath, false);
            var ti = (TextureImporter)AssetImporter.GetAtPath(albedoPath);
            ti.sRGBTexture = false;   // detail albedo is linear in URP (0.5 = neutral)
            ti.SaveAndReimport();
            SetupImporter(normalPath, true);
            return (AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath), AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath));
        }

        static void Generate(int seed, Color baseC, Color light, Color dark, out Texture2D albedo, out float[] height)
        {
            var rnd = new System.Random(seed);
            height = new float[N * N];
            var tone = new float[N * N];      // -1 dark fibre .. +1 light fibre
            var count = new float[N * N];

            // 1. Matted fibres: many short, gently curving strands in random directions (wrapping = tileable).
            int fibres = 90000;
            for (int f = 0; f < fibres; f++)
            {
                float x = (float)rnd.NextDouble() * N, y = (float)rnd.NextDouble() * N;
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float curl = ((float)rnd.NextDouble() - 0.5f) * 0.25f;
                int len = 8 + rnd.Next(30);
                float t = (float)rnd.NextDouble();
                float shade = t < 0.18f ? -1f : t > 0.86f ? 1f : ((float)rnd.NextDouble() - 0.5f) * 0.5f;
                float strength = 0.35f + (float)rnd.NextDouble() * 0.65f;
                for (int i = 0; i < len; i++)
                {
                    int px = ((int)x % N + N) % N, py = ((int)y % N + N) % N;
                    int k = py * N + px;
                    float fade = Mathf.Sin((i + 0.5f) / len * Mathf.PI);   // thinner at the ends
                    height[k] += strength * fade;
                    tone[k] += shade * fade;
                    count[k] += fade;
                    x += Mathf.Cos(ang); y += Mathf.Sin(ang); ang += curl;
                }
            }

            // 2. Soft blur so the fibres felt together, then soft mottling (tileable value noise).
            height = Blur(height, 1);
            tone = Blur(tone, 1);
            count = Blur(count, 1);
            var mottle = TileNoise(rnd, 8, 3);
            var lumps = TileNoise(rnd, 5, 2);     // soft fluffy clumps, like hand-laid wool

            float maxH = 0f;
            for (int k = 0; k < height.Length; k++) maxH = Mathf.Max(maxH, height[k]);

            albedo = new Texture2D(N, N, TextureFormat.RGB24, false);
            var pix = new Color32[N * N];
            for (int k = 0; k < pix.Length; k++)
            {
                float tn = count[k] > 0.001f ? Mathf.Clamp(tone[k] / count[k], -1f, 1f) : 0f;
                Color c = tn >= 0 ? Color.Lerp(baseC, light, tn) : Color.Lerp(baseC, dark, -tn);
                float h = height[k] / maxH;
                float m = (mottle[k] - 0.5f) * 0.16f;                // ±8% patchiness
                float ao = Mathf.Lerp(0.82f, 1.04f, Mathf.Sqrt(h));    // gaps between fibres darker
                float lump = Mathf.SmoothStep(0f, 1f, lumps[k]);
                c *= ao * (1f + m) * Mathf.Lerp(0.90f, 1.07f, lump);  // clump tops a little lighter
                pix[k] = (Color32)new Color(Mathf.Min(c.r, 1f), Mathf.Min(c.g, 1f), Mathf.Min(c.b, 1f), 1f);
                height[k] = h * 0.55f + lump * 0.45f;
            }
            albedo.SetPixels32(pix);
            albedo.Apply();
        }

        static float[] Blur(float[] src, int r)
        {
            var tmp = new float[src.Length]; var dst = new float[src.Length];
            float norm = 1f / (2 * r + 1);
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float s = 0; for (int i = -r; i <= r; i++) s += src[y * N + (x + i + N) % N];
                tmp[y * N + x] = s * norm;
            }
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float s = 0; for (int i = -r; i <= r; i++) s += tmp[((y + i + N) % N) * N + x];
                dst[y * N + x] = s * norm;
            }
            return dst;
        }

        /// <summary>Periodic value noise (octaves starting at `cells` per side), 0..1.</summary>
        static float[] TileNoise(System.Random rnd, int cells, int octaves)
        {
            var o = new float[N * N];
            float amp = 1f, total = 0f;
            for (int oc = 0; oc < octaves; oc++, cells *= 2, amp *= 0.5f)
            {
                var g = new float[cells * cells];
                for (int i = 0; i < g.Length; i++) g[i] = (float)rnd.NextDouble();
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float fx = (float)x / N * cells, fy = (float)y / N * cells;
                    int x0 = (int)fx, y0 = (int)fy, x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells;
                    float tx = Mathf.SmoothStep(0, 1, fx - x0), ty = Mathf.SmoothStep(0, 1, fy - y0);
                    float v = Mathf.Lerp(Mathf.Lerp(g[y0 * cells + x0], g[y0 * cells + x1], tx),
                                         Mathf.Lerp(g[y1 * cells + x0], g[y1 * cells + x1], tx), ty);
                    o[y * N + x] += v * amp;
                }
                total += amp;
            }
            for (int k = 0; k < o.Length; k++) o[k] /= total;
            return o;
        }

        static Texture2D NormalFromHeight(float[] h, float strength)
        {
            var tex = new Texture2D(N, N, TextureFormat.RGB24, false);
            var pix = new Color32[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float l = h[y * N + (x - 1 + N) % N], r = h[y * N + (x + 1) % N];
                float d = h[((y - 1 + N) % N) * N + x], u = h[((y + 1) % N) * N + x];
                var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
                pix[y * N + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
            }
            tex.SetPixels32(pix);
            tex.Apply();
            return tex;
        }
    }
}
