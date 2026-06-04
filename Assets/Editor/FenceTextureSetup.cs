using UnityEngine;
using UnityEditor;
using System.IO;

// One-shot helper to correctly map the low-poly fence atlas:
//   diffuse.jpeg (RGB) + alpha.png (cutout mask) -> single RGBA Base Map
//   internal_ground_ao_texture.jpeg            -> Occlusion (AO)
// and enables alpha clipping (so the wire strands / foliage show their gaps).
public static class FenceTextureSetup
{
    const string Dir = "Assets/fences-lowpoly/textures/";
    const string DiffusePath = Dir + "diffuse.jpeg";
    const string AlphaPath   = Dir + "alpha.png";
    const string AoPath      = Dir + "internal_ground_ao_texture.jpeg";
    const string OutBasePath = Dir + "fence_BaseAlpha.png";

    static readonly string[] Mats =
    {
        "Assets/fences-lowpoly/source/Fences/FENCE.mat",
        "Assets/fences-lowpoly/source/Fences/wire.mat",
        "Assets/fences-lowpoly/source/Fences/lamps.mat",
    };

    [MenuItem("Tools/Fix Fence Textures")]
    public static void Run()
    {
        Texture2D diffuse = LoadRaw(DiffusePath);
        Texture2D alpha   = LoadRaw(AlphaPath);
        if (diffuse == null || alpha == null)
        {
            Debug.LogError("FenceTextureSetup: could not load diffuse/alpha source textures.");
            return;
        }

        // Build combined RGBA base map at the larger resolution (keep crisp alpha edges).
        int w = Mathf.Max(diffuse.width, alpha.width);
        int h = Mathf.Max(diffuse.height, alpha.height);
        var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                Color c = diffuse.GetPixelBilinear(u, v);
                float a = alpha.GetPixelBilinear(u, v).r; // white strand/leaf = opaque, black = cut
                px[y * w + x] = new Color(c.r, c.g, c.b, a);
            }
        }
        outTex.SetPixels(px);
        outTex.Apply();
        File.WriteAllBytes(Path.GetFullPath(OutBasePath), outTex.EncodeToPNG());
        Object.DestroyImmediate(outTex);
        Object.DestroyImmediate(diffuse);
        Object.DestroyImmediate(alpha);
        AssetDatabase.ImportAsset(OutBasePath, ImportAssetOptions.ForceUpdate);

        // Make sure the combined base map keeps its alpha channel.
        var imp = AssetImporter.GetAtPath(OutBasePath) as TextureImporter;
        if (imp != null)
        {
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaSource = TextureImporterAlphaSource.FromInput;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }

        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(OutBasePath);
        var aoTex   = AssetDatabase.LoadAssetAtPath<Texture2D>(AoPath);

        int done = 0;
        foreach (var mp in Mats)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { Debug.LogWarning("FenceTextureSetup: material not found " + mp); continue; }

            m.SetTexture("_BaseMap", baseTex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", baseTex);
            m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);

            if (aoTex != null)
            {
                m.SetTexture("_OcclusionMap", aoTex);
                m.EnableKeyword("_OCCLUSIONMAP");
                m.SetFloat("_OcclusionStrength", 1f);
            }

            // Alpha clipping (cutout) for the wire strands and foliage.
            m.SetFloat("_AlphaClip", 1f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_AlphaToMask", 1f);
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest; // 2450

            // Double-sided so thin strands / leaves are visible from both sides.
            m.SetFloat("_Cull", 0f);

            // Matte, non-glossy wood to match the felt look.
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            m.SetFloat("_Metallic", 0f);

            EditorUtility.SetDirty(m);
            done++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("FenceTextureSetup: mapped base+alpha+AO and enabled alpha clip on " + done + " materials. Base map: " + OutBasePath);
    }

    // Decodes a PNG/JPEG straight from disk into a readable Texture2D (no import-settings dependency).
    static Texture2D LoadRaw(string assetPath)
    {
        string full = Path.GetFullPath(assetPath);
        if (!File.Exists(full))
        {
            Debug.LogError("FenceTextureSetup: file not found " + full);
            return null;
        }
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!t.LoadImage(File.ReadAllBytes(full)))
        {
            Debug.LogError("FenceTextureSetup: failed to decode " + full);
            Object.DestroyImmediate(t);
            return null;
        }
        return t;
    }
}
